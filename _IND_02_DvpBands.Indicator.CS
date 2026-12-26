// _IND_02_DvpBands — custom-drawn DVP bands indicator: the M-DVP rails (POC, VAH / VAL, HVN / LVN nodes, sigma rails, z = 0 trend) drawn as
// smooth per-bar curves with the shaded valid ranges the DVP strategies use. Spec: specs/indicators/02-dvp-bands-indicator.md (IND-02, Rev 1.2a)
// on the shared custom-draw layer and read-only engine host of specs/indicators/00-custom-draw-foundation.md (IND-00): _CustomDrawHelper.Function.CS,
// _IndicatorEngineHost.Function.CS (IndicatorEngineHost, IndicatorDvpHost), _IndicatorHostHelper.Function.CS. Places no orders, sizes nothing,
// reads no cost rows.
//
// ## 1. Identity
// Indicator id IND-02. Class _IND_02_DvpBands : IndicatorObject, IChartCustomDrawer, [SameAsSymbol(true)], [UpdateOnEveryTick(false)] (bar-close
// updates). File lives only in the repo root and is listed in PLStudies.csproj (IND-00 §3.1, Ettienne 2026-12-26 t1052u).
//
// ## 2. Provenance
// Requested by Ettienne 2026-12-26 (t1043u): draw the DVP bands as lines and shade the areas around them that form the valid ranges; every
// proposed shading is supported, selected by ShadeMode (ValueArea default, confirmed t1047u).
//
// ## 7. Instruments
// Futures (CME Globex trading day, RTH from the profile, Table roll detection from the profile's roll dates, futures PriceAction preset on the
// lattice pivot engines) and stocks / ETFs (calendar day, no rolls). Rails on @ES match the strategy DVP journal when the engine inputs and the
// roll mode match the strategy.
//
// ## 8. Data
// DvpDataStream closed bars (Data1 default). Data n > 1 must be a stream of the Data1 root; its bar counts as closed only when Status is Close,
// or Status is None and its time is at or before the Data1 time (HtfClosedIndex rule); a forming HTF bar is never read. Native checks use 2024 data.
//
// ## 15. Dependencies
// _DvpEngine (OnBar, SnapshotRaw, LatticeOf, ConfluenceOf, DvpStream.RailsFor / FitFor, DvpManifold.Build for the display copy), DvpHtf (EndAgo,
// ShouldStep, RootError), DvpPaBridge, _PriceActionEngine (DVP-owned lattice pivot engines when ShowConfMarkers), _BarRing, InstrumentStreams /
// InstrumentProfile, _CmeSessionClock, _RollDetector (through IndicatorEngineHost). Engines are used, never edited.
//
// ## 16. Pitfalls
// Draw runs on the UI thread while CalcBar runs on a worker thread (Step-0 probe 2026-12-26): Draw reads only published immutable snapshots
// (CustomDrawSnapshotBox, CustomDrawChunkStore) and never writes the log itself (CustomDrawLogQueue, drained in CalcBar, StopCalc and Destroy).
// FinalDraw was false on every phase, so drawing is gated on the phase only (BeforeSeries shading and lines, BeforeFGShapes labels and badge).
// DvpSnapshot / DvpRails / DvpLattice are engine-owned and reused: every closed bar copies what it needs into an immutable Ind02Record.
// FitFor / RailsFor serve only the slot just queried, so they are called right after SnapshotRaw. System.Environment is always written in full.
//
// ## 17. Parameters
// Display inputs are research-tunable; engine inputs mirror DvpConfig (same defaults and Validate ranges) and should be set to a strategy's values
// to compare with it. Fixed DvpConfig overrides: useFib = ShowConfMarkers, journal = null, streams = { DvpDataStream }, enabled = true.
// Percent, opacity and fraction inputs are 0-1 fractions (1 = 100%). An invalid input logs Error naming the input, its value and the allowed
// range, then StartCalc throws ArgumentException; DvpConfig.Validate problems are logged as Error lines and thrown the same way.
//
// Input: ShadeMode
// Purpose: which valid ranges are shaded around the rails (§5)
// Default: ValueArea (confirmed by Ettienne 2026-12-26, t1047u)
// Units: enum
// Range: None, ValueArea, ConfluenceTol, AcceptanceBuffer, SigmaBands, ValueAreaAndTol, All
// Effect: selects the shaded polygons; layered modes draw sigma bands, value area, confluence ribbon, acceptance ribbon in that order
// Interactions: BandOpacity, RibbonOnSigma, ShowSigma1..3, DvpConfTol, DvpAcceptDelta
// Fixed or research-tuned: research-tuned (display)
//
// Input: BandOpacity
// Purpose: fill opacity of the shaded zones
// Default: 0.18
// Units: fraction (1 = 100%)
// Range: 0-1
// Effect: sigma bands use 1 / 0.66 / 0.33 x this value for ±1σ / ±2σ / ±3σ
// Interactions: ShadeMode
// Fixed or research-tuned: research-tuned (display)
//
// Input: RibbonOnSigma
// Purpose: put confluence and acceptance ribbons around the sigma rails too
// Default: false
// Units: bool
// Range: true, false
// Effect: false keeps the ribbons off the sigma rails (they overlap the sigma bands)
// Interactions: ShadeMode, ShowSigma1..3
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowPoc
// Purpose: draw the DvpPoc rail
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the POC line and its ribbons
// Interactions: PocColor, ShadeMode
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowValueArea
// Purpose: draw the DvpVah and DvpVal rails
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the VA lines and their ribbons (the ValueArea band still shades)
// Interactions: ValueAreaColor, ShadeMode
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowHvn
// Purpose: draw the DvpHvn node rails
// Default: true
// Units: bool
// Range: true, false
// Effect: hides HVN lines and their ribbons
// Interactions: HvnColor, NodeJoinMaxAtr, DvpMaxNodes
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowLvn
// Purpose: draw the DvpLvn node rails (dotted)
// Default: false
// Units: bool
// Range: true, false
// Effect: shows LVN lines and their ribbons
// Interactions: LvnColor, NodeJoinMaxAtr, DvpMaxNodes
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowSigma1
// Purpose: draw the ±1σ rails
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the ±1σ lines and the ±1σ band
// Interactions: SigmaColor, ShadeMode
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowSigma2
// Purpose: draw the ±2σ rails
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the ±2σ lines and the ±2σ band
// Interactions: SigmaColor, ShadeMode
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowSigma3
// Purpose: draw the ±3σ rails
// Default: false
// Units: bool
// Range: true, false
// Effect: shows the ±3σ lines and the ±3σ band
// Interactions: SigmaColor, ShadeMode
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowTrend
// Purpose: draw the z = 0 trend curve (YhatT)
// Default: false
// Units: bool
// Range: true, false
// Effect: shows the detrended trend line
// Interactions: TrendColor
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowConfMarkers
// Purpose: draw DvpConf diamonds at qualifying cluster prices (families >= 3)
// Default: false
// Units: bool
// Range: true, false
// Effect: turns on DvpConfig.useFib and the lattice pivot engines (more work per bar)
// Interactions: ConfMarkerColor, DvpConfTol
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowManifoldPanel
// Purpose: draw the newest bar's residual-space manifold at the right edge
// Default: false
// Units: bool
// Range: true, false
// Effect: builds a display copy of the manifold when the newest snapshot changes
// Interactions: RightMarginPx, DvpManRows
// Fixed or research-tuned: research-tuned (display)
//
// Input: NodeJoinMaxAtr
// Purpose: largest jump, in ATR, that joins a node rail to the same-kind node of the previous bar
// Default: 0.50
// Units: ATR
// Range: 0-5
// Effect: over it a new node segment starts instead of a jump
// Interactions: ShowHvn, ShowLvn
// Fixed or research-tuned: research-tuned (display)
//
// Input: DvpDataStream
// Purpose: data stream the DVP engine runs on
// Default: 1
// Units: data stream
// Range: 1 or higher, an existing stream of the same root
// Effect: Data n > 1 anchors records on the closed HTF bar times (HTF closed-bar rule)
// Interactions: DvpWinLen
// Fixed or research-tuned: research-tuned
//
// Input: PocColor
// Purpose: colour of the DvpPoc rail
// Default: DarkOrange
// Units: colour
// Range: any
// Effect: line colour
// Interactions: ShowPoc
// Fixed or research-tuned: fixed (display)
//
// Input: ValueAreaColor
// Purpose: colour of the DvpVah / DvpVal rails
// Default: SteelBlue
// Units: colour
// Range: any
// Effect: line colour
// Interactions: ShowValueArea
// Fixed or research-tuned: fixed (display)
//
// Input: HvnColor
// Purpose: colour of the DvpHvn rails
// Default: SeaGreen
// Units: colour
// Range: any
// Effect: line colour
// Interactions: ShowHvn
// Fixed or research-tuned: fixed (display)
//
// Input: LvnColor
// Purpose: colour of the DvpLvn rails
// Default: IndianRed
// Units: colour
// Range: any
// Effect: line colour
// Interactions: ShowLvn
// Fixed or research-tuned: fixed (display)
//
// Input: SigmaColor
// Purpose: colour of the sigma rails
// Default: Gray
// Units: colour
// Range: any
// Effect: line colour
// Interactions: ShowSigma1..3
// Fixed or research-tuned: fixed (display)
//
// Input: TrendColor
// Purpose: colour of the z = 0 trend curve
// Default: Black
// Units: colour
// Range: any
// Effect: line colour
// Interactions: ShowTrend
// Fixed or research-tuned: fixed (display)
//
// Input: ConfMarkerColor
// Purpose: colour of the DvpConf diamonds
// Default: Crimson
// Units: colour
// Range: any
// Effect: marker colour
// Interactions: ShowConfMarkers
// Fixed or research-tuned: fixed (display)
//
// Input: ValueAreaShadeColor
// Purpose: fill colour of the ValueArea band
// Default: SteelBlue
// Units: colour
// Range: any
// Effect: band colour
// Interactions: ShadeMode, BandOpacity
// Fixed or research-tuned: fixed (display)
//
// Input: ConfluenceShadeColor
// Purpose: fill colour of the confluence-tolerance ribbons
// Default: Goldenrod
// Units: colour
// Range: any
// Effect: ribbon colour
// Interactions: ShadeMode, BandOpacity
// Fixed or research-tuned: fixed (display)
//
// Input: AcceptanceShadeColor
// Purpose: fill colour of the acceptance-buffer ribbons
// Default: MediumPurple
// Units: colour
// Range: any
// Effect: ribbon colour
// Interactions: ShadeMode, BandOpacity
// Fixed or research-tuned: fixed (display)
//
// Input: SigmaShadeColor
// Purpose: fill colour of the sigma bands
// Default: Gray
// Units: colour
// Range: any
// Effect: band colour
// Interactions: ShadeMode, BandOpacity
// Fixed or research-tuned: fixed (display)
//
// Input: DvpSrc
// Purpose: DvpConfig.src: the fitted price
// Default: HL2
// Units: enum
// Range: HL2, Close
// Effect: changes the fitted series
// Interactions: DvpWinLen
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpWinLen
// Purpose: DvpConfig.winLen: window length
// Default: 240
// Units: bars of the DVP stream
// Range: 30-1000
// Effect: longer windows smooth the rails and lengthen warm-up
// Interactions: DvpDataStream
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpDegMode
// Purpose: DvpConfig.degMode: degree rule
// Default: SelfCalibrate
// Units: enum
// Range: SelfCalibrate, Fixed1, Calibrate
// Effect: SelfCalibrate warms up (badge WARMUP) before it picks a degree
// Interactions: DvpDegMax
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpDegMax
// Purpose: DvpConfig.degMax: highest polynomial degree
// Default: 3
// Units: degree
// Range: 1-3 (SelfCalibrate needs 2 or more; use Fixed1 for 1)
// Effect: caps the trend curvature
// Interactions: DvpDegMode
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpMinR2
// Purpose: DvpConfig.minR2: fit quality under which the bar is WEAK FIT
// Default: 0.35
// Units: fraction (1 = 100%)
// Range: 0-1
// Effect: low-R² bars are drawn dimmed
// Interactions: none
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpManRows
// Purpose: DvpConfig.manRows: manifold rows
// Default: 64
// Units: rows
// Range: 8-256
// Effect: finer rows move POC / VA / nodes
// Interactions: DvpManSpan
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpManSpan
// Purpose: DvpConfig.manSpan: manifold half-width
// Default: 3
// Units: sigma
// Range: 1-6
// Effect: wider spans include more tail volume
// Interactions: DvpManRows
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpVaPct
// Purpose: DvpConfig.vaPct: value-area share
// Default: 0.70
// Units: fraction (1 = 100%)
// Range: 0.5-0.95
// Effect: wider value area moves VAH / VAL out
// Interactions: ShadeMode
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpNodeProm
// Purpose: DvpConfig.nodeProm: node prominence
// Default: 0.12
// Units: fraction (1 = 100%)
// Range: 0.01-0.5
// Effect: lower values find more HVN / LVN nodes
// Interactions: DvpMaxNodes
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpMaxNodes
// Purpose: DvpConfig.maxNodes: nodes per side
// Default: 3
// Units: nodes
// Range: 0-10
// Effect: caps the HVN / LVN rails
// Interactions: DvpNodeProm, ShowHvn, ShowLvn
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpConfTol
// Purpose: DvpConfig.confTol: confluence tolerance and ConfluenceTol ribbon half-width
// Default: 0.30
// Units: ATR
// Range: greater than 0
// Effect: wider ribbons and looser DvpConf clusters
// Interactions: ShadeMode, ShowConfMarkers
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpAcceptDelta
// Purpose: acceptance-buffer ribbon half-width (DvpAccept.Delta)
// Default: 0.10
// Units: ATR
// Range: 0 or more
// Effect: wider AcceptanceBuffer ribbons
// Interactions: ShadeMode
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: RollDetection
// Purpose: roll mode of the indicator host (IND-00 §7.6)
// Default: Auto (Table on futures with roll dates from the profile, Off otherwise)
// Units: enum
// Range: Auto, Off, Series, Table, SeriesOrTable
// Effect: rolls truncate DVP windows and reset the pivot engines; set to the strategy's mode to compare
// Interactions: DvpDataStream
// Fixed or research-tuned: fixed (host parity)
//
// Input: RightMarginPx
// Purpose: right margin kept for labels and the manifold panel
// Default: 140
// Units: px
// Range: 0-600
// Effect: wider margin for long labels
// Interactions: ShowManifoldPanel, LabelFontSize
// Fixed or research-tuned: research-tuned (display)
//
// Input: LabelFontSize
// Purpose: label and badge font size
// Default: 8
// Units: pt
// Range: 6-24
// Effect: larger text
// Interactions: RightMarginPx
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowBadge
// Purpose: draw the status badge (stream, degree, R², WARMUP / WEAK FIT / ROLL / DEG tags)
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the badge
// Interactions: none
// Fixed or research-tuned: research-tuned (display)
//
// Input: LogFileName
// Purpose: optional log file (one append per line)
// Default: empty (Output window only)
// Units: path
// Range: any writable path or empty
// Effect: also writes the log lines to this file
// Interactions: none
// Fixed or research-tuned: fixed (diagnostics)
//
// Input: MaxHistoryRecords
// Purpose: per-bar records kept for drawing
// Default: 40000
// Units: records
// Range: 1000-500000
// Effect: older records are dropped (memory cap)
// Interactions: none
// Fixed or research-tuned: research-tuned (display)
//
// ## 19. Validation
// tests/IndicatorDrawTests (DVP-T1 .. DVP-T11, IND-00 F-T16 / F-T17 host parity against a _CustomSignal futures probe), tests/SandboxCompile,
// tests/RepoLintTests (indicator rules). Native: IND-02 §9.2 and IND-00 §10.2 on EttienneMiniPC with 2024 data.
//
// ## 21. Log diagnostics
// One startup Info line on the first bar: IND-02 START symbol, host description, DVP stream, degree mode, useFib, pivot engines, non-default inputs,
// then the INSTR line. Errors: invalid inputs, DvpConfig.Validate problems, a missing or different-root DVP stream, instrument refusals.
// Draw faults are queued once per distinct message and written on the next CalcBar, in StopCalc or in Destroy.
//
// ## 22. Notes
// The rails drawn on bar t are the causal rails for bar t (fit through t-1, DV-4.8). crossesRoll windows have no rails: a gap, not a dimmed line.
// Manifold panel: the newest bar only (engine state exists only for it); it does not follow scrolling.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using PowerLanguage.Function;

namespace PowerLanguage.Indicator
{
	[SameAsSymbol(true)]
	[UpdateOnEveryTick(false)]
	public class _IND_02_DvpBands : IndicatorObject, IChartCustomDrawer
	{
		//types
		public enum EDvpShadeMode { None = 0, ValueArea = 1, ConfluenceTol = 2, AcceptanceBuffer = 3, SigmaBands = 4, ValueAreaAndTol = 5, All = 6 }

		//constants
		internal const int LevelInfo = 0, LevelWarning = 1, LevelError = 2;

		//inputs
		[Input] public EDvpShadeMode ShadeMode { get; set; }
		[Input] public double BandOpacity { get; set; }
		[Input] public bool RibbonOnSigma { get; set; }
		[Input] public bool ShowPoc { get; set; }
		[Input] public bool ShowValueArea { get; set; }
		[Input] public bool ShowHvn { get; set; }
		[Input] public bool ShowLvn { get; set; }
		[Input] public bool ShowSigma1 { get; set; }
		[Input] public bool ShowSigma2 { get; set; }
		[Input] public bool ShowSigma3 { get; set; }
		[Input] public bool ShowTrend { get; set; }
		[Input] public bool ShowConfMarkers { get; set; }
		[Input] public bool ShowManifoldPanel { get; set; }
		[Input] public double NodeJoinMaxAtr { get; set; }
		[Input] public int DvpDataStream { get; set; }
		[Input] public Color PocColor { get; set; }
		[Input] public Color ValueAreaColor { get; set; }
		[Input] public Color HvnColor { get; set; }
		[Input] public Color LvnColor { get; set; }
		[Input] public Color SigmaColor { get; set; }
		[Input] public Color TrendColor { get; set; }
		[Input] public Color ConfMarkerColor { get; set; }
		[Input] public Color ValueAreaShadeColor { get; set; }
		[Input] public Color ConfluenceShadeColor { get; set; }
		[Input] public Color AcceptanceShadeColor { get; set; }
		[Input] public Color SigmaShadeColor { get; set; }
		[Input] public EDvpSrc DvpSrc { get; set; }
		[Input] public int DvpWinLen { get; set; }
		[Input] public EDvpDegMode DvpDegMode { get; set; }
		[Input] public int DvpDegMax { get; set; }
		[Input] public double DvpMinR2 { get; set; }
		[Input] public int DvpManRows { get; set; }
		[Input] public double DvpManSpan { get; set; }
		[Input] public double DvpVaPct { get; set; }
		[Input] public double DvpNodeProm { get; set; }
		[Input] public int DvpMaxNodes { get; set; }
		[Input] public double DvpConfTol { get; set; }
		[Input] public double DvpAcceptDelta { get; set; }
		[Input] public EIndRollDetection RollDetection { get; set; }
		[Input] public int RightMarginPx { get; set; }
		[Input] public int LabelFontSize { get; set; }
		[Input] public bool ShowBadge { get; set; }
		[Input] public string LogFileName { get; set; }
		[Input] public int MaxHistoryRecords { get; set; }

		//fields
		bool m_registered;
		bool m_firstBar;
		int m_lastHtf = int.MinValue;
		IndicatorEngineHost m_host;
		IndicatorDvpHost m_dvp;
		DvpManifold m_panelMan;   // panel scratch: allocated on the first panel build of a run, reused (Ind02Manifold.From copies)
		readonly IndicatorHtfRoll m_htfRoll = new IndicatorHtfRoll();
		Ind02Model m_model;
		Ind02Style m_style;
		readonly CustomDrawSnapshotBox<Ind02Snapshot> m_box = new CustomDrawSnapshotBox<Ind02Snapshot>();
		readonly CustomDrawLogQueue m_drawLog = new CustomDrawLogQueue();
		long m_revision;
		string m_logFile = "";

		internal IndicatorDvpHost DvpHost { get { return m_dvp; } }
		internal Ind02Model Model { get { return m_model; } }
		internal Ind02Snapshot Published { get { return m_box.Get(); } }

		//interface methods
		public _IND_02_DvpBands(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			ShadeMode = EDvpShadeMode.ValueArea;
			BandOpacity = 0.18;
			RibbonOnSigma = false;
			ShowPoc = true;
			ShowValueArea = true;
			ShowHvn = true;
			ShowLvn = false;
			ShowSigma1 = true;
			ShowSigma2 = true;
			ShowSigma3 = false;
			ShowTrend = false;
			ShowConfMarkers = false;
			ShowManifoldPanel = false;
			NodeJoinMaxAtr = 0.50;
			DvpDataStream = 1;
			PocColor = Color.DarkOrange;
			ValueAreaColor = Color.SteelBlue;
			HvnColor = Color.SeaGreen;
			LvnColor = Color.IndianRed;
			SigmaColor = Color.Gray;
			TrendColor = Color.Black;
			ConfMarkerColor = Color.Crimson;
			ValueAreaShadeColor = Color.SteelBlue;
			ConfluenceShadeColor = Color.Goldenrod;
			AcceptanceShadeColor = Color.MediumPurple;
			SigmaShadeColor = Color.Gray;
			DvpSrc = EDvpSrc.HL2;
			DvpWinLen = 240;
			DvpDegMode = EDvpDegMode.SelfCalibrate;
			DvpDegMax = 3;
			DvpMinR2 = 0.35;
			DvpManRows = 64;
			DvpManSpan = 3;
			DvpVaPct = 0.70;
			DvpNodeProm = 0.12;
			DvpMaxNodes = 3;
			DvpConfTol = 0.30;
			DvpAcceptDelta = 0.10;
			RollDetection = EIndRollDetection.Auto;
			RightMarginPx = 140;
			LabelFontSize = 8;
			ShowBadge = true;
			LogFileName = "";
			MaxHistoryRecords = 40000;
			Register();
		}

		protected override void StartCalc()
		{
			m_logFile = LogFileName ?? "";
			m_drawLog.Reset();
			m_firstBar = true;
			m_lastHtf = int.MinValue;
			m_revision = 0;
			m_box.Publish(null);
			ValidateInputs();

			IInstrumentSettings info = Bars.Info;
			EAssetClass cls;
			InstrumentProfile.Inputs inputs;
			try { inputs = _IndicatorHostHelper.ReadInputs(info, out cls); }
			catch (InvalidOperationException ex) { Log(LevelError, ex.Message); throw; }
			m_host = new IndicatorEngineHost();
			Action<string> err = m => Log(LevelError, m);
			Action<string> warn = m => Log(LevelWarning, m);
			m_host.Start(inputs, SessionReader.Read(BarsOfData(1)), err, warn, 0);
			m_host.StartRoll(RollDetection, 8, err);
			m_host.Roll.BodyCheck = _IndicatorHostHelper.SpliceBodyCheck(info.Resolution.Type, (long)info.Resolution.Size);
			RequireStream();

			DvpConfig cfg = BuildDvpConfig();
			List<string> errs = cfg.Validate();
			if (errs != null && errs.Count > 0)
			{
				foreach (string e in errs) Log(LevelError, "IND-02 DvpConfig: " + e);
				throw new ArgumentException("IND-02 DvpConfig: " + string.Join("; ", errs));
			}
			m_dvp = new IndicatorDvpHost();
			m_dvp.Start(cfg, m_host.AssetClass, _MtfMath.SymbolRoot(info.Name ?? ""), m_host.Tick, m_host.RollMode != EIndRollDetection.Off, m_host.RthKnown, warn);
			m_style = BuildStyle();
			m_panelMan = null;
			m_model = new Ind02Model(MaxHistoryRecords, ShowConfMarkers);
			Register();
			try { ChartCustomDraw.ReDraw(); } catch (Exception) { }
		}

		protected override void CalcBar()
		{
			DrainDrawLog();
			if (m_firstBar)
			{
				m_firstBar = false;
				FirstBar();
			}
			if (Bars.Status != EBarState.Close) return;
			int cur = Bars.FullSymbolData.Current;
			HostBar hb = new HostBar
			{
				bar = cur, cb = Bars.CurrentBar, time = Bars.Time[0], o = Bars.Open[0], h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0], v = Bars.Volume[0],
				up = Bars.UpTicks[0], down = Bars.DownTicks[0], prevClose = cur > 1 ? Bars.Close[1] : double.NaN
			};
			HostRoll roll;
			RingBar rb = m_host.Step(hb, out roll);
			if (DvpDataStream == 1)
			{
				if (m_dvp.Step(rb, Bars.CurrentBar, m_host.TodHalfDay(rb.tradingDay))) Record(m_dvp.EndAgo(true, cur));
			}
			else
			{
				m_htfRoll.Data1(roll, hb.time);
				IInstrument b = BarsOfData(DvpDataStream);
				bool closed = HtfClosed(b.Status, b.Time[0], hb.time);
				int bcur = b.FullSymbolData.Current;
				if (DvpHtf.ShouldStep(closed, m_lastHtf, bcur))
				{
					m_lastHtf = bcur;
					RingBar hr = HtfRingBar(b);
					if (m_dvp.Step(hr, b.CurrentBar, m_host.TodHalfDay(hr.tradingDay))) Record(m_dvp.EndAgo(b.Status == EBarState.Close, bcur));
				}
			}
			if (Bars.LastBarOnChart || Environment.IsRealTimeCalc) Publish();
		}

		protected override void StopCalc()
		{
			DrainDrawLog();
			Detach();
		}

		protected override void Destroy()
		{
			DrainDrawLog();   // PR #247 note 4: same as StopCalc
			Detach();
		}

		// <draw-path> IND-00 §4.5 / F-T13: nothing between these markers writes Output or a file; faults are only queued.
		void IChartCustomDrawer.Draw(DrawContext context, EDrawPhases phase)
		{
			// Step-0 probe (EttienneMiniPC 2026-12-26): FinalDraw was false on every phase, so the gate is the phase alone.
			if (phase != EDrawPhases.BeforeSeries && phase != EDrawPhases.BeforeFGShapes) return;
			if (context == null || context.graphics == null || context.Environment == null) return;
			RectangleF view = context.DrawRect;
			if (view.Width < 1f || view.Height < 1f) return;
			Ind02Snapshot snap = m_box.Get();
			if (snap == null || snap.Records == null || snap.Records.Count == 0) return;
			Graphics g = context.graphics;
			GraphicsState state = g.Save();
			try
			{
				g.SetClip(view);
				CustomDrawView v = CustomDrawView.From(new Ind02Coords(context.Environment), view);
				if (phase == EDrawPhases.BeforeSeries) Ind02Painter.DrawShapes(g, v, snap);
				else Ind02Painter.DrawLabels(g, v, snap);
			}
			catch (Exception ex)
			{
				m_drawLog.EnqueueOnce(LevelError, "IND-02 draw fault " + ex.GetType().Name + ": " + ex.Message);
			}
			finally
			{
				g.Restore(state);
			}
		}
		// </draw-path>

		//methods
		/// <summary>HtfClosedIndex rule (IND-02 §7): Status Close, or Status None with the HTF bar time at or before the Data1 time.</summary>
		internal static bool HtfClosed(EBarState status, DateTime htfTime, DateTime data1Time)
		{
			return status == EBarState.Close || (status == EBarState.None && htfTime <= data1Time);
		}

		/// <summary>ringBarOf(ds) for the HTF DVP stream: trading-day key and RTH from the host replicas, roll flags inherited from Data1.</summary>
		RingBar HtfRingBar(IInstrument b)
		{
			DateTime t = b.Time[0];
			bool mixed;
			bool reset = m_htfRoll.Fire(t, out mixed);
			var hb = new HostBar { bar = b.FullSymbolData.Current, cb = b.CurrentBar, time = t, o = b.Open[0], h = b.High[0], l = b.Low[0], c = b.Close[0], v = b.Volume[0], up = b.UpTicks[0], down = b.DownTicks[0] };
			return _IndicatorHostHelper.RingBarOf(hb, m_host.TradingDayKey(t), m_host.IsRthBar(t), reset, mixed);
		}

		/// <summary>One closed bar of the DVP stream: SnapshotRaw, then RailsFor of the same slot, then (ShowConfMarkers) the lattice and the
		/// confluence; the engine objects are copied by value into an immutable record.</summary>
		void Record(int endAgo)
		{
			DvpSnapshot raw = m_dvp.SnapshotRaw(endAgo);
			DvpRails rails = raw != null && raw.valid ? m_dvp.RailsFor(raw) : null;
			DvpConfluence cf = null;
			if (ShowConfMarkers && rails != null)
			{
				DvpLattice lat = m_dvp.Lattice(raw, endAgo);
				cf = m_dvp.Confluence(raw, rails, lat, endAgo);
			}
			RingBar rb = m_dvp.Ring[0];
			m_model.Add(Ind02Model.Make(rb.bar, rb.time, rb.c, raw, rails, cf), endAgo);
		}

		void RequireStream()
		{
			if (DvpDataStream <= 1) return;
			if (DvpDataStream > MaxDataStream)
			{
				string msg = "IND-02 DvpDataStream " + I(DvpDataStream) + " is not a data stream of this chart (MaxDataStream " + I(MaxDataStream) + ")";
				Log(LevelError, msg);
				throw new ArgumentException(msg);
			}
			string n1 = Bars.Info.Name ?? "", nd = BarsOfData(DvpDataStream).Info.Name ?? "";
			string rerr = DvpHtf.RootError(DvpDataStream, n1, _MtfMath.SymbolRoot(n1), nd, _MtfMath.SymbolRoot(nd));
			if (rerr != null) { Log(LevelError, "IND-02 " + rerr); throw new ArgumentException(rerr); }
		}

		internal DvpConfig BuildDvpConfig()
		{
			return new DvpConfig
			{
				enabled = true, streams = new[] { DvpDataStream }, src = DvpSrc, winLen = DvpWinLen, degMode = DvpDegMode, degMax = DvpDegMax, minR2 = DvpMinR2,
				manRows = DvpManRows, manSpan = DvpManSpan, vaPct = DvpVaPct, nodeProm = DvpNodeProm, maxNodes = DvpMaxNodes, confTol = DvpConfTol,
				useFib = ShowConfMarkers, journalFits = false, journalRails = false
			};
		}

		Ind02Style BuildStyle()
		{
			return new Ind02Style
			{
				Shade = ShadeMode, BandOpacity = BandOpacity, RibbonOnSigma = RibbonOnSigma, ShowPoc = ShowPoc, ShowValueArea = ShowValueArea, ShowHvn = ShowHvn,
				ShowLvn = ShowLvn, ShowSigma1 = ShowSigma1, ShowSigma2 = ShowSigma2, ShowSigma3 = ShowSigma3, ShowTrend = ShowTrend, ShowConfMarkers = ShowConfMarkers,
				ShowManifoldPanel = ShowManifoldPanel, NodeJoinMaxAtr = NodeJoinMaxAtr, ConfTol = DvpConfTol, AcceptDelta = DvpAcceptDelta, Ds = DvpDataStream,
				PocColor = PocColor, ValueAreaColor = ValueAreaColor, HvnColor = HvnColor, LvnColor = LvnColor, SigmaColor = SigmaColor, TrendColor = TrendColor,
				ConfMarkerColor = ConfMarkerColor, ValueAreaShadeColor = ValueAreaShadeColor, ConfluenceShadeColor = ConfluenceShadeColor,
				AcceptanceShadeColor = AcceptanceShadeColor, SigmaShadeColor = SigmaShadeColor, RightMarginPx = RightMarginPx, LabelFontSize = LabelFontSize, ShowBadge = ShowBadge
			};
		}

		void Register()
		{
			if (m_registered) return;
			ChartCustomDraw.Register(this);
			m_registered = true;
		}

		void Detach()
		{
			if (m_registered)
			{
				try { ChartCustomDraw.Unregister(this); } catch (Exception) { }
				m_registered = false;
			}
			m_box.Publish(null);
			try { ChartCustomDraw.ReDraw(); } catch (Exception) { }
		}

		void FirstBar()
		{
			IInstrument b = BarsOfData(1);
			IInstrumentSettings si = b.Info;
			string cat = $"{si.Category}", bvo = $"{si.BVO}", tz = $"{si.TimeZone}";
			string instr = m_host.FirstBar(SessionReader.Read(b), b.Time[0], cat, tz, bvo, m => Log(LevelError, m), m => Log(LevelWarning, m));
			Log(LevelInfo, "IND-02 START symbol(" + (si.Name ?? "") + ") " + m_host.Describe() + " dvp(Data" + I(DvpDataStream) + " winLen " + I(DvpWinLen) + " deg "
				+ DvpDegMode.ToString() + " useFib " + (ShowConfMarkers ? "on" : "off") + " pa " + (m_dvp.PaLabels ?? "none") + ") nonDefault(" + NonDefaultInputs() + ")"
				+ (instr == null ? "" : " | " + instr));
		}

		/// <summary>Publishes the record view, the newest-bar manifold panel (rebuilt only when the newest record changed, from the slot just
		/// queried) and the style; O(1) apart from the panel.</summary>
		void Publish()
		{
			m_revision++;
			Ind02Manifold panel = m_model.Panel;
			if (ShowManifoldPanel && m_model.Count > 0 && m_model.PanelBar != m_model.LastBar)
			{
				panel = BuildPanel();
				m_model.SetPanel(panel, m_model.LastBar);
			}
			m_box.Publish(m_model.Snapshot(m_revision, m_style, panel));
		}

		/// <summary>IND-02 §6: the display copy of the newest snapshot's manifold (fit.n ring bars ending at the window anchor).</summary>
		Ind02Manifold BuildPanel()
		{
			int endAgo = m_model.LastEndAgo;
			DvpSnapshot raw = m_dvp.SnapshotRaw(endAgo);
			DvpFit fit = raw != null && raw.valid ? m_dvp.FitFor(raw) : null;
			if (fit == null) return Ind02Manifold.From(null, raw, m_model.Count > 0 ? m_model.Last.Time : DateTime.MinValue);
			if (m_panelMan == null) m_panelMan = new DvpManifold(m_dvp.Config.manRows, m_dvp.Config.splitFlow);
			DvpManifold man = m_panelMan;
			bool ok = IndicatorDvpHost.BuildManifold(man, fit, m_dvp.Ring, endAgo, m_dvp.Config, m_host.Tick);
			return Ind02Manifold.From(ok ? man : null, raw, m_model.Count > 0 ? m_model.Last.Time : DateTime.MinValue);
		}

		void DrainDrawLog()
		{
			List<KeyValuePair<int, string>> q = m_drawLog.Take();
			if (q == null) return;
			foreach (KeyValuePair<int, string> e in q) Log(e.Key, e.Value);
		}

		/// <summary>IND-00 §8 rule 5: Output.WriteLine and, when LogFileName is set, one File.AppendAllText per line. Calculation thread only.</summary>
		void Log(int level, string msg)
		{
			string line = (level == LevelError ? "Error " : level == LevelWarning ? "Warning " : "Info ") + msg;
			try { Output.WriteLine(line); } catch (Exception) { }
			if (string.IsNullOrEmpty(m_logFile)) return;
			try { File.AppendAllText(m_logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + line + System.Environment.NewLine); }
			catch (Exception) { }
		}

		void Bad(string input, string value, string range)
		{
			string msg = "IND-02 input " + input + " = " + value + " is out of range (" + range + ")";
			Log(LevelError, msg);
			throw new ArgumentException(msg);
		}

		static string D(double x) { return x.ToString("R", CultureInfo.InvariantCulture); }
		static string I(int x) { return x.ToString(CultureInfo.InvariantCulture); }

		void ValidateInputs()
		{
			if (!(BandOpacity >= 0 && BandOpacity <= 1)) Bad("BandOpacity", D(BandOpacity), "0-1 (fraction)");
			if (!(NodeJoinMaxAtr >= 0 && NodeJoinMaxAtr <= 5)) Bad("NodeJoinMaxAtr", D(NodeJoinMaxAtr), "0-5 ATR");
			if (DvpDataStream < 1) Bad("DvpDataStream", I(DvpDataStream), ">= 1");
			if (!(DvpAcceptDelta >= 0) || double.IsInfinity(DvpAcceptDelta)) Bad("DvpAcceptDelta", D(DvpAcceptDelta), ">= 0 ATR");
			if (RightMarginPx < 0 || RightMarginPx > 600) Bad("RightMarginPx", I(RightMarginPx), "0-600");
			if (LabelFontSize < 6 || LabelFontSize > 24) Bad("LabelFontSize", I(LabelFontSize), "6-24");
			if (MaxHistoryRecords < 1000 || MaxHistoryRecords > 500000) Bad("MaxHistoryRecords", I(MaxHistoryRecords), "1000-500000");
		}

		string NonDefaultInputs()
		{
			var sb = new StringBuilder();
			Action<string, bool, string> add = (n, on, v) => { if (!on) return; if (sb.Length > 0) sb.Append(' '); sb.Append(n).Append('=').Append(v); };
			add("ShadeMode", ShadeMode != EDvpShadeMode.ValueArea, ShadeMode.ToString());
			add("BandOpacity", BandOpacity != 0.18, D(BandOpacity));
			add("RibbonOnSigma", RibbonOnSigma, "true");
			add("ShowPoc", !ShowPoc, "false");
			add("ShowValueArea", !ShowValueArea, "false");
			add("ShowHvn", !ShowHvn, "false");
			add("ShowLvn", ShowLvn, "true");
			add("ShowSigma1", !ShowSigma1, "false");
			add("ShowSigma2", !ShowSigma2, "false");
			add("ShowSigma3", ShowSigma3, "true");
			add("ShowTrend", ShowTrend, "true");
			add("ShowConfMarkers", ShowConfMarkers, "true");
			add("ShowManifoldPanel", ShowManifoldPanel, "true");
			add("NodeJoinMaxAtr", NodeJoinMaxAtr != 0.50, D(NodeJoinMaxAtr));
			add("DvpDataStream", DvpDataStream != 1, I(DvpDataStream));
			add("DvpSrc", DvpSrc != EDvpSrc.HL2, DvpSrc.ToString());
			add("DvpWinLen", DvpWinLen != 240, I(DvpWinLen));
			add("DvpDegMode", DvpDegMode != EDvpDegMode.SelfCalibrate, DvpDegMode.ToString());
			add("DvpDegMax", DvpDegMax != 3, I(DvpDegMax));
			add("DvpMinR2", DvpMinR2 != 0.35, D(DvpMinR2));
			add("DvpManRows", DvpManRows != 64, I(DvpManRows));
			add("DvpManSpan", DvpManSpan != 3, D(DvpManSpan));
			add("DvpVaPct", DvpVaPct != 0.70, D(DvpVaPct));
			add("DvpNodeProm", DvpNodeProm != 0.12, D(DvpNodeProm));
			add("DvpMaxNodes", DvpMaxNodes != 3, I(DvpMaxNodes));
			add("DvpConfTol", DvpConfTol != 0.30, D(DvpConfTol));
			add("DvpAcceptDelta", DvpAcceptDelta != 0.10, D(DvpAcceptDelta));
			add("RollDetection", RollDetection != EIndRollDetection.Auto, RollDetection.ToString());
			add("RightMarginPx", RightMarginPx != 140, I(RightMarginPx));
			add("LabelFontSize", LabelFontSize != 8, I(LabelFontSize));
			add("ShowBadge", !ShowBadge, "false");
			add("LogFileName", !string.IsNullOrEmpty(LogFileName), "'" + LogFileName + "'");
			add("MaxHistoryRecords", MaxHistoryRecords != 40000, I(MaxHistoryRecords));
			return sb.Length == 0 ? "none" : sb.ToString();
		}

		/// <summary>IND-00 §10.1 IChartCoords over IDrawDataEnviroment (Point2ChartPoint, ChartPoint2Point, Price2Y, axis flags, bar pitch).</summary>
		sealed class Ind02Coords : IChartCoords
		{
			readonly IDrawDataEnviroment m_env;
			public Ind02Coords(IDrawDataEnviroment env) { m_env = env; }
			public bool TryChartPoint(PointF point, out DateTime time, out double price)
			{
				time = DateTime.MinValue; price = double.NaN;
				ChartPoint cp = m_env.Point2ChartPoint(point);
				object boxed = cp;
				if (boxed == null) return false;
				time = cp.Time; price = cp.Price;
				return true;
			}
			public bool TryPoint(DateTime time, double price, out PointF point)
			{
				point = m_env.ChartPoint2Point(new ChartPoint(time, price));
				return CustomDrawView.Finite(point.X) && CustomDrawView.Finite(point.Y);
			}
			public float PriceToY(double price) { return m_env.Price2Y(price); }
			public bool Semilog { get { return m_env.IsAxisSemilog(); } }
			public bool Inverted { get { return m_env.IsAxisInvert(); } }
			public float BarPitchPx { get { return m_env.ChartBarCloseDistance; } }
		}
	}

	/// <summary>One rail of one record, copied by value (kind, z, price = DvpRails.Price(z)).</summary>
	internal struct Ind02Rail
	{
		public ELevelKind Kind; public double Z, Price;
	}

	/// <summary>IND-02 §3: everything drawn for one closed DVP-stream bar, copied out of the engine-owned snapshot / rails / confluence
	/// (DVP-T1). Rails is null when the snapshot is not valid (warm-up gap, crossesRoll, skipped window).</summary>
	internal struct Ind02Record
	{
		public int Bar; public DateTime Time; public double Close;
		public bool Valid, CrossesRoll, Warming, Calibrating, LowR2, RollTruncated, DegChanged;
		public int Deg; public double R2, YhatT, Sigma, Atr;
		public Ind02Rail[] Rails;
		public double[] ConfPrice; public int[] ConfFamilies;
		public bool HasRails { get { return Valid && Rails != null && Rails.Length > 0; } }
		/// <summary>§4 styling: warming / calibrating / lowR2 / rollTruncated are dimmed (alpha x 0.5).</summary>
		public bool Dim { get { return Warming || Calibrating || LowR2 || RollTruncated; } }
		/// <summary>§4 styling: warming / calibrating are also dashed.</summary>
		public bool Dashed { get { return Warming || Calibrating; } }
	}

	/// <summary>Immutable newest-bar manifold display copy (IND-02 §6). Valid false = NO MANIFOLD.</summary>
	internal sealed class Ind02Manifold
	{
		public bool Valid;
		public double[] Rows = new double[0];
		public double[] RowZ = new double[0];
		public double Wz;
		public int Poc = -1, VaLo = -1, VaHi = -1;
		public int[] Hvn = new int[0], Lvn = new int[0];
		public DateTime Time;

		public static Ind02Manifold From(DvpManifold man, DvpSnapshot raw, DateTime time)
		{
			var m = new Ind02Manifold { Time = time };
			if (man == null || !man.Valid || man.Rows == null) return m;
			double[] rows = man.Rows;
			m.Rows = (double[])rows.Clone();
			m.RowZ = new double[rows.Length];
			for (int r = 0; r < rows.Length; r++) m.RowZ[r] = man.RowZ(r);
			m.Wz = man.Wz; m.Poc = man.Poc; m.VaLo = man.VaLo; m.VaHi = man.VaHi;
			m.Hvn = new int[man.HvnCount]; for (int i = 0; i < man.HvnCount; i++) m.Hvn[i] = man.Hvn[i].row;
			m.Lvn = new int[man.LvnCount]; for (int i = 0; i < man.LvnCount; i++) m.Lvn[i] = man.Lvn[i].row;
			m.Valid = true;
			return m;
		}
	}

	/// <summary>Immutable style copy (captured in StartCalc).</summary>
	internal sealed class Ind02Style
	{
		public _IND_02_DvpBands.EDvpShadeMode Shade = _IND_02_DvpBands.EDvpShadeMode.ValueArea;
		public double BandOpacity = 0.18;
		public bool RibbonOnSigma, ShowPoc = true, ShowValueArea = true, ShowHvn = true, ShowLvn, ShowSigma1 = true, ShowSigma2 = true, ShowSigma3, ShowTrend, ShowConfMarkers, ShowManifoldPanel, ShowBadge = true;
		public double NodeJoinMaxAtr = 0.50, ConfTol = 0.30, AcceptDelta = DvpAccept.Delta;
		public int Ds = 1, RightMarginPx = 140, LabelFontSize = 8;
		public Color PocColor = Color.DarkOrange, ValueAreaColor = Color.SteelBlue, HvnColor = Color.SeaGreen, LvnColor = Color.IndianRed, SigmaColor = Color.Gray,
			TrendColor = Color.Black, ConfMarkerColor = Color.Crimson, ValueAreaShadeColor = Color.SteelBlue, ConfluenceShadeColor = Color.Goldenrod,
			AcceptanceShadeColor = Color.MediumPurple, SigmaShadeColor = Color.Gray;

		public bool SigmaOn(double k)
		{
			double a = Math.Abs(k);
			if (Math.Abs(a - 1) < 1e-9) return ShowSigma1;
			if (Math.Abs(a - 2) < 1e-9) return ShowSigma2;
			if (Math.Abs(a - 3) < 1e-9) return ShowSigma3;
			return false;
		}
	}

	/// <summary>Published view: records (chunk-store prefix), style, newest-bar manifold panel.</summary>
	internal sealed class Ind02Snapshot
	{
		public CustomDrawChunkStore<Ind02Record>.View Records;
		public Ind02Style Style;
		public Ind02Manifold Panel;
		public long Revision;
	}

	/// <summary>Calculation-thread model: the per-bar record store (MaxHistoryRecords, DropFront) and the newest-bar panel.</summary>
	internal sealed class Ind02Model
	{
		readonly CustomDrawChunkStore<Ind02Record> m_store = new CustomDrawChunkStore<Ind02Record>();
		readonly int m_max;
		readonly bool m_conf;
		public int LastEndAgo { get; private set; }
		public Ind02Manifold Panel { get; private set; }
		public int PanelBar { get; private set; }

		public Ind02Model(int maxRecords, bool conf) { m_max = Math.Max(1, maxRecords); m_conf = conf; PanelBar = int.MinValue; }

		public int Count { get { return m_store.Count; } }
		public Ind02Record Last { get { return m_store.Last; } }
		public int LastBar { get { return m_store.Count > 0 ? m_store.Last.Bar : int.MinValue; } }
		public long Dropped { get { return m_store.Dropped; } }
		public CustomDrawChunkStore<Ind02Record>.View View() { m_store.Publish(); return m_store.Snapshot(); }

		public void Add(Ind02Record r, int endAgo)
		{
			if (!m_conf) { r.ConfPrice = null; r.ConfFamilies = null; }
			m_store.Append(r);
			if (m_store.Count > m_max) m_store.DropFront(m_store.Count - m_max);
			LastEndAgo = endAgo;
		}

		public void SetPanel(Ind02Manifold p, int bar) { Panel = p; PanelBar = bar; }

		public Ind02Snapshot Snapshot(long revision, Ind02Style style, Ind02Manifold panel)
		{
			m_store.Publish();
			return new Ind02Snapshot { Records = m_store.Snapshot(), Style = style, Panel = panel, Revision = revision };
		}

		/// <summary>DVP-T1 / DVP-T2: copy the engine-owned objects by value. Rail prices are DvpRails.Price(z) of the same snapshot.</summary>
		public static Ind02Record Make(int bar, DateTime time, double close, DvpSnapshot raw, DvpRails rails, DvpConfluence cf)
		{
			var r = new Ind02Record { Bar = bar, Time = time, Close = close, Deg = -1, R2 = double.NaN, YhatT = double.NaN, Sigma = double.NaN, Atr = double.NaN };
			if (raw == null) return r;
			r.CrossesRoll = raw.crossesRoll; r.Warming = raw.warming; r.Calibrating = raw.calibrating; r.LowR2 = raw.lowR2;
			r.RollTruncated = raw.rollTruncated; r.DegChanged = raw.degChanged;
			r.Deg = raw.deg; r.R2 = raw.r2; r.Atr = raw.atr;
			if (!raw.valid || raw.crossesRoll || rails == null || rails.Count == 0) return r;
			r.Valid = true;
			r.YhatT = rails.YhatT; r.Sigma = rails.Sigma;
			r.Rails = new Ind02Rail[rails.Count];
			for (int i = 0; i < rails.Count; i++) r.Rails[i] = new Ind02Rail { Kind = rails.Items[i].kind, Z = rails.Items[i].z, Price = rails.Price(rails.Items[i].z) };
			if (cf != null)
			{
				int n = 0;
				for (int c = 0; c < cf.ClusterCount; c++) if (cf.Qualifies(c)) n++;
				r.ConfPrice = new double[n]; r.ConfFamilies = new int[n];
				n = 0;
				for (int c = 0; c < cf.ClusterCount; c++) if (cf.Qualifies(c)) { r.ConfPrice[n] = cf.ClusterPrice[c]; r.ConfFamilies[n] = cf.ClusterFamilies[c]; n++; }
			}
			return r;
		}
	}

	/// <summary>One polyline point in data space with its §4 style state.</summary>
	internal struct Ind02Pt
	{
		public DateTime Time; public double Price, Atr; public bool Dim, Dashed;
	}

	/// <summary>One rail polyline (no point across a gap). Key names the rail: POC, VAH, VAL, +1σ .. -3σ, TREND, HVN / LVN.</summary>
	internal sealed class Ind02Line
	{
		public string Key;
		public ELevelKind Kind;   // DvpPoc .. DvpSigma (unused when Trend)
		public bool Trend;
		public double SigmaK;
		public readonly List<Ind02Pt> Points = new List<Ind02Pt>();
	}

	/// <summary>Layer of a shaded polygon (§5 draw order: Sigma, ValueArea, Confluence, Acceptance).</summary>
	internal enum EInd02Layer { Sigma = 0, ValueArea = 1, Confluence = 2, Acceptance = 3 }

	/// <summary>One shaded polygon: upper edge forward, lower edge backward, over consecutive valid records (no gap inside).</summary>
	internal sealed class Ind02Band
	{
		public EInd02Layer Layer;
		public Color Color;
		public double Opacity;
		public string Key;
		public readonly List<DateTime> Times = new List<DateTime>();
		public readonly List<double> Lo = new List<double>(), Hi = new List<double>();
	}

	/// <summary>IND-02 §4 / §5 geometry in data space (testable without a chart), then the GDI+ painter.</summary>
	internal static class Ind02Painter
	{
		static readonly string[] SigmaKeys = { "", "1", "2", "3" };

		static string SigmaKey(double z)
		{
			int k = (int)Math.Round(Math.Abs(z));
			string ks = k >= 1 && k <= 3 && Math.Abs(Math.Abs(z) - k) < 1e-9 ? SigmaKeys[k] : Math.Abs(z).ToString("0.##", CultureInfo.InvariantCulture);
			return (z >= 0 ? "+" : "-") + ks + "σ";
		}

		/// <summary>Whether a rail's line is switched on (§4).</summary>
		public static bool LineOn(Ind02Style st, ELevelKind kind, double z)
		{
			switch (kind)
			{
				case ELevelKind.DvpPoc: return st.ShowPoc;
				case ELevelKind.DvpVah: case ELevelKind.DvpVal: return st.ShowValueArea;
				case ELevelKind.DvpHvn: return st.ShowHvn;
				case ELevelKind.DvpLvn: return st.ShowLvn;
				case ELevelKind.DvpSigma: return st.SigmaOn(z);
				default: return false;
			}
		}

		static Ind02Pt Pt(Ind02Record r, double price) { return new Ind02Pt { Time = r.Time, Price = price, Atr = r.Atr, Dim = r.Dim, Dashed = r.Dashed }; }

		/// <summary>§4 polylines over records [lo, hi]. Fixed rails (POC, VAH, VAL, sigma k, trend) continue while present on consecutive
		/// valid records; a record without rails (gap) or without that rail ends the line. Node rails are joined greedily to the nearest
		/// same-kind node of the previous record within NodeJoinMaxAtr x ATR (DVP-T4); otherwise a new line starts. all = true ignores the
		/// Show* switches (used for shading the value area and sigma bands).</summary>
		public static List<Ind02Line> Lines(CustomDrawChunkStore<Ind02Record>.View recs, int lo, int hi, Ind02Style st, bool all)
		{
			var done = new List<Ind02Line>();
			var open = new Dictionary<string, Ind02Line>();
			var openNodes = new List<Ind02Line>();
			var seen = new HashSet<string>();
			var cur = new List<Ind02Line>();
			for (int i = lo; i <= hi; i++)
			{
				Ind02Record r = recs[i];
				seen.Clear();
				cur.Clear();
				if (r.HasRails)
				{
					for (int k = 0; k < r.Rails.Length; k++)
					{
						Ind02Rail rail = r.Rails[k];
						if (rail.Kind == ELevelKind.DvpHvn || rail.Kind == ELevelKind.DvpLvn) continue;
						if (!all && !LineOn(st, rail.Kind, rail.Z)) continue;
						string key = rail.Kind == ELevelKind.DvpPoc ? "POC" : rail.Kind == ELevelKind.DvpVah ? "VAH" : rail.Kind == ELevelKind.DvpVal ? "VAL"
							: rail.Kind == ELevelKind.DvpSigma ? SigmaKey(rail.Z) : null;
						if (key == null || seen.Contains(key)) continue;
						seen.Add(key);
						Ind02Line ln;
						if (!open.TryGetValue(key, out ln))
						{
							ln = new Ind02Line { Key = key, Kind = rail.Kind, SigmaK = rail.Kind == ELevelKind.DvpSigma ? rail.Z : 0 };
							open[key] = ln;
						}
						ln.Points.Add(Pt(r, rail.Price));
					}
					if ((all || st.ShowTrend) && CustomDrawView.IsPrice(r.YhatT))
					{
						seen.Add("TREND");
						Ind02Line ln;
						if (!open.TryGetValue("TREND", out ln)) { ln = new Ind02Line { Key = "TREND", Trend = true }; open["TREND"] = ln; }
						ln.Points.Add(Pt(r, r.YhatT));
					}
				}
				// close fixed lines that did not continue
				if (open.Count > seen.Count)
				{
					var closeKeys = new List<string>();
					foreach (KeyValuePair<string, Ind02Line> kv in open) if (!seen.Contains(kv.Key)) closeKeys.Add(kv.Key);
					foreach (string ck in closeKeys) { done.Add(open[ck]); open.Remove(ck); }
				}
				joinNodes(r, st, all, ELevelKind.DvpHvn, openNodes, done);
				joinNodes(r, st, all, ELevelKind.DvpLvn, openNodes, done);
			}
			foreach (KeyValuePair<string, Ind02Line> kv in open) done.Add(kv.Value);
			done.AddRange(openNodes);
			done.RemoveAll(l => l.Points.Count == 0);
			return done;
		}

		static void joinNodes(Ind02Record r, Ind02Style st, bool all, ELevelKind kind, List<Ind02Line> openNodes, List<Ind02Line> done)
		{
			bool on = all || (kind == ELevelKind.DvpHvn ? st.ShowHvn : st.ShowLvn);
			var prev = new List<Ind02Line>();
			for (int i = openNodes.Count - 1; i >= 0; i--) if (openNodes[i].Kind == kind) { prev.Add(openNodes[i]); openNodes.RemoveAt(i); }
			var nodes = new List<double>();
			if (on && r.HasRails) foreach (Ind02Rail rail in r.Rails) if (rail.Kind == kind && CustomDrawView.IsPrice(rail.Price)) nodes.Add(rail.Price);
			double maxJump = st.NodeJoinMaxAtr * (CustomDrawView.IsPrice(r.Atr) && r.Atr > 0 ? r.Atr : 0);
			var pairs = new List<KeyValuePair<double, KeyValuePair<int, int>>>();
			for (int a = 0; a < nodes.Count; a++)
				for (int b = 0; b < prev.Count; b++)
				{
					double d = Math.Abs(nodes[a] - prev[b].Points[prev[b].Points.Count - 1].Price);
					if (d <= maxJump * (1 + 1e-12)) pairs.Add(new KeyValuePair<double, KeyValuePair<int, int>>(d, new KeyValuePair<int, int>(a, b)));
				}
			pairs.Sort((x, y) => x.Key != y.Key ? x.Key.CompareTo(y.Key) : x.Value.Key != y.Value.Key ? x.Value.Key.CompareTo(y.Value.Key) : x.Value.Value.CompareTo(y.Value.Value));
			var usedN = new bool[nodes.Count]; var usedP = new bool[prev.Count];
			foreach (var p in pairs)
			{
				int a = p.Value.Key, b = p.Value.Value;
				if (usedN[a] || usedP[b]) continue;
				usedN[a] = usedP[b] = true;
				prev[b].Points.Add(Pt(r, nodes[a]));
				openNodes.Add(prev[b]);
			}
			for (int b = 0; b < prev.Count; b++) if (!usedP[b]) done.Add(prev[b]);
			string tag = kind == ELevelKind.DvpHvn ? "HVN" : "LVN";
			for (int a = 0; a < nodes.Count; a++)
				if (!usedN[a])
				{
					var ln = new Ind02Line { Key = tag, Kind = kind };
					ln.Points.Add(Pt(r, nodes[a]));
					openNodes.Add(ln);
				}
		}

		/// <summary>§5 layers a ShadeMode draws, in draw order (sigma bands, value area, confluence ribbon, acceptance ribbon).</summary>
		public static List<EInd02Layer> LayersOf(_IND_02_DvpBands.EDvpShadeMode mode)
		{
			var l = new List<EInd02Layer>();
			bool sigma = mode == _IND_02_DvpBands.EDvpShadeMode.SigmaBands || mode == _IND_02_DvpBands.EDvpShadeMode.All;
			bool va = mode == _IND_02_DvpBands.EDvpShadeMode.ValueArea || mode == _IND_02_DvpBands.EDvpShadeMode.ValueAreaAndTol || mode == _IND_02_DvpBands.EDvpShadeMode.All;
			bool conf = mode == _IND_02_DvpBands.EDvpShadeMode.ConfluenceTol || mode == _IND_02_DvpBands.EDvpShadeMode.ValueAreaAndTol || mode == _IND_02_DvpBands.EDvpShadeMode.All;
			bool acc = mode == _IND_02_DvpBands.EDvpShadeMode.AcceptanceBuffer || mode == _IND_02_DvpBands.EDvpShadeMode.All;
			if (sigma) l.Add(EInd02Layer.Sigma);
			if (va) l.Add(EInd02Layer.ValueArea);
			if (conf) l.Add(EInd02Layer.Confluence);
			if (acc) l.Add(EInd02Layer.Acceptance);
			return l;
		}

		/// <summary>§5 sigma band opacity: ±1σ = BandOpacity, ±2σ = x 0.66, ±3σ = x 0.33.</summary>
		public static double SigmaOpacity(double bandOpacity, int k) { return bandOpacity * (k <= 1 ? 1.0 : k == 2 ? 0.66 : 0.33); }

		/// <summary>§5 polygons over records [lo, hi] in layer order. A band between two rails needs both on the same valid record; a missing
		/// rail or an invalid record splits the polygon. Ribbons wrap each active line (§5 active rails: line on, sigma only with
		/// RibbonOnSigma, never the trend curve) at ± k x the record's ATR.</summary>
		public static List<Ind02Band> Bands(CustomDrawChunkStore<Ind02Record>.View recs, int lo, int hi, Ind02Style st)
		{
			var outp = new List<Ind02Band>();
			foreach (EInd02Layer layer in LayersOf(st.Shade))
			{
				if (layer == EInd02Layer.Sigma)
				{
					for (int k = 3; k >= 1; k--)
					{
						if (!st.SigmaOn(k)) continue;
						pairBands(recs, lo, hi, layer, "±" + SigmaKeys[k] + "σ", st.SigmaShadeColor, SigmaOpacity(st.BandOpacity, k),
							r => RailPrice(r, ELevelKind.DvpSigma, k), r => RailPrice(r, ELevelKind.DvpSigma, -k), outp);
					}
				}
				else if (layer == EInd02Layer.ValueArea)
				{
					pairBands(recs, lo, hi, layer, "VA", st.ValueAreaShadeColor, st.BandOpacity,
						r => RailPrice(r, ELevelKind.DvpVah, double.NaN), r => RailPrice(r, ELevelKind.DvpVal, double.NaN), outp);
				}
				else
				{
					double kAtr = layer == EInd02Layer.Confluence ? st.ConfTol : st.AcceptDelta;
					Color col = layer == EInd02Layer.Confluence ? st.ConfluenceShadeColor : st.AcceptanceShadeColor;
					foreach (Ind02Line ln in Lines(recs, lo, hi, st, false))
					{
						if (ln.Trend) continue;
						if (ln.Kind == ELevelKind.DvpSigma && !st.RibbonOnSigma) continue;
						Ind02Band b = null;
						foreach (Ind02Pt p in ln.Points)
						{
							if (!CustomDrawView.IsPrice(p.Atr) || !(p.Atr > 0)) { if (b != null) { outp.Add(b); b = null; } continue; }
							if (b == null) b = new Ind02Band { Layer = layer, Color = col, Opacity = st.BandOpacity, Key = ln.Key };
							b.Times.Add(p.Time); b.Hi.Add(p.Price + kAtr * p.Atr); b.Lo.Add(p.Price - kAtr * p.Atr);
						}
						if (b != null) outp.Add(b);
					}
				}
			}
			return outp;
		}

		/// <summary>Price of the rail of this kind (VA / POC: the only one; sigma: z == k). NaN when the record has no such rail.</summary>
		public static double RailPrice(Ind02Record r, ELevelKind kind, double z)
		{
			if (!r.HasRails) return double.NaN;
			foreach (Ind02Rail rail in r.Rails)
				if (rail.Kind == kind && (double.IsNaN(z) || Math.Abs(rail.Z - z) < 1e-9)) return rail.Price;
			return double.NaN;
		}

		static void pairBands(CustomDrawChunkStore<Ind02Record>.View recs, int lo, int hi, EInd02Layer layer, string key, Color col, double opacity,
			Func<Ind02Record, double> upper, Func<Ind02Record, double> lower, List<Ind02Band> outp)
		{
			Ind02Band b = null;
			for (int i = lo; i <= hi; i++)
			{
				Ind02Record r = recs[i];
				double u = upper(r), d = lower(r);
				if (!CustomDrawView.IsPrice(u) || !CustomDrawView.IsPrice(d)) { if (b != null) { outp.Add(b); b = null; } continue; }
				if (b == null) b = new Ind02Band { Layer = layer, Color = col, Opacity = opacity, Key = key };
				b.Times.Add(r.Time); b.Hi.Add(Math.Max(u, d)); b.Lo.Add(Math.Min(u, d));
			}
			if (b != null) outp.Add(b);
		}

		/// <summary>IND-00 §6.1: records whose time is in the clamped view, widened by one record on each side so lines reach the edges.
		/// False when nothing is visible.</summary>
		public static bool VisibleRange(CustomDrawView v, CustomDrawChunkStore<Ind02Record>.View recs, out int lo, out int hi)
		{
			lo = 0; hi = -1;
			if (recs == null || recs.Count == 0) return false;
			if (!v.Clamp(recs[0].Time, recs[recs.Count - 1].Time)) return false;
			lo = recs.LowerBound(r => r.Time, v.LeftTime);
			hi = recs.UpperBound(r => r.Time, v.RightTime) - 1;
			if (lo > 0) lo--;
			if (hi < recs.Count - 1) hi++;
			if (hi < lo) return false;
			return true;
		}

		/// <summary>§4 status badge text for a record: stream, degree, R², then WARMUP / WEAK FIT / ROLL / DEG d.</summary>
		public static string Badge(Ind02Record r, Ind02Style st)
		{
			var sb = new StringBuilder("DVP Data");
			sb.Append(st.Ds.ToString(CultureInfo.InvariantCulture));
			if (r.Deg >= 0) sb.Append(" deg ").Append(r.Deg.ToString(CultureInfo.InvariantCulture));
			if (CustomDrawView.IsPrice(r.R2)) sb.Append(" R² ").Append(r.R2.ToString("0.00", CultureInfo.InvariantCulture));
			if (r.Warming || r.Calibrating) sb.Append(" WARMUP");
			if (r.LowR2) sb.Append(" WEAK FIT");
			if (r.RollTruncated || r.CrossesRoll) sb.Append(" ROLL");
			if (r.DegChanged && r.Deg >= 0) sb.Append(" DEG ").Append(r.Deg.ToString(CultureInfo.InvariantCulture));
			if (!r.Valid && !r.Warming && !r.Calibrating && !r.CrossesRoll) sb.Append(" NO FIT");
			return sb.ToString();
		}

		static Color LineColor(Ind02Style st, Ind02Line ln)
		{
			if (ln.Trend) return st.TrendColor;
			switch (ln.Kind)
			{
				case ELevelKind.DvpPoc: return st.PocColor;
				case ELevelKind.DvpVah: case ELevelKind.DvpVal: return st.ValueAreaColor;
				case ELevelKind.DvpHvn: return st.HvnColor;
				case ELevelKind.DvpLvn: return st.LvnColor;
				default: return st.SigmaColor;
			}
		}

		/// <summary>§4 pen: POC 2 px, others 1 px; LVN dotted, sigma dashed, warming / calibrating dashed; dimmed = alpha x 0.5.</summary>
		public static void PenStyle(Ind02Line ln, bool dim, bool dashed, out float width, out DashStyle dash, out double alpha)
		{
			width = !ln.Trend && ln.Kind == ELevelKind.DvpPoc ? 2f : 1f;
			dash = !ln.Trend && ln.Kind == ELevelKind.DvpLvn ? DashStyle.Dot : (!ln.Trend && ln.Kind == ELevelKind.DvpSigma) || dashed ? DashStyle.Dash : DashStyle.Solid;
			alpha = dim ? 0.5 : 1.0;
		}

		/// <summary>BeforeSeries: shading (layer order), then the rail lines, the DEG tick marks and the conf diamonds; then the panel.</summary>
		public static void DrawShapes(Graphics g, CustomDrawView v, Ind02Snapshot s)
		{
			Ind02Style st = s.Style;
			var recs = s.Records;
			int lo, hi;
			if (!VisibleRange(v, recs, out lo, out hi)) { if (st.ShowManifoldPanel) DrawPanel(g, v, s); return; }
			g.SmoothingMode = SmoothingMode.AntiAlias;
			foreach (Ind02Band b in Bands(recs, lo, hi, st)) FillBand(g, v, b);
			foreach (Ind02Line ln in Lines(recs, lo, hi, st, false)) DrawLine(g, v, st, ln);
			using (var tick = new Pen(st.TrendColor, 1f))
				for (int i = lo; i <= hi; i++)
				{
					Ind02Record r = recs[i];
					if (!r.DegChanged) continue;
					float x = v.XOf(r.Time, r.Close);
					if (CustomDrawView.Finite(x)) g.DrawLine(tick, x, v.View.Bottom - 6f, x, v.View.Bottom);
				}
			if (st.ShowConfMarkers)
				using (var br = new SolidBrush(st.ConfMarkerColor))
					for (int i = lo; i <= hi; i++)
					{
						Ind02Record r = recs[i];
						if (r.ConfPrice == null) continue;
						float x = v.XOf(r.Time, r.Close);
						if (!CustomDrawView.Finite(x)) continue;
						foreach (double p in r.ConfPrice)
						{
							float y = v.YOf(p);
							if (!CustomDrawView.Finite(y)) continue;
							g.FillPolygon(br, new[] { new PointF(x, y - 4f), new PointF(x + 4f, y), new PointF(x, y + 4f), new PointF(x - 4f, y) });
						}
					}
			if (st.ShowManifoldPanel) DrawPanel(g, v, s);
		}

		static void FillBand(Graphics g, CustomDrawView v, Ind02Band b)
		{
			int n = b.Times.Count;
			if (n == 0) return;
			var pts = new List<PointF>(2 * n + 2);
			for (int i = 0; i < n; i++) { float x = v.XOf(b.Times[i], b.Hi[i]), y = v.YOf(b.Hi[i]); if (CustomDrawView.Finite(x) && CustomDrawView.Finite(y)) pts.Add(new PointF(x, y)); }
			for (int i = n - 1; i >= 0; i--) { float x = v.XOf(b.Times[i], b.Lo[i]), y = v.YOf(b.Lo[i]); if (CustomDrawView.Finite(x) && CustomDrawView.Finite(y)) pts.Add(new PointF(x, y)); }
			if (pts.Count < 3) return;
			using (var br = new SolidBrush(CustomDrawPalette.WithAlpha(b.Color, b.Opacity))) g.FillPolygon(br, pts.ToArray());
		}

		/// <summary>One line as runs of equal style (a run shares its first point with the previous run so the curve stays joined).</summary>
		static void DrawLine(Graphics g, CustomDrawView v, Ind02Style st, Ind02Line ln)
		{
			int n = ln.Points.Count;
			if (n < 2) return;
			Color c = LineColor(st, ln);
			int start = 0;
			while (start < n - 1)
			{
				Ind02Pt p1 = ln.Points[start + 1];
				int end = start + 1;
				while (end + 1 < n && ln.Points[end + 1].Dim == p1.Dim && ln.Points[end + 1].Dashed == p1.Dashed) end++;
				var pts = new List<PointF>(end - start + 1);
				for (int i = start; i <= end; i++)
				{
					float x = v.XOf(ln.Points[i].Time, ln.Points[i].Price), y = v.YOf(ln.Points[i].Price);
					if (CustomDrawView.Finite(x) && CustomDrawView.Finite(y)) pts.Add(new PointF(x, y));
				}
				if (pts.Count >= 2)
				{
					float w; DashStyle dash; double a;
					PenStyle(ln, p1.Dim, p1.Dashed, out w, out dash, out a);
					using (var pen = new Pen(CustomDrawPalette.WithAlpha(c, a), w) { DashStyle = dash }) g.DrawLines(pen, pts.ToArray());
				}
				start = end;
			}
		}

		/// <summary>§6 newest-bar manifold histogram inside RightMarginPx, rows at YhatT + z x Sigma of the newest record.</summary>
		public static void DrawPanel(Graphics g, CustomDrawView v, Ind02Snapshot s)
		{
			Ind02Style st = s.Style;
			if (st.RightMarginPx < 20) return;
			float x0 = v.View.Right - st.RightMarginPx + 4f, width = st.RightMarginPx - 8f;
			Ind02Manifold m = s.Panel;
			Ind02Record last = s.Records != null && s.Records.Count > 0 ? s.Records[s.Records.Count - 1] : default(Ind02Record);
			using (var font = new Font("Arial", Math.Max(6, st.LabelFontSize)))
			using (var text = new SolidBrush(st.TrendColor))
			{
				if (m == null || !m.Valid || !last.HasRails)
				{
					g.DrawString("NO MANIFOLD", font, text, x0, v.View.Top + 4f);
					return;
				}
				double max = 0;
				foreach (double x in m.Rows) if (x > max) max = x;
				if (!(max > 0)) { g.DrawString("NO MANIFOLD", font, text, x0, v.View.Top + 4f); return; }
				double half = 0.5 * m.Wz * last.Sigma;
				for (int r = 0; r < m.Rows.Length; r++)
				{
					double mid = last.YhatT + m.RowZ[r] * last.Sigma;
					float top, bottom;
					v.BandY(mid - half, mid + half, out top, out bottom);
					if (!CustomDrawView.Finite(top) || !CustomDrawView.Finite(bottom)) continue;
					float len = (float)(width * m.Rows[r] / max);
					Color c = r == m.Poc ? st.PocColor : Array.IndexOf(m.Hvn, r) >= 0 ? st.HvnColor : Array.IndexOf(m.Lvn, r) >= 0 ? st.LvnColor
						: r >= m.VaLo && r <= m.VaHi ? st.ValueAreaColor : st.SigmaColor;
					using (var br = new SolidBrush(CustomDrawPalette.WithAlpha(c, 0.7)))
						g.FillRectangle(br, x0, top, Math.Max(1f, len), Math.Max(1f, bottom - top - 0.5f));
				}
				g.DrawString("MANIFOLD z " + m.Time.ToString(@"yyyy-MM-dd HH\:mm", CultureInfo.InvariantCulture), font, text, x0, v.View.Top + 4f);
			}
		}

		/// <summary>BeforeFGShapes: right-edge labels (name and price at the last visible record, de-collided) and the badge.</summary>
		public static void DrawLabels(Graphics g, CustomDrawView v, Ind02Snapshot s)
		{
			Ind02Style st = s.Style;
			var recs = s.Records;
			int lo, hi;
			if (!VisibleRange(v, recs, out lo, out hi)) return;
			using (var font = new Font("Arial", Math.Max(6, st.LabelFontSize)))
			{
				var texts = new List<string>(); var ys = new List<float>(); var cols = new List<Color>();
				Ind02Record last = recs[hi];
				foreach (Ind02Line ln in Lines(recs, lo, hi, st, false))
				{
					Ind02Pt p = ln.Points[ln.Points.Count - 1];
					if (p.Time != last.Time) continue;
					float y = v.YOf(p.Price);
					if (!CustomDrawView.Finite(y)) continue;
					texts.Add(ln.Key + " " + p.Price.ToString("0.00###", CultureInfo.InvariantCulture)); ys.Add(y); cols.Add(LineColor(st, ln));
				}
				float lh = font.Height;
				var desired = new List<float>(ys.Count); foreach (float y in ys) desired.Add(y - lh / 2f);
				float[] placed = CustomDrawLabels.Decollide(desired, lh, v.View.Top, v.View.Bottom);
				float lx = v.View.Right - Math.Max(0, st.RightMarginPx) + 2f;
				for (int i = 0; i < texts.Count; i++)
					using (var br = new SolidBrush(cols[i])) g.DrawString(texts[i], font, br, lx, placed[i]);
				if (st.ShowBadge)
					using (var br = new SolidBrush(st.TrendColor)) g.DrawString(Badge(last, st), font, br, v.View.Left + 4f, v.View.Top + 4f);
			}
		}
	}
}
