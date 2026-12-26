// _IND_01_VolumeProfile — custom-drawn volume profile indicator built on OUR volume profiles (_ProfileMath.Accumulator, the VPB-1 "Own"
// bar engine), not on MultiCharts' built-in volume profile. Spec: specs/indicators/01-volume-profile-indicator.md (IND-01, Rev 1.2a) on the
// shared custom-draw layer and read-only engine host of specs/indicators/00-custom-draw-foundation.md (IND-00): _CustomDrawHelper.Function.CS,
// _IndicatorEngineHost.Function.CS, _IndicatorHostHelper.Function.CS. Places no orders, sizes nothing, reads no cost rows.
//
// ## 1. Identity
// Indicator id IND-01 (an indicator id, separate from the strategy catalogue ids). Class _IND_01_VolumeProfile : IndicatorObject, IChartCustomDrawer,
// [SameAsSymbol(true)], [UpdateOnEveryTick(false)] (bar-close updates; IOG does not apply to indicators). File lives only in the repo root and is
// listed in PLStudies.csproj (IND-00 §3.1, Ettienne 2026-12-26 t1052u).
//
// ## 2. Provenance
// Requested by Ettienne 2026-12-26 (t1043u): show the profiles the strategies compute (POC, value area, HVN / LVN, naked POCs), compare session
// shapes across the day and compare raw volume with time-of-day-normalized (f-tod) volume. Windows: t1045u / t1046u; presets and BarUniform: t1047u.
//
// ## 7. Instruments
// Futures (CME Globex clock and holiday table, RTH from profile.exchangeRth converted to ET: ES / NQ / MES / MNQ 09:30-16:00, CL 09:00-14:30, GC,
// ZN, 6E their RthRows windows) and stocks / ETFs (NYSE RTH, holidays and 13:00 early closes). Other classes use the trading-day session (SESSION).
//
// ## 8. Data
// Data1 closed bars only. Bar volume (OwnBars). TickLadder is deferred from v1 (IND-00 §8 rule 4, B3): one startup Warning and BarUniform; the
// futures Build Volume On guard still runs for it (futures + Tick Count: Error and exception at StartCalc; non-futures Tick Count is fine).
// Native checks use 2024 data only.
//
// ## 15. Dependencies
// _ProfileMath (Accumulator, ValueAreaExpansion, Prominence, PocIndex), _TodNormaliser (VolumePool, f-tod), InstrumentStreams / InstrumentProfile,
// _CmeSessionClock, _NyseHolidays.Rules, _RollDetector / RollSpliceLocator / RollGapCalibrator (through IndicatorEngineHost), _OrderFlow.FlowEngine
// (VolumeBasisError). Engines are used, never edited.
//
// ## 16. Pitfalls
// MultiCharts calls Draw on the UI thread while CalcBar runs on a worker thread (Step-0 probe 2026-12-26): Draw reads only published immutable
// snapshots (CustomDrawSnapshotBox, CustomDrawChunkStore) and never writes the log itself (CustomDrawLogQueue, drained in CalcBar / StopCalc).
// The probe saw DrawContext.FinalDraw false on every phase, so drawing is gated on the phase only (BeforeSeries shapes, BeforeFGShapes labels).
// Inside an IndicatorObject, Environment is the MultiCharts property: System.Environment is always written in full. Accumulator.Add skips bars
// with h < l or l <= 0; they are counted and logged once.
//
// ## 17. Parameters
// All inputs are research-tunable display settings; none is a trading parameter. Percent, opacity and fraction inputs are 0-1 fractions
// (1 = 100%). An invalid input logs Error naming the input, its value and the allowed range, then StartCalc throws ArgumentException.
//
// Input: ProfileWindow
// Purpose: which bars form each profile (IND-01 §4)
// Default: RthSession
// Units: EProfileWindow
// Range: RthSession, GlobexDay, Weekly, CompositeN, VisibleRange, EveryNBars, CustomWindows
// Effect: selects the session-driven, rolling, visible-range, bar-count or custom ET slice windows
// Interactions: CompositeSessions / CompositeSource, VisibleRangeMaxBars, EveryNBars*, CustomWindows*
// Fixed or research-tuned: research-tuned (display)
//
// Input: ProfileSource
// Purpose: where row volume comes from
// Default: OwnBars
// Units: EVpSource
// Range: OwnBars, TickLadder
// Effect: OwnBars spreads bar volume; TickLadder is deferred from v1: one startup Warning, BarUniform is used, badge LADDER→BARUNIFORM
// Interactions: TickLadder runs the futures Build Volume On guard (futures + Tick Count: Error and exception)
// Fixed or research-tuned: research-tuned (display)
//
// Input: Distribution
// Purpose: how one bar's volume is spread over its rows
// Default: BarUniform
// Units: EVpDistribution
// Range: BarUniform (Accumulator mode 2), Close (mode 1), Typical (mode 3)
// Effect: BarUniform spreads evenly low to high; Close puts it at the close row; Typical at (h + l + c) / 3
// Interactions: forced to BarUniform when ProfileSource = TickLadder (v1)
// Fixed or research-tuned: research-tuned (display)
//
// Input: WeightMode
// Purpose: raw volume or time-of-day normalized volume
// Default: Raw
// Units: EVolumeWeightMode
// Range: Raw, FTodNormalized
// Effect: FTodNormalized weights each bar by bar volume / M-TOD median of its bucket (capped), badge F-TOD or F-TOD*
// Interactions: FTodSessions, FTodMinSessions, FTodBucketMinutes, FTodMaxMultiplier, FTodRescaleToRawTotal, ShowComparisonOutline
// Fixed or research-tuned: research-tuned (display)
//
// Input: ValueAreaPct
// Purpose: value-area share of the profile volume
// Default: 0.70
// Units: fraction
// Range: 0.50-0.95
// Effect: larger widens VAH-VAL
// Interactions: ShowValueAreaLines, ShowValueAreaBox
// Fixed or research-tuned: research-tuned (display)
//
// Input: NodeProminence
// Purpose: minimum HVN / LVN prominence
// Default: 0.12
// Units: fraction of the largest row
// Range: 0.01-0.50
// Effect: larger keeps fewer, stronger nodes
// Interactions: ShowNodes
// Fixed or research-tuned: research-tuned (display)
//
// Input: MaxWidthPct
// Purpose: histogram width of the longest row
// Default: 0.35
// Units: fraction of the window's pixel width
// Range: (0, 1]
// Effect: larger draws wider histograms
// Interactions: MinProfileWidthPx (CustomWindows floor)
// Fixed or research-tuned: research-tuned (display)
//
// Input: RightAnchorWidthPct
// Purpose: width of right-anchored profiles (CompositeN, VisibleRange)
// Default: 0.20
// Units: fraction of the view width
// Range: (0, 1]
// Effect: larger draws a wider right-side profile
// Interactions: RightMarginPx
// Fixed or research-tuned: research-tuned (display)
//
// Input: ProfileSide
// Purpose: side the histogram grows from
// Default: Left
// Units: EVpSide
// Range: Left, Right
// Effect: Left grows from the window start; Right grows leftward from the window end
// Interactions: MaxWidthPct
// Fixed or research-tuned: research-tuned (display)
//
// Input: CompositeSessions
// Purpose: completed sessions in the composite
// Default: 3
// Units: sessions
// Range: 1-50
// Effect: more sessions smooth the composite
// Interactions: CompositeSource, CompositeIncludeDeveloping; a composite never spans a roll (ROLL-CUT)
// Fixed or research-tuned: research-tuned (display)
//
// Input: CompositeSource
// Purpose: session kind of the composite
// Default: RthSession
// Units: EProfileWindow
// Range: RthSession, GlobexDay
// Effect: RTH or Globex-day sessions
// Interactions: ProfileWindow = CompositeN only
// Fixed or research-tuned: research-tuned (display)
//
// Input: CompositeIncludeDeveloping
// Purpose: add the developing session to the composite
// Default: false
// Units: bool
// Range: true, false
// Effect: true adds the unfinished session
// Interactions: CompositeSessions
// Fixed or research-tuned: research-tuned (display)
//
// Input: VisibleRangeMaxBars
// Purpose: bar cap of the visible-range profile per paint
// Default: 20000
// Units: bars
// Range: 1000-60000
// Effect: beyond the cap bars are evenly strided and the badge shows SAMPLED
// Interactions: ProfileWindow = VisibleRange
// Fixed or research-tuned: research-tuned (display)
//
// Input: EveryNBarsCount
// Purpose: bars per EveryNBars bucket
// Default: 30
// Units: bars
// Range: 2-5000
// Effect: larger buckets
// Interactions: EveryNBarsResetAtSession
// Fixed or research-tuned: research-tuned (display)
//
// Input: EveryNBarsResetAtSession
// Purpose: restart buckets at each session
// Default: true
// Units: bool
// Range: true, false
// Effect: true restarts the count at each trade day (Globex trade day on futures)
// Interactions: EveryNBarsCount
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomWindowsPreset
// Purpose: slice list of CustomWindows
// Default: Auto
// Units: ECustomWindowsPreset
// Range: Auto, FuturesGlobexRth, EquitiesExtendedRth, EquitiesRthOnly, Custom
// Effect: Auto picks FuturesGlobexRth on futures (and other non-stock classes) and EquitiesExtendedRth on stocks / ETFs; Custom reads CustomWindowsSpec
// Interactions: CustomWindowsSpec
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomWindowsSpec
// Purpose: custom ET slices, HH:mm-HH:mm[@label] comma list
// Default: 18:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00
// Units: ET times
// Range: 1-8 windows, start != end, start > end wraps midnight
// Effect: defines the slices when the preset is Custom
// Interactions: read only when CustomWindowsPreset = Custom
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomKeepSlicesSeparate
// Purpose: keep a widened narrow slice out of the next slice's first MinProfileWidthPx pixels
// Default: true
// Units: bool
// Range: true, false
// Effect: false caps every slice at its own width
// Interactions: MinProfileWidthPx
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomColorByWindow
// Purpose: colour each slice with CustomWindowColor1..4
// Default: true
// Units: bool
// Range: true, false
// Effect: false draws every slice with ProfileColor
// Interactions: CustomWindowColor1..4
// Fixed or research-tuned: research-tuned (display)
//
// Input: MinProfileWidthPx
// Purpose: width floor of a CustomWindows slice histogram
// Default: 24
// Units: px
// Range: 4-200
// Effect: keeps narrow open / close slices readable
// Interactions: CustomKeepSlicesSeparate, MaxWidthPct
// Fixed or research-tuned: research-tuned (display)
//
// Input: FTodSessions
// Purpose: completed sessions in the f-tod norm
// Default: 20
// Units: sessions
// Range: 2-100
// Effect: more sessions steady the median
// Interactions: FTodMinSessions
// Fixed or research-tuned: research-tuned (display)
//
// Input: FTodMinSessions
// Purpose: sessions a bucket needs before f-tod applies
// Default: 10
// Units: sessions
// Range: 2-FTodSessions
// Effect: under it the bar uses raw weight and the badge shows F-TOD*
// Interactions: FTodSessions
// Fixed or research-tuned: research-tuned (display)
//
// Input: FTodBucketMinutes
// Purpose: f-tod bucket size
// Default: 1
// Units: minutes
// Range: 1-60
// Effect: a bucket longer than the bar period divides the bucket median by barsPerBucket
// Interactions: Data1 bar period
// Fixed or research-tuned: research-tuned (display)
//
// Input: FTodMaxMultiplier
// Purpose: cap of bar volume / median
// Default: 5.0
// Units: multiplier
// Range: 1-50
// Effect: weight = min(m, cap) × median
// Interactions: WeightMode
// Fixed or research-tuned: research-tuned (display)
//
// Input: FTodRescaleToRawTotal
// Purpose: rescale f-tod rows to the raw total of the profile
// Default: true
// Units: bool
// Range: true, false
// Effect: keeps bar lengths comparable; shape, POC and VA unchanged
// Interactions: ShowComparisonOutline
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowComparisonOutline
// Purpose: outline the other mode's histogram
// Default: false
// Units: bool
// Range: true, false
// Effect: draws Raw over f-tod or f-tod over Raw, with its own POC tick
// Interactions: ComparisonOutlineColor
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowHistogram
// Purpose: draw the histogram rows
// Default: true
// Units: bool
// Range: true, false
// Effect: false hides the rows
// Interactions: FillOpacity, ProfileColor, ValueAreaColor
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowPoc
// Purpose: draw the POC line
// Default: true
// Units: bool
// Range: true, false
// Effect: false hides the POC
// Interactions: PocColor, PocWidthPx
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowNakedPoc
// Purpose: extend untouched POCs to the right
// Default: true
// Units: bool
// Range: true, false
// Effect: a POC extends until a later bar touches it within NakedPocTickTolerance ticks, else to the right edge
// Interactions: NakedPocTickTolerance, NakedPocColor
// Fixed or research-tuned: research-tuned (display)
//
// Input: NakedPocTickTolerance
// Purpose: touch tolerance of a naked POC
// Default: 1
// Units: ticks
// Range: >= 0
// Effect: larger ends naked POCs sooner
// Interactions: ShowNakedPoc
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowValueAreaLines
// Purpose: draw VAH / VAL lines
// Default: true
// Units: bool
// Range: true, false
// Effect: false hides them
// Interactions: ValueAreaLineColor
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowValueAreaBox
// Purpose: shade the value area over the window
// Default: false
// Units: bool
// Range: true, false
// Effect: true shades VAL-VAH
// Interactions: ValueAreaBoxOpacity
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowNodes
// Purpose: draw HVN / LVN markers
// Default: true
// Units: bool
// Range: true, false
// Effect: small triangles at the histogram edge
// Interactions: NodeProminence, HvnColor, LvnColor
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowDeveloping
// Purpose: draw the unfinished window
// Default: true
// Units: bool
// Range: true, false
// Effect: drawn with DevelopingOpacity and a dashed outline
// Interactions: DevelopingOpacity
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowRollMarkers
// Purpose: mark roll bars
// Default: true
// Units: bool
// Range: true, false
// Effect: dashed vertical line labelled ROLL
// Interactions: RollDetection
// Fixed or research-tuned: research-tuned (display)
//
// Input: MaxProfilesRendered
// Purpose: completed profiles kept for drawing
// Default: 20
// Units: profiles
// Range: 1-500
// Effect: older profiles are dropped (the developing one is extra)
// Interactions: MaxHistoryRecords
// Fixed or research-tuned: research-tuned (display)
//
// Input: FillOpacity
// Purpose: histogram fill opacity
// Default: 0.55
// Units: fraction
// Range: 0-1
// Effect: higher is more opaque
// Interactions: ShowHistogram
// Fixed or research-tuned: research-tuned (display)
//
// Input: ValueAreaBoxOpacity
// Purpose: value-area box opacity
// Default: 0.10
// Units: fraction
// Range: 0-1
// Effect: higher is more opaque
// Interactions: ShowValueAreaBox
// Fixed or research-tuned: research-tuned (display)
//
// Input: DevelopingOpacity
// Purpose: developing profile opacity
// Default: 0.35
// Units: fraction
// Range: 0-1
// Effect: higher is more opaque
// Interactions: ShowDeveloping
// Fixed or research-tuned: research-tuned (display)
//
// Input: PocWidthPx
// Purpose: POC line width
// Default: 2
// Units: px
// Range: 1-6
// Effect: thicker POC line
// Interactions: ShowPoc
// Fixed or research-tuned: research-tuned (display)
//
// Input: ProfileColor
// Purpose: rows outside the value area
// Default: SteelBlue
// Units: Color
// Range: any
// Effect: row colour
// Interactions: CustomColorByWindow
// Fixed or research-tuned: research-tuned (display)
//
// Input: ValueAreaColor
// Purpose: rows inside the value area
// Default: CornflowerBlue
// Units: Color
// Range: any
// Effect: row colour
// Interactions: ValueAreaPct
// Fixed or research-tuned: research-tuned (display)
//
// Input: PocColor
// Purpose: POC line
// Default: Red
// Units: Color
// Range: any
// Effect: line colour
// Interactions: ShowPoc
// Fixed or research-tuned: research-tuned (display)
//
// Input: NakedPocColor
// Purpose: naked POC extension
// Default: Goldenrod
// Units: Color
// Range: any
// Effect: line colour
// Interactions: ShowNakedPoc
// Fixed or research-tuned: research-tuned (display)
//
// Input: ValueAreaLineColor
// Purpose: VAH / VAL lines and the VA box
// Default: DarkSlateGray
// Units: Color
// Range: any
// Effect: line colour
// Interactions: ShowValueAreaLines, ShowValueAreaBox
// Fixed or research-tuned: research-tuned (display)
//
// Input: HvnColor
// Purpose: HVN markers
// Default: LightGreen
// Units: Color
// Range: any
// Effect: marker colour
// Interactions: ShowNodes
// Fixed or research-tuned: research-tuned (display)
//
// Input: LvnColor
// Purpose: LVN markers
// Default: Red
// Units: Color
// Range: any
// Effect: marker colour
// Interactions: ShowNodes
// Fixed or research-tuned: research-tuned (display)
//
// Input: ComparisonOutlineColor
// Purpose: comparison outline
// Default: DimGray
// Units: Color
// Range: any
// Effect: outline colour
// Interactions: ShowComparisonOutline
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomWindowColor1
// Purpose: slices 1 and 5
// Default: SteelBlue
// Units: Color
// Range: any
// Effect: slice colour
// Interactions: CustomColorByWindow
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomWindowColor2
// Purpose: slices 2 and 6
// Default: DarkOrange
// Units: Color
// Range: any
// Effect: slice colour
// Interactions: CustomColorByWindow
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomWindowColor3
// Purpose: slices 3 and 7
// Default: SeaGreen
// Units: Color
// Range: any
// Effect: slice colour
// Interactions: CustomColorByWindow
// Fixed or research-tuned: research-tuned (display)
//
// Input: CustomWindowColor4
// Purpose: slices 4 and 8
// Default: MediumVioletRed
// Units: Color
// Range: any
// Effect: slice colour
// Interactions: CustomColorByWindow
// Fixed or research-tuned: research-tuned (display)
//
// Input: RollDetection
// Purpose: roll detector mode of the host (IND-00 §7.6)
// Default: Auto
// Units: EIndRollDetection
// Range: Auto (Table on futures, Off otherwise), Off, Series, Table, SeriesOrTable
// Effect: rolls split Weekly profiles, cut composites and draw ROLL markers
// Interactions: ShowRollMarkers; Table on futures with no roll dates is an Error and an exception
// Fixed or research-tuned: research-tuned (display)
//
// Input: RightMarginPx
// Purpose: right margin strip for right-anchored profiles and labels
// Default: 140
// Units: px
// Range: >= 0
// Effect: right-anchored profiles end this far left of the view's right edge
// Interactions: RightAnchorWidthPct
// Fixed or research-tuned: research-tuned (display)
//
// Input: LabelFontSize
// Purpose: label font size
// Default: 8
// Units: points
// Range: 6-20
// Effect: larger labels
// Interactions: ShowBadge
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowBadge
// Purpose: status badge (window, mode, tags)
// Default: true
// Units: bool
// Range: true, false
// Effect: RAW / F-TOD / F-TOD*, window label, LADDER→BARUNIFORM / ROLL-CUT / SESSION / SAMPLED
// Interactions: LabelFontSize
// Fixed or research-tuned: research-tuned (display)
//
// Input: LogFileName
// Purpose: optional file log
// Default: "" (empty)
// Units: path
// Range: any; empty = no file
// Effect: each line is appended with File.AppendAllText (also Output)
// Interactions: none
// Fixed or research-tuned: research-tuned (display)
//
// Input: MaxHistoryRecords
// Purpose: per-bar records kept (VisibleRange, memory bound)
// Default: 60000
// Units: bars
// Range: 1000-500000
// Effect: older records are dropped from the front, logged once at Info
// Interactions: VisibleRange
// Fixed or research-tuned: research-tuned (display)
//
// ## 19. Validation
// tests/IndicatorDrawTests (VP-T1 .. VP-T14 and IND-00 F-T1 .. F-T18), tests/SandboxCompile (semantic compile against System.Drawing.Common),
// tests/RepoLintTests (indicator rules). Native: IND-01 §9.2 and IND-00 §10.2 on EttienneMiniPC with 2024 data.
//
// ## 21. Log diagnostics
// One startup Info line: IND-01 START symbol, class, tick, session clock, RTH, roll mode, window, preset, source, and the non-default inputs,
// followed by the INSTR line. Warnings: TickLadder v1 fallback. Errors: invalid inputs, the futures Tick Count guard, instrument refusals.
// Draw faults are queued once per distinct message and written on the next CalcBar or in StopCalc.
//
// ## 22. Notes
// The calculation window and the drawing width are separate (§3). Bars are close-stamped: a bar belongs to (start, end] by its ET close time.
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
	public class _IND_01_VolumeProfile : IndicatorObject, IChartCustomDrawer
	{
		//types
		public enum EProfileWindow { RthSession = 0, GlobexDay = 1, Weekly = 2, CompositeN = 3, VisibleRange = 4, EveryNBars = 5, CustomWindows = 6 }
		public enum EVpSource { OwnBars = 0, TickLadder = 1 }
		public enum EVpDistribution { BarUniform = 0, Close = 1, Typical = 2 }
		public enum EVolumeWeightMode { Raw = 0, FTodNormalized = 1 }
		public enum EVpSide { Left = 0, Right = 1 }
		public enum ECustomWindowsPreset { Auto = 0, FuturesGlobexRth = 1, EquitiesExtendedRth = 2, EquitiesRthOnly = 3, Custom = 4 }

		//constants
		internal const int LevelInfo = 0, LevelWarning = 1, LevelError = 2;
		internal const string TickLadderWarning = "TickLadder is not available in v1; using BarUniform";
		const string DefaultCustomSpec = "18:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00";

		//inputs
		[Input] public EProfileWindow ProfileWindow { get; set; }
		[Input] public EVpSource ProfileSource { get; set; }
		[Input] public EVpDistribution Distribution { get; set; }
		[Input] public EVolumeWeightMode WeightMode { get; set; }
		[Input] public double ValueAreaPct { get; set; }
		[Input] public double NodeProminence { get; set; }
		[Input] public double MaxWidthPct { get; set; }
		[Input] public double RightAnchorWidthPct { get; set; }
		[Input] public EVpSide ProfileSide { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public EProfileWindow CompositeSource { get; set; }
		[Input] public bool CompositeIncludeDeveloping { get; set; }
		[Input] public int VisibleRangeMaxBars { get; set; }
		[Input] public int EveryNBarsCount { get; set; }
		[Input] public bool EveryNBarsResetAtSession { get; set; }
		[Input] public ECustomWindowsPreset CustomWindowsPreset { get; set; }
		[Input] public string CustomWindowsSpec { get; set; }
		[Input] public bool CustomKeepSlicesSeparate { get; set; }
		[Input] public bool CustomColorByWindow { get; set; }
		[Input] public int MinProfileWidthPx { get; set; }
		[Input] public int FTodSessions { get; set; }
		[Input] public int FTodMinSessions { get; set; }
		[Input] public int FTodBucketMinutes { get; set; }
		[Input] public double FTodMaxMultiplier { get; set; }
		[Input] public bool FTodRescaleToRawTotal { get; set; }
		[Input] public bool ShowComparisonOutline { get; set; }
		[Input] public bool ShowHistogram { get; set; }
		[Input] public bool ShowPoc { get; set; }
		[Input] public bool ShowNakedPoc { get; set; }
		[Input] public int NakedPocTickTolerance { get; set; }
		[Input] public bool ShowValueAreaLines { get; set; }
		[Input] public bool ShowValueAreaBox { get; set; }
		[Input] public bool ShowNodes { get; set; }
		[Input] public bool ShowDeveloping { get; set; }
		[Input] public bool ShowRollMarkers { get; set; }
		[Input] public int MaxProfilesRendered { get; set; }
		[Input] public double FillOpacity { get; set; }
		[Input] public double ValueAreaBoxOpacity { get; set; }
		[Input] public double DevelopingOpacity { get; set; }
		[Input] public int PocWidthPx { get; set; }
		[Input] public Color ProfileColor { get; set; }
		[Input] public Color ValueAreaColor { get; set; }
		[Input] public Color PocColor { get; set; }
		[Input] public Color NakedPocColor { get; set; }
		[Input] public Color ValueAreaLineColor { get; set; }
		[Input] public Color HvnColor { get; set; }
		[Input] public Color LvnColor { get; set; }
		[Input] public Color ComparisonOutlineColor { get; set; }
		[Input] public Color CustomWindowColor1 { get; set; }
		[Input] public Color CustomWindowColor2 { get; set; }
		[Input] public Color CustomWindowColor3 { get; set; }
		[Input] public Color CustomWindowColor4 { get; set; }
		[Input] public EIndRollDetection RollDetection { get; set; }
		[Input] public int RightMarginPx { get; set; }
		[Input] public int LabelFontSize { get; set; }
		[Input] public bool ShowBadge { get; set; }
		[Input] public string LogFileName { get; set; }
		[Input] public int MaxHistoryRecords { get; set; }

		//fields
		bool m_registered;
		bool m_firstBar;
		bool m_ladderFallback;
		bool m_skipLogged;
		IndicatorEngineHost m_host;
		Ind01Model m_model;
		Ind01Style m_style;
		readonly CustomDrawSnapshotBox<Ind01Snapshot> m_box = new CustomDrawSnapshotBox<Ind01Snapshot>();
		readonly CustomDrawLogQueue m_drawLog = new CustomDrawLogQueue();
		readonly Ind01Painter m_painter = new Ind01Painter();
		long m_revision;
		string m_logFile = "";

		//interface methods
		public _IND_01_VolumeProfile(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			ProfileWindow = EProfileWindow.RthSession;
			ProfileSource = EVpSource.OwnBars;
			Distribution = EVpDistribution.BarUniform;
			WeightMode = EVolumeWeightMode.Raw;
			ValueAreaPct = 0.70;
			NodeProminence = 0.12;
			MaxWidthPct = 0.35;
			RightAnchorWidthPct = 0.20;
			ProfileSide = EVpSide.Left;
			CompositeSessions = 3;
			CompositeSource = EProfileWindow.RthSession;
			CompositeIncludeDeveloping = false;
			VisibleRangeMaxBars = 20000;
			EveryNBarsCount = 30;
			EveryNBarsResetAtSession = true;
			CustomWindowsPreset = ECustomWindowsPreset.Auto;
			CustomWindowsSpec = DefaultCustomSpec;
			CustomKeepSlicesSeparate = true;
			CustomColorByWindow = true;
			MinProfileWidthPx = 24;
			FTodSessions = 20;
			FTodMinSessions = 10;
			FTodBucketMinutes = 1;
			FTodMaxMultiplier = 5.0;
			FTodRescaleToRawTotal = true;
			ShowComparisonOutline = false;
			ShowHistogram = true;
			ShowPoc = true;
			ShowNakedPoc = true;
			NakedPocTickTolerance = 1;
			ShowValueAreaLines = true;
			ShowValueAreaBox = false;
			ShowNodes = true;
			ShowDeveloping = true;
			ShowRollMarkers = true;
			MaxProfilesRendered = 20;
			FillOpacity = 0.55;
			ValueAreaBoxOpacity = 0.10;
			DevelopingOpacity = 0.35;
			PocWidthPx = 2;
			ProfileColor = Color.SteelBlue;
			ValueAreaColor = Color.CornflowerBlue;
			PocColor = Color.Red;
			NakedPocColor = Color.Goldenrod;
			ValueAreaLineColor = Color.DarkSlateGray;
			HvnColor = Color.LightGreen;
			LvnColor = Color.Red;
			ComparisonOutlineColor = Color.DimGray;
			CustomWindowColor1 = Color.SteelBlue;
			CustomWindowColor2 = Color.DarkOrange;
			CustomWindowColor3 = Color.SeaGreen;
			CustomWindowColor4 = Color.MediumVioletRed;
			RollDetection = EIndRollDetection.Auto;
			RightMarginPx = 140;
			LabelFontSize = 8;
			ShowBadge = true;
			LogFileName = "";
			MaxHistoryRecords = 60000;
			Register();
		}

		protected override void StartCalc()
		{
			m_logFile = LogFileName ?? "";
			m_drawLog.Reset();
			m_firstBar = true;
			m_skipLogged = false;
			m_ladderFallback = false;
			m_revision = 0;
			m_box.Publish(null);
			m_painter.Reset();
			ValidateInputs();
			List<Ind01Slice> slices = null;
			if (ProfileWindow == EProfileWindow.CustomWindows && CustomWindowsPreset == ECustomWindowsPreset.Custom)
				slices = ParseOrThrow(CustomWindowsSpec, "CustomWindowsSpec");   // the preset lists are checked after the asset class is known

			IInstrumentSettings info = Bars.Info;
			string name = info.Name ?? "";
			if (ProfileSource == EVpSource.TickLadder)
			{
				// IND-00 §8 rule 4 (B3): the futures footprint guard runs for TickLadder; v1 then falls back to BarUniform
				string guard = _OrderFlow.FlowEngine.VolumeBasisError(_IndicatorHostHelper.IsFuturesCategory(info.Category), _IndicatorHostHelper.VolumeBasisOf(info.BVO), "Data1 " + name);
				if (guard != null) { Log(LevelError, guard); throw new InvalidOperationException("IND-01: " + guard); }
				Log(LevelWarning, TickLadderWarning);
				m_ladderFallback = true;
			}

			// IND-00 §7.1 step 1: instrument part of the profile (StartCalc); session fields wait for FirstBar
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

			Ind01Config cfg = BuildConfig(cls, slices, BarPeriodMinutes(info.Resolution.Type, (double)info.Resolution.Size));
			m_style = BuildStyle();
			m_model = new Ind01Model(cfg, (lvl, msg) => Log(lvl, msg));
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
				bar = cur, time = Bars.Time[0], o = Bars.Open[0], h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0], v = Bars.Volume[0],
				up = Bars.UpTicks[0], down = Bars.DownTicks[0], prevClose = cur > 1 ? Bars.Close[1] : double.NaN
			};
			HostRoll roll;
			RingBar rb = m_host.Step(hb, out roll);
			m_model.OnBar(rb, m_host.ToEt(hb.time), roll.Reset);
			if (Bars.LastBarOnChart || Environment.IsRealTimeCalc) Publish();
		}

		protected override void StopCalc()
		{
			DrainDrawLog();
			Detach();
		}

		protected override void Destroy()
		{
			DrainDrawLog();   // PR #247 note 4: same as StopCalc, so a fault queued by the last paint is still written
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
			Ind01Snapshot snap = m_box.Get();
			if (snap == null || snap.IsEmpty) return;
			Graphics g = context.graphics;
			GraphicsState state = g.Save();
			try
			{
				g.SetClip(view);
				CustomDrawView v = CustomDrawView.From(new Ind01Coords(context.Environment), view);
				if (phase == EDrawPhases.BeforeSeries) m_painter.DrawShapes(g, v, snap);
				else m_painter.DrawLabels(g, v, snap);
			}
			catch (Exception ex)
			{
				LogDrawErrorOnce(ex);
			}
			finally
			{
				g.Restore(state);
			}
		}

		void LogDrawErrorOnce(Exception ex)
		{
			m_drawLog.EnqueueOnce(LevelError, "IND-01 draw fault " + ex.GetType().Name + ": " + ex.Message);
		}
		// </draw-path>

		//methods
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
			m_model.Attach(new Ind01Calendar(m_host));
			Log(LevelInfo, "IND-01 START symbol(" + (si.Name ?? "") + ") " + m_host.Describe() + " " + m_model.Describe()
				+ (m_ladderFallback ? " source(TickLadder→BarUniform)" : " source(" + ProfileSource.ToString() + ")")
				+ " nonDefault(" + NonDefaultInputs() + ")" + (instr == null ? "" : " | " + instr));
		}

		void Publish()
		{
			m_revision++;
			Ind01Snapshot s = m_model.BuildSnapshot(m_revision, m_style, m_ladderFallback);
			m_box.Publish(s);
			if (!m_skipLogged && m_model.SkippedBars > 0)
			{
				m_skipLogged = true;
				Log(LevelInfo, "IND-01 " + m_model.SkippedBars.ToString(CultureInfo.InvariantCulture) + " bars skipped by the profile engine (h < l or low <= 0)");
			}
		}

		void DrainDrawLog()
		{
			List<KeyValuePair<int, string>> q = m_drawLog.Take();
			if (q == null) return;
			foreach (KeyValuePair<int, string> e in q) Log(e.Key, e.Value);
		}

		/// <summary>IND-00 §8 rule 5: Output.WriteLine and, when LogFileName is set, one File.AppendAllText per line (no held-open stream).
		/// Calculation thread only (Draw queues through m_drawLog).</summary>
		void Log(int level, string msg)
		{
			string line = (level == LevelError ? "Error " : level == LevelWarning ? "Warning " : "Info ") + msg;
			try { Output.WriteLine(line); } catch (Exception) { }
			if (string.IsNullOrEmpty(m_logFile)) return;
			try { File.AppendAllText(m_logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + line + System.Environment.NewLine); }
			catch (Exception) { }
		}

		static double BarPeriodMinutes(EResolution type, double size)
		{
			switch (type)
			{
				case EResolution.Second: return size / 60.0;
				case EResolution.Minute: return size;
				case EResolution.Hour: return size * 60.0;
				default: return 0;
			}
		}

		List<Ind01Slice> ParseOrThrow(string spec, string inputName)
		{
			List<Ind01Slice> s; string bad;
			if (Ind01Windows.TryParse(spec, out s, out bad)) return s;
			string msg = "IND-01 input " + inputName + " = '" + (spec ?? "") + "' is invalid at '" + bad + "' (allowed: 1-8 windows HH:mm-HH:mm[@label], start != end)";
			Log(LevelError, msg);
			throw new ArgumentException(msg);
		}

		void Bad(string input, string value, string range)
		{
			string msg = "IND-01 input " + input + " = " + value + " is outside " + range;
			Log(LevelError, msg);
			throw new ArgumentException(msg);
		}

		static string D(double x) { return x.ToString("R", CultureInfo.InvariantCulture); }
		static string I(int x) { return x.ToString(CultureInfo.InvariantCulture); }

		/// <summary>IND-00 §4.1: invalid → Error with the input name, value and range, then ArgumentException. Fractions are 0..1.</summary>
		void ValidateInputs()
		{
			if (!(ValueAreaPct >= 0.50 && ValueAreaPct <= 0.95)) Bad("ValueAreaPct", D(ValueAreaPct), "0.50-0.95 (fraction)");
			if (!(NodeProminence >= 0.01 && NodeProminence <= 0.50)) Bad("NodeProminence", D(NodeProminence), "0.01-0.50 (fraction)");
			if (!(MaxWidthPct > 0 && MaxWidthPct <= 1)) Bad("MaxWidthPct", D(MaxWidthPct), "(0, 1] (fraction)");
			if (!(RightAnchorWidthPct > 0 && RightAnchorWidthPct <= 1)) Bad("RightAnchorWidthPct", D(RightAnchorWidthPct), "(0, 1] (fraction)");
			if (CompositeSessions < 1 || CompositeSessions > 50) Bad("CompositeSessions", I(CompositeSessions), "1-50");
			if (CompositeSource != EProfileWindow.RthSession && CompositeSource != EProfileWindow.GlobexDay) Bad("CompositeSource", CompositeSource.ToString(), "RthSession, GlobexDay");
			if (VisibleRangeMaxBars < 1000 || VisibleRangeMaxBars > 60000) Bad("VisibleRangeMaxBars", I(VisibleRangeMaxBars), "1000-60000");
			if (EveryNBarsCount < 2 || EveryNBarsCount > 5000) Bad("EveryNBarsCount", I(EveryNBarsCount), "2-5000");
			if (MinProfileWidthPx < 4 || MinProfileWidthPx > 200) Bad("MinProfileWidthPx", I(MinProfileWidthPx), "4-200");
			if (FTodSessions < 2 || FTodSessions > 100) Bad("FTodSessions", I(FTodSessions), "2-100");
			if (FTodMinSessions < 2 || FTodMinSessions > FTodSessions) Bad("FTodMinSessions", I(FTodMinSessions), "2-FTodSessions (" + I(FTodSessions) + ")");
			if (FTodBucketMinutes < 1 || FTodBucketMinutes > 60) Bad("FTodBucketMinutes", I(FTodBucketMinutes), "1-60");
			if (!(FTodMaxMultiplier >= 1 && FTodMaxMultiplier <= 50)) Bad("FTodMaxMultiplier", D(FTodMaxMultiplier), "1-50");
			if (NakedPocTickTolerance < 0) Bad("NakedPocTickTolerance", I(NakedPocTickTolerance), ">= 0");
			if (MaxProfilesRendered < 1 || MaxProfilesRendered > 500) Bad("MaxProfilesRendered", I(MaxProfilesRendered), "1-500");
			if (!CustomDrawPixels.IsFraction(FillOpacity)) Bad("FillOpacity", D(FillOpacity), "0-1 (fraction)");
			if (!CustomDrawPixels.IsFraction(ValueAreaBoxOpacity)) Bad("ValueAreaBoxOpacity", D(ValueAreaBoxOpacity), "0-1 (fraction)");
			if (!CustomDrawPixels.IsFraction(DevelopingOpacity)) Bad("DevelopingOpacity", D(DevelopingOpacity), "0-1 (fraction)");
			if (PocWidthPx < 1 || PocWidthPx > 6) Bad("PocWidthPx", I(PocWidthPx), "1-6");
			if (RightMarginPx < 0) Bad("RightMarginPx", I(RightMarginPx), ">= 0");
			if (LabelFontSize < 6 || LabelFontSize > 20) Bad("LabelFontSize", I(LabelFontSize), "6-20");
			if (MaxHistoryRecords < 1000 || MaxHistoryRecords > 500000) Bad("MaxHistoryRecords", I(MaxHistoryRecords), "1000-500000");
		}

		Ind01Config BuildConfig(EAssetClass cls, List<Ind01Slice> customSlices, double barPeriodMinutes)
		{
			var c = new Ind01Config();
			c.Window = ProfileWindow;
			c.Mode = m_ladderFallback || Distribution == EVpDistribution.BarUniform ? 2 : Distribution == EVpDistribution.Typical ? 3 : 1;
			c.WeightMode = WeightMode;
			c.ValueAreaPct = ValueAreaPct; c.NodeProminence = NodeProminence;
			c.CompositeSessions = CompositeSessions; c.CompositeSource = CompositeSource; c.CompositeIncludeDeveloping = CompositeIncludeDeveloping;
			c.VisibleRangeMaxBars = VisibleRangeMaxBars;
			c.EveryNBarsCount = EveryNBarsCount; c.EveryNBarsResetAtSession = EveryNBarsResetAtSession;
			c.Preset = CustomWindowsPreset; c.CustomSlices = customSlices;
			c.FTodSessions = FTodSessions; c.FTodMinSessions = FTodMinSessions; c.FTodBucketMinutes = FTodBucketMinutes;
			c.FTodMaxMultiplier = FTodMaxMultiplier; c.FTodRescale = FTodRescaleToRawTotal; c.Comparison = ShowComparisonOutline;
			c.NakedPocTickTolerance = NakedPocTickTolerance; c.MaxProfiles = MaxProfilesRendered; c.MaxHistoryRecords = MaxHistoryRecords;
			c.BarPeriodMinutes = barPeriodMinutes;
			c.Tick = m_host.Tick;
			c.AssetClass = cls;
			return c;
		}

		Ind01Style BuildStyle()
		{
			return new Ind01Style
			{
				Window = ProfileWindow, Side = ProfileSide, MaxWidthPct = MaxWidthPct, RightAnchorWidthPct = RightAnchorWidthPct,
				MinProfileWidthPx = MinProfileWidthPx, KeepSlicesSeparate = CustomKeepSlicesSeparate, ColorByWindow = CustomColorByWindow,
				ShowHistogram = ShowHistogram, ShowPoc = ShowPoc, ShowNakedPoc = ShowNakedPoc, ShowValueAreaLines = ShowValueAreaLines,
				ShowValueAreaBox = ShowValueAreaBox, ShowNodes = ShowNodes, ShowDeveloping = ShowDeveloping, ShowRollMarkers = ShowRollMarkers,
				ShowComparison = ShowComparisonOutline, ShowBadge = ShowBadge, FTodRescale = FTodRescaleToRawTotal, FillOpacity = FillOpacity, ValueAreaBoxOpacity = ValueAreaBoxOpacity,
				DevelopingOpacity = DevelopingOpacity, PocWidthPx = PocWidthPx, RightMarginPx = RightMarginPx, LabelFontSize = LabelFontSize,
				VisibleRangeMaxBars = VisibleRangeMaxBars, Mode = m_ladderFallback || Distribution == EVpDistribution.BarUniform ? 2 : Distribution == EVpDistribution.Typical ? 3 : 1,
				WeightMode = WeightMode, ValueAreaPct = ValueAreaPct, NodeProminence = NodeProminence,
				ProfileColor = ProfileColor, ValueAreaColor = ValueAreaColor, PocColor = PocColor, NakedPocColor = NakedPocColor,
				ValueAreaLineColor = ValueAreaLineColor, HvnColor = HvnColor, LvnColor = LvnColor, ComparisonColor = ComparisonOutlineColor,
				SliceColors = new[] { CustomWindowColor1, CustomWindowColor2, CustomWindowColor3, CustomWindowColor4 }
			};
		}

		/// <summary>IND-00 §8 rule 5: the inputs that differ from their Create() defaults (log only).</summary>
		string NonDefaultInputs()
		{
			var sb = new StringBuilder();
			Action<string, bool, string> add = (n, differs, v) => { if (!differs) return; if (sb.Length > 0) sb.Append(' '); sb.Append(n).Append('=').Append(v); };
			add("ProfileWindow", ProfileWindow != EProfileWindow.RthSession, ProfileWindow.ToString());
			add("ProfileSource", ProfileSource != EVpSource.OwnBars, ProfileSource.ToString());
			add("Distribution", Distribution != EVpDistribution.BarUniform, Distribution.ToString());
			add("WeightMode", WeightMode != EVolumeWeightMode.Raw, WeightMode.ToString());
			add("ValueAreaPct", ValueAreaPct != 0.70, D(ValueAreaPct));
			add("NodeProminence", NodeProminence != 0.12, D(NodeProminence));
			add("MaxWidthPct", MaxWidthPct != 0.35, D(MaxWidthPct));
			add("RightAnchorWidthPct", RightAnchorWidthPct != 0.20, D(RightAnchorWidthPct));
			add("ProfileSide", ProfileSide != EVpSide.Left, ProfileSide.ToString());
			add("CompositeSessions", CompositeSessions != 3, I(CompositeSessions));
			add("CompositeSource", CompositeSource != EProfileWindow.RthSession, CompositeSource.ToString());
			add("CompositeIncludeDeveloping", CompositeIncludeDeveloping, "true");
			add("VisibleRangeMaxBars", VisibleRangeMaxBars != 20000, I(VisibleRangeMaxBars));
			add("EveryNBarsCount", EveryNBarsCount != 30, I(EveryNBarsCount));
			add("EveryNBarsResetAtSession", !EveryNBarsResetAtSession, "false");
			add("CustomWindowsPreset", CustomWindowsPreset != ECustomWindowsPreset.Auto, CustomWindowsPreset.ToString());
			add("CustomWindowsSpec", (CustomWindowsSpec ?? "") != DefaultCustomSpec, "'" + (CustomWindowsSpec ?? "") + "'");
			add("CustomKeepSlicesSeparate", !CustomKeepSlicesSeparate, "false");
			add("CustomColorByWindow", !CustomColorByWindow, "false");
			add("MinProfileWidthPx", MinProfileWidthPx != 24, I(MinProfileWidthPx));
			add("FTodSessions", FTodSessions != 20, I(FTodSessions));
			add("FTodMinSessions", FTodMinSessions != 10, I(FTodMinSessions));
			add("FTodBucketMinutes", FTodBucketMinutes != 1, I(FTodBucketMinutes));
			add("FTodMaxMultiplier", FTodMaxMultiplier != 5.0, D(FTodMaxMultiplier));
			add("FTodRescaleToRawTotal", !FTodRescaleToRawTotal, "false");
			add("ShowComparisonOutline", ShowComparisonOutline, "true");
			add("ShowHistogram", !ShowHistogram, "false");
			add("ShowPoc", !ShowPoc, "false");
			add("ShowNakedPoc", !ShowNakedPoc, "false");
			add("NakedPocTickTolerance", NakedPocTickTolerance != 1, I(NakedPocTickTolerance));
			add("ShowValueAreaLines", !ShowValueAreaLines, "false");
			add("ShowValueAreaBox", ShowValueAreaBox, "true");
			add("ShowNodes", !ShowNodes, "false");
			add("ShowDeveloping", !ShowDeveloping, "false");
			add("ShowRollMarkers", !ShowRollMarkers, "false");
			add("MaxProfilesRendered", MaxProfilesRendered != 20, I(MaxProfilesRendered));
			add("FillOpacity", FillOpacity != 0.55, D(FillOpacity));
			add("ValueAreaBoxOpacity", ValueAreaBoxOpacity != 0.10, D(ValueAreaBoxOpacity));
			add("DevelopingOpacity", DevelopingOpacity != 0.35, D(DevelopingOpacity));
			add("PocWidthPx", PocWidthPx != 2, I(PocWidthPx));
			add("RollDetection", RollDetection != EIndRollDetection.Auto, RollDetection.ToString());
			add("RightMarginPx", RightMarginPx != 140, I(RightMarginPx));
			add("LabelFontSize", LabelFontSize != 8, I(LabelFontSize));
			add("ShowBadge", !ShowBadge, "false");
			add("LogFileName", !string.IsNullOrEmpty(LogFileName), "'" + LogFileName + "'");
			add("MaxHistoryRecords", MaxHistoryRecords != 60000, I(MaxHistoryRecords));
			return sb.Length == 0 ? "none" : sb.ToString();
		}

		/// <summary>IND-00 §10.1 IChartCoords over IDrawDataEnviroment (required contract only: Point2ChartPoint, ChartPoint2Point, Price2Y,
		/// IsAxisSemilog, IsAxisInvert, ChartBarCloseDistance; no bar-index conversion).</summary>
		sealed class Ind01Coords : IChartCoords
		{
			readonly IDrawDataEnviroment m_env;
			public Ind01Coords(IDrawDataEnviroment env) { m_env = env; }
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

	/// <summary>IND-01 §4.7: one ET slice (start, end], wrapping midnight when Start &gt; End.</summary>
	internal sealed class Ind01Slice
	{
		public int Index;
		public TimeSpan Start, End;
		public bool Wraps;
		public string Label;
		public string Text { get { return string.IsNullOrEmpty(Label) ? Hm(Start) + "-" + Hm(End) : Label; } }
		internal static string Hm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>IND-01 §4.7: CustomWindows presets and the spec grammar window := HH:mm "-" HH:mm ["@" label], 1-8 windows.</summary>
	internal static class Ind01Windows
	{
		public const int MaxWindows = 8;
		public const string FuturesGlobexRth = "18:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00";
		public const string EquitiesExtendedRth = "04:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00,16:00-20:00";
		public const string EquitiesRthOnly = "09:30-10:30,10:30-15:00,15:00-16:00";

		/// <summary>The preset actually used: Auto → FuturesGlobexRth on futures (and non-stock classes), EquitiesExtendedRth on stocks / ETFs.</summary>
		public static _IND_01_VolumeProfile.ECustomWindowsPreset Effective(_IND_01_VolumeProfile.ECustomWindowsPreset p, EAssetClass cls)
		{
			if (p != _IND_01_VolumeProfile.ECustomWindowsPreset.Auto) return p;
			return cls == EAssetClass.Stock ? _IND_01_VolumeProfile.ECustomWindowsPreset.EquitiesExtendedRth : _IND_01_VolumeProfile.ECustomWindowsPreset.FuturesGlobexRth;
		}

		/// <summary>Slice list text of a named preset; Custom returns customSpec verbatim.</summary>
		public static string SpecOf(_IND_01_VolumeProfile.ECustomWindowsPreset p, EAssetClass cls, string customSpec)
		{
			switch (Effective(p, cls))
			{
				case _IND_01_VolumeProfile.ECustomWindowsPreset.EquitiesExtendedRth: return EquitiesExtendedRth;
				case _IND_01_VolumeProfile.ECustomWindowsPreset.EquitiesRthOnly: return EquitiesRthOnly;
				case _IND_01_VolumeProfile.ECustomWindowsPreset.Custom: return customSpec ?? "";
				default: return FuturesGlobexRth;
			}
		}

		/// <summary>Parses a slice list. False with the offending token (empty, bad token, bad time, start == end, more than 8 windows).</summary>
		public static bool TryParse(string spec, out List<Ind01Slice> slices, out string badToken)
		{
			slices = new List<Ind01Slice>(); badToken = null;
			if (string.IsNullOrWhiteSpace(spec)) { badToken = "(empty)"; return false; }
			string[] parts = spec.Split(',');
			if (parts.Length > MaxWindows) { badToken = parts[MaxWindows].Trim() + " (more than " + MaxWindows.ToString(CultureInfo.InvariantCulture) + " windows)"; return false; }
			for (int i = 0; i < parts.Length; i++)
			{
				string tok = parts[i].Trim();
				string label = null, range = tok;
				int at = tok.IndexOf('@');
				if (at >= 0)
				{
					label = tok.Substring(at + 1).Trim(); range = tok.Substring(0, at).Trim();
					if (label.Length == 0 || label.Length > 16 || !LabelOk(label)) { badToken = tok; slices.Clear(); return false; }
				}
				int dash = range.IndexOf('-');
				TimeSpan s, e;
				if (dash <= 0 || !TryHm(range.Substring(0, dash).Trim(), out s) || !TryHm(range.Substring(dash + 1).Trim(), out e) || s == e)
				{ badToken = tok.Length == 0 ? "(empty)" : tok; slices.Clear(); return false; }
				slices.Add(new Ind01Slice { Index = i, Start = s, End = e, Wraps = s > e, Label = label });
			}
			return true;
		}

		static bool LabelOk(string l)
		{
			foreach (char c in l) if (!(char.IsLetterOrDigit(c) || c == ' ')) return false;
			return true;
		}

		/// <summary>24-hour HH:mm (00:00-23:59), digits only.</summary>
		public static bool TryHm(string s, out TimeSpan t)
		{
			t = TimeSpan.Zero;
			if (s == null || s.Length != 5 || s[2] != ':') return false;
			for (int i = 0; i < 5; i++) if (i != 2 && !(s[i] >= '0' && s[i] <= '9')) return false;
			int h = (s[0] - '0') * 10 + (s[1] - '0'), m = (s[3] - '0') * 10 + (s[4] - '0');
			if (h > 23 || m > 59) return false;
			t = new TimeSpan(h, m, 0);
			return true;
		}

		/// <summary>Rule 1 / 2: a close-stamped bar at ET clock t is in (start, end]; a wrapping slice holds t &gt; start or t ≤ end.</summary>
		public static bool Contains(Ind01Slice s, TimeSpan t) { return s.Wraps ? (t > s.Start || t <= s.End) : (t > s.Start && t <= s.End); }

		/// <summary>Rule 5: true when any two slices overlap (logged once at Info).</summary>
		public static bool AnyOverlap(List<Ind01Slice> s)
		{
			for (int i = 0; i < s.Count; i++)
				for (int j = i + 1; j < s.Count; j++)
					if (Overlap(s[i], s[j])) return true;
			return false;
		}

		static bool Overlap(Ind01Slice a, Ind01Slice b)
		{
			// sample every minute of the day (close-stamped, so minute m stands for the bar closing at m)
			for (int m = 0; m < 1440; m++) { TimeSpan t = TimeSpan.FromMinutes(m); if (Contains(a, t) && Contains(b, t)) return true; }
			return false;
		}
	}

	/// <summary>The calculation settings of the model (copied from the inputs in StartCalc).</summary>
	internal sealed class Ind01Config
	{
		public _IND_01_VolumeProfile.EProfileWindow Window;
		public int Mode = 2;   // Accumulator mode: 2 BarUniform, 1 Close, 3 Typical
		public _IND_01_VolumeProfile.EVolumeWeightMode WeightMode;
		public double ValueAreaPct = 0.70, NodeProminence = 0.12;
		public int CompositeSessions = 3;
		public _IND_01_VolumeProfile.EProfileWindow CompositeSource;
		public bool CompositeIncludeDeveloping;
		public int VisibleRangeMaxBars = 20000;
		public int EveryNBarsCount = 30;
		public bool EveryNBarsResetAtSession = true;
		public _IND_01_VolumeProfile.ECustomWindowsPreset Preset;
		public List<Ind01Slice> CustomSlices;
		public int FTodSessions = 20, FTodMinSessions = 10, FTodBucketMinutes = 1;
		public double FTodMaxMultiplier = 5.0;
		public bool FTodRescale = true, Comparison;
		public int NakedPocTickTolerance = 1, MaxProfiles = 20, MaxHistoryRecords = 60000;
		public double BarPeriodMinutes;
		public double Tick = 0.25;
		public EAssetClass AssetClass;
		public int ChunkSize = CustomDrawChunkStore<Ind01Bar>.DefaultChunkSize;
	}

	/// <summary>Immutable drawing settings (copied from the inputs in StartCalc; Draw reads them from the snapshot, not from the inputs).</summary>
	internal sealed class Ind01Style
	{
		public _IND_01_VolumeProfile.EProfileWindow Window;
		public _IND_01_VolumeProfile.EVpSide Side;
		public _IND_01_VolumeProfile.EVolumeWeightMode WeightMode;
		public double MaxWidthPct = 0.35, RightAnchorWidthPct = 0.20, FillOpacity = 0.55, ValueAreaBoxOpacity = 0.10, DevelopingOpacity = 0.35;
		public double ValueAreaPct = 0.70, NodeProminence = 0.12;
		public int MinProfileWidthPx = 24, PocWidthPx = 2, RightMarginPx = 140, LabelFontSize = 8, VisibleRangeMaxBars = 20000, Mode = 2;
		public bool KeepSlicesSeparate = true, ColorByWindow = true, ShowHistogram = true, ShowPoc = true, ShowNakedPoc = true, ShowValueAreaLines = true;
		public bool ShowValueAreaBox, ShowNodes = true, ShowDeveloping = true, ShowRollMarkers = true, ShowComparison, ShowBadge = true, FTodRescale = true;
		public Color ProfileColor = Color.SteelBlue, ValueAreaColor = Color.CornflowerBlue, PocColor = Color.Red, NakedPocColor = Color.Goldenrod;
		public Color ValueAreaLineColor = Color.DarkSlateGray, HvnColor = Color.LightGreen, LvnColor = Color.Red, ComparisonColor = Color.DimGray;
		public Color[] SliceColors = { Color.SteelBlue, Color.DarkOrange, Color.SeaGreen, Color.MediumVioletRed };
	}

	/// <summary>Session facts IND-01 needs, in ET (IND-00 §7.1): CME clock for futures, NYSE rules for stocks / ETFs.</summary>
	internal interface IInd01Calendar
	{
		bool IsFuture { get; }
		bool IsStock { get; }
		bool HasRth { get; }
		TimeSpan RthStart { get; }
		TimeSpan RthValueEnd { get; }
		DateTime TradeDate(DateTime et);
		bool ClosedDay(DateTime tradeDate);
		bool NoRthDay(DateTime tradeDate);
		/// <summary>Rule 4: the day's early close or holiday halt (ET), whichever is earlier; null on a normal day.</summary>
		TimeSpan? DayCloseEt(DateTime tradeDate);
		TimeSpan? HaltEt(DateTime tradeDate);
		/// <summary>§4.1: the bar at ET et is in the RTH value window (start, valueEnd], early-close aware; tradeDate is its date.</summary>
		bool InRth(DateTime et, out DateTime tradeDate);
		int TodMinute(DateTime barTime);
		DateTime TodSessionDate(DateTime barTime);
		bool TodHalfDay(DateTime sessionDate);
	}

	/// <summary>IInd01Calendar over IndicatorEngineHost (CME clock with the profile RTH in ET; NYSE holidays / early closes for stocks).</summary>
	internal sealed class Ind01Calendar : IInd01Calendar
	{
		readonly IndicatorEngineHost m_h;
		int m_year = int.MinValue;
		HashSet<DateTime> m_nyse;
		public Ind01Calendar(IndicatorEngineHost host) { m_h = host; }
		public bool IsFuture { get { return m_h.IsFuture; } }
		public bool IsStock { get { return m_h.AssetClass == EAssetClass.Stock; } }
		public bool HasRth { get { return m_h.HasRth; } }
		public TimeSpan RthStart { get { return m_h.RthStartEt; } }
		public TimeSpan RthValueEnd { get { return m_h.RthValueEndEt; } }
		public DateTime TradeDate(DateTime et) { return IsFuture ? m_h.Clock.GlobexDateEt(et) : et.Date; }
		bool nyseHoliday(DateTime d)
		{
			if (d.Year != m_year) { m_year = d.Year; m_nyse = new HashSet<DateTime>(_NyseHolidays.Rules.Holidays(d.Year)); }
			return m_nyse.Contains(d.Date);
		}
		public bool ClosedDay(DateTime d)
		{
			if (IsFuture) return m_h.Clock.IsGlobexClosedDay(d);
			if (IsStock) return d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday || nyseHoliday(d);
			return false;
		}
		public bool NoRthDay(DateTime d) { return IsFuture ? m_h.Clock.IsNoRthDay(d) : ClosedDay(d); }
		public TimeSpan? HaltEt(DateTime d) { return IsFuture ? m_h.Clock.HolidayHaltEt(d) : null; }
		public TimeSpan? DayCloseEt(DateTime d)
		{
			TimeSpan? early;
			if (IsFuture) early = m_h.Clock.RthEarlyCloseEt(d) != null ? m_h.Clock.RthValueEndEt(d) : (TimeSpan?)null;
			else if (IsStock) { string n; early = _NyseHolidays.Rules.EarlyCloseEt(d, out n); }
			else early = null;
			TimeSpan? halt = HaltEt(d);
			if (early == null) return halt;
			if (halt == null) return early;
			return halt.Value < early.Value ? halt : early;
		}
		public bool InRth(DateTime et, out DateTime tradeDate)
		{
			tradeDate = TradeDate(et);
			if (!HasRth) return false;
			if (IsFuture) return m_h.Clock.IsRthValueBarEt(et);
			if (ClosedDay(tradeDate)) return false;
			TimeSpan end = RthValueEnd, t = et.TimeOfDay;
			TimeSpan? close = DayCloseEt(tradeDate);
			if (close != null && close.Value < end) end = close.Value;
			return t > RthStart && t <= end;
		}
		public int TodMinute(DateTime barTime) { return m_h.TodMinuteOfSession(barTime); }
		public DateTime TodSessionDate(DateTime barTime) { return m_h.TradingDayKey(barTime); }
		public bool TodHalfDay(DateTime d)
		{
			if (IsFuture) return m_h.TodHalfDay(d);
			if (IsStock) { string n; return ClosedDay(d) || _NyseHolidays.Rules.EarlyCloseEt(d, out n) != null; }
			return false;
		}
	}

	/// <summary>IND-01 §7: compact per-bar record (time order; chunked store, IND-00 §4.2).</summary>
	internal struct Ind01Bar
	{
		public int bar;
		public DateTime time, et, tradeDate;
		public double o, h, l, c, v, w;   // w = the bar's weight in the active f-tod sense (raw volume when f-tod is off or fell back)
		public bool fallback, roll;
	}

	/// <summary>One built profile (immutable once published).</summary>
	internal sealed class Ind01Profile
	{
		public int Lane;
		public string Label;
		public DateTime Start, End;
		public double Tick;
		public double[] Prices, Active, Other;
		public int Poc, VaLo, VaHi, OtherPoc = -1;
		public int[] Hvn = new int[0], Lvn = new int[0];
		public double Low, High;
		public string ModeBadge = "RAW";
		public bool Developing, CrossesRoll, PostRoll, RollCut, Sampled, RightAnchored;
		public int Bars;
		public double PocPrice { get { return Prices[Poc]; } }
		public double Vah { get { return Prices[VaHi]; } }
		public double Val { get { return Prices[VaLo]; } }
		public double Total(bool active) { double s = 0; double[] a = active ? Active : Other; if (a != null) foreach (double x in a) s += x; return s; }
	}

	/// <summary>One accumulating window (lane). Raw and f-tod accumulators are fed the same bars.</summary>
	internal sealed class Ind01Lane
	{
		public int Index;
		public string Label;
		public long Key = long.MinValue;
		public _ProfileMath.Accumulator Raw, FTod;
		public bool AnyFallback, CrossesRoll, PostRoll;
		public int Bars;
		public DateTime Start, End;
		public Ind01Lane(int index, string label, double tick, bool ftod)
		{
			Index = index; Label = label; Raw = new _ProfileMath.Accumulator(tick); FTod = ftod ? new _ProfileMath.Accumulator(tick) : null;
		}
		public void Add(Ind01Bar b, int mode)
		{
			if (Bars == 0) Start = b.time;
			End = b.time; Bars++;
			Raw.Add(b.bar, b.time, b.o, b.h, b.l, b.c, b.v, mode);
			if (FTod != null) { FTod.Add(b.bar, b.time, b.o, b.h, b.l, b.c, b.w, mode); if (b.fallback) AnyFallback = true; }
		}
	}

	/// <summary>Everything Draw reads for one paint (immutable; swapped by reference, IND-00 §4.2).</summary>
	internal sealed class Ind01Snapshot
	{
		public long Revision;
		public Ind01Style Style;
		public double Tick;
		public Ind01Profile[] Profiles = new Ind01Profile[0];   // sorted by Start (completed + developing)
		public DateTime[] Starts = new DateTime[0], PrefixEnd = new DateTime[0];
		/// <summary>Naked-POC extension end per profile: MinValue = none, MaxValue = untouched (to the right edge), else the touch time.</summary>
		public DateTime[] Extend = new DateTime[0];
		public Ind01Profile Composite;
		public CustomDrawChunkStore<Ind01Bar>.View Bars;
		public DateTime[] RollTimes = new DateTime[0];
		public string WindowLabel = "";
		public bool LadderFallback, SessionFallback;
		public bool IsEmpty { get { return Profiles.Length == 0 && Composite == null && (Bars == null || Bars.Count == 0); } }
	}

	/// <summary>IND-01 §3 / §4.7 widths in pixels.</summary>
	internal static class Ind01Geometry
	{
		/// <summary>Pixel width of a window from its first to its last bar slot.</summary>
		public static float WindowPx(float x0, float x1, float pitch) { return Math.Max(0f, x1 - x0) + Math.Max(1f, pitch); }

		/// <summary>§4.7 per-slice width: MaxWidthPct of the slice's own width, floored at MinProfileWidthPx. A slice narrower than the floor may
		/// extend past its end by up to MinProfileWidthPx, but (KeepSlicesSeparate) never into the next slice's first MinProfileWidthPx pixels;
		/// otherwise it is capped at the slice width. gapToNextPx = pixels from this slice's start to the next slice's start (NaN = none).</summary>
		public static float SliceWidth(float windowPx, double maxWidthPct, int minPx, bool keepSeparate, float gapToNextPx)
		{
			float w = Math.Max((float)(CustomDrawPixels.Clamp01(maxWidthPct) * windowPx), minPx);
			if (!keepSeparate) return Math.Min(w, windowPx);
			w = Math.Min(w, windowPx + minPx);
			if (!float.IsNaN(gapToNextPx)) w = Math.Min(w, Math.Max(windowPx, gapToNextPx - minPx));
			return Math.Max(0f, w);
		}
	}

	/// <summary>IND-01 calculation model (calculation thread only). Builds lanes per window mode, f-tod weights, naked POCs and the published snapshot.</summary>
	internal sealed class Ind01Model
	{
		const long NoKey = long.MinValue;
		const int MaxRollTimes = 512;
		readonly Ind01Config m_cfg;
		readonly Action<int, string> m_log;
		readonly List<Ind01Slice> m_slices;
		readonly CustomDrawChunkStore<Ind01Bar> m_bars;
		readonly List<Ind01Profile> m_done = new List<Ind01Profile>();
		readonly List<NakedEntry> m_naked = new List<NakedEntry>();
		readonly List<DateTime> m_rolls = new List<DateTime>();
		readonly List<Ind01Lane> m_compSessions = new List<Ind01Lane>();
		readonly _TodNormaliser m_tod;
		readonly bool m_ftod;
		readonly double m_barsPerBucket = 1;
		IInd01Calendar m_cal;
		Ind01Lane[] m_lanes;
		bool m_rollCut, m_postRollNext, m_sessionFallback, m_dropLogged;
		long m_nSeq; int m_nCount; DateTime m_nDay = DateTime.MinValue;
		Ind01Profile m_composite;
		bool m_compositeDirty;

		sealed class NakedEntry { public Ind01Profile Profile; public DateTime Touched = DateTime.MinValue; }

		public int SkippedBars { get; private set; }
		public int Records { get { return m_bars.Count; } }
		public IList<Ind01Profile> Completed { get { return m_done; } }
		public string SlicePreset { get; private set; }

		public Ind01Model(Ind01Config cfg, Action<int, string> log)
		{
			m_cfg = cfg; m_log = log ?? ((l, m) => { });
			m_bars = new CustomDrawChunkStore<Ind01Bar>(cfg.ChunkSize > 0 ? cfg.ChunkSize : CustomDrawChunkStore<Ind01Bar>.DefaultChunkSize);
			m_slices = new List<Ind01Slice>();
			if (cfg.Window == _IND_01_VolumeProfile.EProfileWindow.CustomWindows)
			{
				var eff = Ind01Windows.Effective(cfg.Preset, cfg.AssetClass);
				SlicePreset = eff.ToString();
				List<Ind01Slice> s; string bad;
				if (eff == _IND_01_VolumeProfile.ECustomWindowsPreset.Custom && cfg.CustomSlices != null) s = cfg.CustomSlices;
				else if (!Ind01Windows.TryParse(Ind01Windows.SpecOf(eff, cfg.AssetClass, null), out s, out bad)) throw new InvalidOperationException("IND-01 preset " + SlicePreset + " invalid at " + bad);
				m_slices.AddRange(s);
				if (Ind01Windows.AnyOverlap(m_slices)) m_log(_IND_01_VolumeProfile.LevelInfo, "IND-01 CustomWindows slices overlap; a bar in an overlap counts in every slice that contains it");
			}
			m_ftod = cfg.WeightMode == _IND_01_VolumeProfile.EVolumeWeightMode.FTodNormalized || cfg.Comparison;
			if (m_ftod)
			{
				m_tod = new _TodNormaliser { metrics = ETodMetric.Volume, sessions = cfg.FTodSessions, minSessions = cfg.FTodMinSessions, bucketMinutes = cfg.FTodBucketMinutes };
				string err = m_tod.Configure();
				if (err != null) throw new InvalidOperationException("IND-01 f-tod normaliser: " + err);
				if (cfg.BarPeriodMinutes > 0 && cfg.BarPeriodMinutes < cfg.FTodBucketMinutes) m_barsPerBucket = cfg.FTodBucketMinutes / cfg.BarPeriodMinutes;
			}
			newLanes();
		}

		void newLanes()
		{
			int n = m_cfg.Window == _IND_01_VolumeProfile.EProfileWindow.CustomWindows ? m_slices.Count : 1;
			m_lanes = new Ind01Lane[n];
			for (int i = 0; i < n; i++) m_lanes[i] = newLane(i);
		}

		Ind01Lane newLane(int i)
		{
			string label = m_cfg.Window == _IND_01_VolumeProfile.EProfileWindow.CustomWindows ? m_slices[i].Text : WindowLabel(m_cfg.Window);
			return new Ind01Lane(i, label, m_cfg.Tick, m_ftod);
		}

		internal static string WindowLabel(_IND_01_VolumeProfile.EProfileWindow w)
		{
			switch (w)
			{
				case _IND_01_VolumeProfile.EProfileWindow.RthSession: return "RTH";
				case _IND_01_VolumeProfile.EProfileWindow.GlobexDay: return "GLOBEX";
				case _IND_01_VolumeProfile.EProfileWindow.Weekly: return "WEEK";
				case _IND_01_VolumeProfile.EProfileWindow.EveryNBars: return "N-BARS";
				case _IND_01_VolumeProfile.EProfileWindow.CompositeN: return "COMPOSITE";
				case _IND_01_VolumeProfile.EProfileWindow.VisibleRange: return "VISIBLE";
				case _IND_01_VolumeProfile.EProfileWindow.CustomWindows: return "SLICES";
				default: return "VP";
			}
		}

		/// <summary>Binds the session calendar (first bar, after the host learned the instrument).</summary>
		public void Attach(IInd01Calendar calendar) { m_cal = calendar; }

		public string Describe()
		{
			string s = "vp(window(" + m_cfg.Window.ToString() + ") weight(" + m_cfg.WeightMode.ToString() + ") va(" + m_cfg.ValueAreaPct.ToString("0.###", CultureInfo.InvariantCulture)
				+ ") tick(" + m_cfg.Tick.ToString(CultureInfo.InvariantCulture) + ") maxProfiles(" + m_cfg.MaxProfiles.ToString(CultureInfo.InvariantCulture) + ")";
			if (m_slices.Count > 0)
			{
				var parts = new List<string>();
				foreach (Ind01Slice sl in m_slices) parts.Add(Ind01Slice.Hm(sl.Start) + "-" + Ind01Slice.Hm(sl.End) + (sl.Label == null ? "" : "@" + sl.Label));
				s += " slices(" + SlicePreset + ": " + string.Join(",", parts) + ")";
			}
			if (m_cal != null && !m_cal.HasRth) s += " rth(SESSION)";
			return s + ")";
		}

		/// <summary>One closed bar (time order). et = ET bar time; rollReset = the host's roll event / late splice.</summary>
		public void OnBar(RingBar rb, DateTime et, bool rollReset)
		{
			if (m_cal == null) throw new InvalidOperationException("IND-01 model used before Attach");
			Ind01Bar b = new Ind01Bar { bar = rb.bar, time = rb.time, et = et, o = rb.o, h = rb.h, l = rb.l, c = rb.c, v = rb.v, w = rb.v, roll = rollReset };
			b.tradeDate = m_cal.TradeDate(et);
			if (rb.h < rb.l || rb.l <= 0) SkippedBars++;
			if (m_ftod) weigh(ref b);
			m_bars.Append(b);
			if (m_bars.Count > m_cfg.MaxHistoryRecords)
			{
				m_bars.DropFront(m_bars.Count - m_cfg.MaxHistoryRecords);
				if (!m_dropLogged) { m_dropLogged = true; m_log(_IND_01_VolumeProfile.LevelInfo, "IND-01 history store at MaxHistoryRecords(" + m_cfg.MaxHistoryRecords.ToString(CultureInfo.InvariantCulture) + "); oldest bars dropped (VisibleRange history only)"); }
			}
			if (rollReset)
			{
				m_rolls.Add(b.time);
				if (m_rolls.Count > MaxRollTimes) m_rolls.RemoveAt(0);
			}
			touchNaked(b);
			switch (m_cfg.Window)
			{
				case _IND_01_VolumeProfile.EProfileWindow.VisibleRange:
					return;
				case _IND_01_VolumeProfile.EProfileWindow.CustomWindows:
					for (int i = 0; i < m_lanes.Length; i++) route(i, sliceKey(m_slices[i], b), b);
					return;
				case _IND_01_VolumeProfile.EProfileWindow.CompositeN:
					if (rollReset)
					{
						m_compSessions.Clear();
						m_lanes[0] = newLane(0);
						m_rollCut = true; m_compositeDirty = true;
					}
					route(0, keyOf(m_cfg.CompositeSource, b), b);
					if (m_cfg.CompositeIncludeDeveloping) m_compositeDirty = true;
					return;
				case _IND_01_VolumeProfile.EProfileWindow.Weekly:
					if (rollReset && m_lanes[0].Bars > 0)
					{
						m_lanes[0].CrossesRoll = true;
						close(0);
						m_postRollNext = true;
					}
					route(0, keyOf(m_cfg.Window, b), b);
					return;
				default:
					route(0, keyOf(m_cfg.Window, b), b);
					return;
			}
		}

		void route(int i, long key, Ind01Bar b)
		{
			Ind01Lane lane = m_lanes[i];
			if (key == NoKey) { if (lane.Bars > 0) close(i); return; }
			if (lane.Bars > 0 && lane.Key != key) { close(i); lane = m_lanes[i]; }
			if (lane.Bars == 0)
			{
				lane.Key = key;
				if (m_postRollNext) { lane.PostRoll = true; m_postRollNext = false; }
			}
			lane.Add(b, m_cfg.Mode);
		}

		void close(int i)
		{
			Ind01Lane lane = m_lanes[i];
			m_lanes[i] = newLane(i);
			if (m_cfg.Window == _IND_01_VolumeProfile.EProfileWindow.CompositeN)
			{
				m_compSessions.Add(lane);
				while (m_compSessions.Count > m_cfg.CompositeSessions) m_compSessions.RemoveAt(0);
				if (m_compSessions.Count >= m_cfg.CompositeSessions) m_rollCut = false;
				m_compositeDirty = true;
				return;
			}
			Ind01Profile p = Build(lane, false);
			if (p == null) return;
			m_done.Add(p);
			m_naked.Add(new NakedEntry { Profile = p });
			while (m_done.Count > m_cfg.MaxProfiles)
			{
				Ind01Profile old = m_done[0];
				m_done.RemoveAt(0);
				m_naked.RemoveAll(e => ReferenceEquals(e.Profile, old));
			}
		}

		void touchNaked(Ind01Bar b)
		{
			if (!(b.h >= b.l) || !(b.l > 0)) return;
			double tol = m_cfg.NakedPocTickTolerance * m_cfg.Tick + m_cfg.Tick * 1e-6;
			foreach (NakedEntry e in m_naked)
			{
				if (e.Touched != DateTime.MinValue || b.time <= e.Profile.End) continue;
				double poc = e.Profile.PocPrice;
				if (b.l <= poc + tol && b.h >= poc - tol) e.Touched = b.time;
			}
		}

		/// <summary>f-tod: the bar's weight = min(v / median, cap) × median, median = TOD pool median per bar (§4.3). Falls back to raw volume
		/// (flagged) while fewer than FTodMinSessions sessions are pooled or the median is not positive.</summary>
		void weigh(ref Ind01Bar b)
		{
			DateTime sd = m_cal.TodSessionDate(b.time);
			int minute = m_cal.TodMinute(b.time);
			m_tod.Add(b.bar, new TodSample { sessionDate = sd, minuteOfSession = minute, halfDay = m_cal.TodHalfDay(sd), volume = b.v });
			b.w = b.v; b.fallback = false;
			if (!(b.v > 0)) return;
			IList<double> pool = m_tod.VolumePool(minute);
			if (pool == null || pool.Count < m_cfg.FTodMinSessions) { b.fallback = true; return; }
			double med = Median(pool) / m_barsPerBucket;
			if (!(med > 0)) { b.fallback = true; return; }
			b.w = Math.Min(b.v / med, m_cfg.FTodMaxMultiplier) * med;
		}

		internal static double Median(IList<double> xs)
		{
			var a = new List<double>(xs); a.Sort();
			int n = a.Count;
			if (n == 0) return double.NaN;
			return (n & 1) == 1 ? a[n / 2] : 0.5 * (a[n / 2 - 1] + a[n / 2]);
		}

		static long dayKey(DateTime d) { return d.Date.Ticks / TimeSpan.TicksPerDay; }

		long keyOf(_IND_01_VolumeProfile.EProfileWindow w, Ind01Bar b)
		{
			DateTime td;
			switch (w)
			{
				case _IND_01_VolumeProfile.EProfileWindow.RthSession:
					if (m_cal.InRth(b.et, out td)) return dayKey(td);
					if (m_cal.HasRth) return NoKey;
					m_sessionFallback = true;
					return m_cal.ClosedDay(b.tradeDate) ? NoKey : dayKey(b.tradeDate);
				case _IND_01_VolumeProfile.EProfileWindow.GlobexDay:
					return globexKey(b);
				case _IND_01_VolumeProfile.EProfileWindow.Weekly:
					{
						if (m_cal.IsFuture && m_cal.ClosedDay(b.tradeDate)) return NoKey;
						DateTime t = b.tradeDate;
						return dayKey(t.AddDays(-(((int)t.DayOfWeek + 6) % 7)));
					}
				case _IND_01_VolumeProfile.EProfileWindow.EveryNBars:
					{
						if (m_cfg.EveryNBarsResetAtSession && b.tradeDate != m_nDay) { m_nDay = b.tradeDate; m_nCount = 0; m_nSeq++; }
						if (m_nCount >= m_cfg.EveryNBarsCount) { m_nCount = 0; m_nSeq++; }
						m_nCount++;
						return m_nSeq;
					}
				default:
					return NoKey;
			}
		}

		long globexKey(Ind01Bar b)
		{
			if (!m_cal.IsFuture) { m_sessionFallback = true; return m_cal.ClosedDay(b.tradeDate) ? NoKey : dayKey(b.tradeDate); }
			if (m_cal.ClosedDay(b.tradeDate)) return NoKey;
			TimeSpan? halt = m_cal.HaltEt(b.tradeDate);
			if (halt != null && b.et.Date == b.tradeDate && b.et.TimeOfDay > halt.Value) return NoKey;
			return dayKey(b.tradeDate);
		}

		long sliceKey(Ind01Slice s, Ind01Bar b) { return SliceKey(m_cal, s, b.et); }

		/// <summary>§4.7 rules 1-4: the day key of the slice instance holding the ET bar time, or long.MinValue when outside / excluded.</summary>
		internal static long SliceKey(IInd01Calendar cal, Ind01Slice s, DateTime et)
		{
			TimeSpan t = et.TimeOfDay;
			if (!Ind01Windows.Contains(s, t)) return NoKey;
			DateTime td = cal.IsFuture ? cal.TradeDate(et) : (s.Wraps && t > s.Start ? et.Date.AddDays(1) : et.Date);
			if (cal.ClosedDay(td)) return NoKey;
			if (cal.HasRth && cal.NoRthDay(td) && !s.Wraps && s.Start >= cal.RthStart && s.End <= cal.RthValueEnd) return NoKey;
			TimeSpan? close = cal.DayCloseEt(td);
			if (close != null && et.Date == td && t > close.Value) return NoKey;
			return dayKey(td);
		}

		/// <summary>Dense profile of a lane: raw and f-tod rows on one union grid, f-tod rescaled to the raw total (FTodRescale), then VA / POC / nodes.</summary>
		internal Ind01Profile Build(Ind01Lane lane, bool developing)
		{
			Ind01Profile p = BuildRows(lane.Raw, lane.FTod, m_cfg.Tick, m_cfg.FTodRescale, m_cfg.WeightMode, m_cfg.Comparison, m_cfg.ValueAreaPct, m_cfg.NodeProminence);
			if (p == null) return null;
			p.Lane = lane.Index; p.Label = lane.Label; p.Start = lane.Start; p.End = lane.End; p.Bars = lane.Bars;
			p.Developing = developing; p.CrossesRoll = lane.CrossesRoll; p.PostRoll = lane.PostRoll;
			p.ModeBadge = m_cfg.WeightMode == _IND_01_VolumeProfile.EVolumeWeightMode.Raw ? "RAW" : lane.AnyFallback ? "F-TOD*" : "F-TOD";
			return p;
		}

		internal static Ind01Profile BuildRows(_ProfileMath.Accumulator raw, _ProfileMath.Accumulator ftod, double tick, bool rescale,
			_IND_01_VolumeProfile.EVolumeWeightMode mode, bool comparison, double vaPct, double prom)
		{
			if (raw == null || raw.rows.Count == 0) return null;
			long lo = long.MaxValue, hi = long.MinValue;
			foreach (long k in raw.rows.Keys) { if (k < lo) lo = k; if (k > hi) hi = k; }
			if (ftod != null) foreach (long k in ftod.rows.Keys) { if (k < lo) lo = k; if (k > hi) hi = k; }
			int n = (int)Math.Min(200000, hi - lo + 1);
			double[] prices = new double[n], r = new double[n], f = ftod == null ? null : new double[n];
			for (int i = 0; i < n; i++) prices[i] = (lo + i) * tick;
			foreach (var kv in raw.rows) { long i = kv.Key - lo; if (i >= 0 && i < n) r[i] += kv.Value; }
			if (f != null)
			{
				foreach (var kv in ftod.rows) { long i = kv.Key - lo; if (i >= 0 && i < n) f[i] += kv.Value; }
				if (rescale)
				{
					double sr = 0, sf = 0;
					for (int i = 0; i < n; i++) { sr += r[i]; sf += f[i]; }
					if (sf > 0 && sr > 0) { double k = sr / sf; for (int i = 0; i < n; i++) f[i] *= k; }
				}
			}
			bool useF = mode == _IND_01_VolumeProfile.EVolumeWeightMode.FTodNormalized && f != null;
			double[] active = useF ? f : r;
			double[] other = comparison ? (useF ? r : f) : null;
			return Finish(prices, active, other, tick, vaPct, prom);
		}

		internal static Ind01Profile Finish(double[] prices, double[] active, double[] other, double tick, double vaPct, double prom)
		{
			int vlo, vhi, poc;
			if (!_ProfileMath.ValueAreaExpansion(active, vaPct, out vlo, out vhi, out poc)) { poc = Math.Max(0, _ProfileMath.PocIndex(active)); vlo = vhi = poc; }
			var hvn = new List<double[]>(); var lvn = new List<double[]>();
			_ProfileMath.Prominence(active, prom, hvn, lvn);
			var p = new Ind01Profile { Tick = tick, Prices = prices, Active = active, Other = other, Poc = poc, VaLo = vlo, VaHi = vhi, Low = prices[0], High = prices[prices.Length - 1] };
			p.Hvn = nodeIdx(hvn); p.Lvn = nodeIdx(lvn);
			if (other != null) p.OtherPoc = _ProfileMath.PocIndex(other);
			return p;
		}

		static int[] nodeIdx(List<double[]> nodes)
		{
			int[] a = new int[nodes.Count];
			for (int i = 0; i < a.Length; i++) a[i] = (int)nodes[i][0];
			return a;
		}

		Ind01Profile buildComposite()
		{
			var raw = new _ProfileMath.Accumulator(m_cfg.Tick);
			var ft = m_ftod ? new _ProfileMath.Accumulator(m_cfg.Tick) : null;
			var parts = new List<Ind01Lane>(m_compSessions);
			if (m_cfg.CompositeIncludeDeveloping && m_lanes[0].Bars > 0) parts.Add(m_lanes[0]);
			if (parts.Count == 0) return null;
			bool fb = false; int bars = 0;
			foreach (Ind01Lane l in parts)
			{
				foreach (var kv in l.Raw.rows) raw.AddRow(kv.Key, kv.Value);
				if (ft != null && l.FTod != null) foreach (var kv in l.FTod.rows) ft.AddRow(kv.Key, kv.Value);
				fb |= l.AnyFallback; bars += l.Bars;
			}
			Ind01Profile p = BuildRows(raw, ft, m_cfg.Tick, m_cfg.FTodRescale, m_cfg.WeightMode, m_cfg.Comparison, m_cfg.ValueAreaPct, m_cfg.NodeProminence);
			if (p == null) return null;
			p.Lane = 0; p.Start = parts[0].Start; p.End = parts[parts.Count - 1].End; p.Bars = bars; p.RightAnchored = true;
			p.Label = "COMPOSITE " + m_compSessions.Count.ToString(CultureInfo.InvariantCulture) + "/" + m_cfg.CompositeSessions.ToString(CultureInfo.InvariantCulture) + " " + WindowLabel(m_cfg.CompositeSource);
			p.RollCut = m_rollCut && m_compSessions.Count < m_cfg.CompositeSessions;
			p.Developing = parts.Count > m_compSessions.Count;
			p.ModeBadge = m_cfg.WeightMode == _IND_01_VolumeProfile.EVolumeWeightMode.Raw ? "RAW" : fb ? "F-TOD*" : "F-TOD";
			return p;
		}

		/// <summary>Builds the immutable snapshot Draw reads (completed + developing profiles sorted by start, prefix-max ends with naked extensions).</summary>
		public Ind01Snapshot BuildSnapshot(long revision, Ind01Style style, bool ladderFallback)
		{
			var list = new List<Ind01Profile>(m_done);
			var ext = new Dictionary<Ind01Profile, DateTime>();
			foreach (NakedEntry e in m_naked) ext[e.Profile] = e.Touched == DateTime.MinValue ? DateTime.MaxValue : e.Touched;
			bool perWindow = m_cfg.Window != _IND_01_VolumeProfile.EProfileWindow.CompositeN && m_cfg.Window != _IND_01_VolumeProfile.EProfileWindow.VisibleRange;
			if (perWindow && style.ShowDeveloping)
				foreach (Ind01Lane l in m_lanes)
					if (l.Bars > 0) { Ind01Profile d = Build(l, true); if (d != null) list.Add(d); }
			list.Sort((a, b) => a.Start.CompareTo(b.Start));
			var s = new Ind01Snapshot { Revision = revision, Style = style, Tick = m_cfg.Tick, LadderFallback = ladderFallback, SessionFallback = m_sessionFallback };
			s.Profiles = list.ToArray();
			s.Starts = new DateTime[list.Count]; s.Extend = new DateTime[list.Count];
			var ends = new DateTime[list.Count];
			for (int i = 0; i < list.Count; i++)
			{
				DateTime x;
				s.Starts[i] = list[i].Start;
				s.Extend[i] = style.ShowNakedPoc && ext.TryGetValue(list[i], out x) ? x : DateTime.MinValue;
				ends[i] = s.Extend[i] > list[i].End ? s.Extend[i] : list[i].End;
			}
			s.PrefixEnd = CustomDrawPixels.PrefixMax(ends);
			if (m_cfg.Window == _IND_01_VolumeProfile.EProfileWindow.CompositeN)
			{
				if (m_compositeDirty || m_composite == null) { m_composite = buildComposite(); m_compositeDirty = false; }
				s.Composite = m_composite;
			}
			m_bars.Publish();
			s.Bars = m_bars.Snapshot();
			s.RollTimes = m_rolls.ToArray();
			s.WindowLabel = m_cfg.Window == _IND_01_VolumeProfile.EProfileWindow.CompositeN && m_composite != null ? m_composite.Label : WindowLabel(m_cfg.Window);
			return s;
		}

		/// <summary>VisibleRange (§4.5): the profile of the bars in [left, right] from the record view. Over maxBars, every stride-th bar is used
		/// (sampled = true). Same distribution as _ProfileMath.Accumulator.Add (VP-T14). weighted = use the f-tod weight.</summary>
		internal static Ind01Profile BuildVisible(CustomDrawChunkStore<Ind01Bar>.View view, DateTime left, DateTime right, int maxBars, int mode,
			bool weighted, double tick, double vaPct, double prom, out bool sampled)
		{
			bool fallback;
			return BuildVisible(view, left, right, maxBars, mode, weighted, false, false, tick, vaPct, prom, out sampled, out fallback);
		}

		/// <summary>VisibleRange with the comparison outline (PR #247 note 2): comparison = also bin the other weight (raw when f-tod is active,
		/// f-tod when raw is active) into Profile.Other; rescale = scale the f-tod bins to the raw total (FTodRescaleToRawTotal, as BuildRows).
		/// fallback (PR #247 note 1) = a used bar fell back to raw volume while f-tod is active, so the badge reads F-TOD*.</summary>
		internal static Ind01Profile BuildVisible(CustomDrawChunkStore<Ind01Bar>.View view, DateTime left, DateTime right, int maxBars, int mode,
			bool weighted, bool comparison, bool rescale, double tick, double vaPct, double prom, out bool sampled, out bool fallback)
		{
			sampled = false; fallback = false;
			if (view == null || view.Count == 0 || !(tick > 0)) return null;
			int lo = view.LowerBound(r => r.time, left), hi = view.UpperBound(r => r.time, right);
			int n = hi - lo;
			if (n <= 0) return null;
			int stride = maxBars > 0 && n > maxBars ? (n + maxBars - 1) / maxBars : 1;
			sampled = stride > 1;
			long kmin = long.MaxValue, kmax = long.MinValue;
			for (int i = lo; i < hi; i += stride)
			{
				Ind01Bar r = view[i];
				if (r.h < r.l || r.l <= 0) continue;
				long a, b; rowSpan(r, mode, tick, out a, out b);
				if (a < kmin) kmin = a; if (b > kmax) kmax = b;
			}
			if (kmin > kmax) return null;
			int size = (int)Math.Min(200000, kmax - kmin + 1);
			double[] bins = new double[size];
			double[] other = comparison ? new double[size] : null;
			DateTime first = DateTime.MaxValue, last = DateTime.MinValue;
			int used = 0;
			for (int i = lo; i < hi; i += stride)
			{
				Ind01Bar r = view[i];
				if (r.h < r.l || r.l <= 0) continue;
				if (r.time < first) first = r.time; if (r.time > last) last = r.time; used++;
				if (weighted && r.fallback) fallback = true;
				long a, b; rowSpan(r, mode, tick, out a, out b);
				double vol = weighted ? r.w : r.v;
				if (vol > 0) { double each = vol / (b - a + 1); for (long k = a; k <= b; k++) { long j = k - kmin; if (j >= 0 && j < size) bins[j] += each; } }
				if (other != null)
				{
					double ov = weighted ? r.v : r.w;
					if (ov > 0) { double each = ov / (b - a + 1); for (long k = a; k <= b; k++) { long j = k - kmin; if (j >= 0 && j < size) other[j] += each; } }
				}
			}
			double sum = 0; foreach (double x in bins) sum += x;
			if (!(sum > 0)) return null;
			if (other != null && rescale)
			{
				double[] ft = weighted ? bins : other, raw = weighted ? other : bins;
				double sr = 0, sf = 0;
				for (int i = 0; i < size; i++) { sr += raw[i]; sf += ft[i]; }
				if (sf > 0 && sr > 0) { double k = sr / sf; for (int i = 0; i < size; i++) ft[i] *= k; }
			}
			double[] prices = new double[size];
			for (int i = 0; i < size; i++) prices[i] = (kmin + i) * tick;
			Ind01Profile p = Finish(prices, bins, other, tick, vaPct, prom);
			p.Start = first; p.End = last; p.Bars = used; p.Sampled = sampled; p.RightAnchored = true; p.Label = "VISIBLE"; p.Developing = true;
			p.ModeBadge = weighted ? (fallback ? "F-TOD*" : "F-TOD") : "RAW";
			return p;
		}

		static void rowSpan(Ind01Bar r, int mode, double tick, out long a, out long b)
		{
			if (mode == 2) { a = _ProfileMath.Key(r.l, tick); b = _ProfileMath.Key(r.h, tick); }
			else if (mode == 3) a = b = _ProfileMath.Key((r.h + r.l + r.c) / 3.0, tick);
			else a = b = _ProfileMath.Key(r.c, tick);
		}
	}

	/// <summary>IND-01 painter (UI thread only). Reads one immutable snapshot per paint; owns its own VisibleRange cache.</summary>
	internal sealed class Ind01Painter
	{
		/// <summary>VisibleRange recompute is debounced: a new range is rebuilt at most once per this many milliseconds unless the bar count changed.</summary>
		public const double VisibleDebounceMs = 120;
		DateTime m_vLeft, m_vRight; int m_vCount = -1; long m_vRev = -1, m_vDropped = -1; double m_vAt = double.NegativeInfinity;
		Ind01Profile m_visible;
		public int VisibleBuilds { get; private set; }
		Func<double> m_clock = () => (double)System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

		public void Reset() { m_vCount = -1; m_vRev = -1; m_vDropped = -1; m_visible = null; m_vAt = double.NegativeInfinity; }
		internal void SetClock(Func<double> clock) { if (clock != null) m_clock = clock; }

		/// <summary>The VisibleRange profile for this view, from the cache when the range, the record count and the store's eviction counter
		/// (View.Dropped, PR #247 note 3: a MaxHistoryRecords eviction shifts the records under an unchanged count) are unchanged.</summary>
		internal Ind01Profile Visible(CustomDrawView v, Ind01Snapshot s)
		{
			if (s.Bars == null || s.Bars.Count == 0 || !v.HasTime) return null;
			DateTime first = s.Bars[0].time, last = s.Bars[s.Bars.Count - 1].time;
			DateTime left = v.LeftTime < first ? first : v.LeftTime, right = v.RightTime > last ? last : v.RightTime;
			if (left > right) return null;
			double now = m_clock();
			bool sameRecords = s.Bars.Count == m_vCount && s.Bars.Dropped == m_vDropped;
			bool same = left == m_vLeft && right == m_vRight && sameRecords;
			if (same) return m_visible;
			if (sameRecords && now - m_vAt < VisibleDebounceMs && m_visible != null) return m_visible;
			bool sampled, fallback;
			bool weighted = s.Style.WeightMode == _IND_01_VolumeProfile.EVolumeWeightMode.FTodNormalized;
			m_visible = Ind01Model.BuildVisible(s.Bars, left, right, s.Style.VisibleRangeMaxBars, s.Style.Mode, weighted, s.Style.ShowComparison, s.Style.FTodRescale,
				s.Tick, s.Style.ValueAreaPct, s.Style.NodeProminence, out sampled, out fallback);
			m_vLeft = left; m_vRight = right; m_vCount = s.Bars.Count; m_vDropped = s.Bars.Dropped; m_vRev = s.Revision; m_vAt = now;
			VisibleBuilds++;
			return m_visible;
		}

		/// <summary>Indices [lo, hi) of time-overlapping profiles that also overlap the price view (IND-00 §4.3 culling).</summary>
		internal static List<int> VisibleIndices(CustomDrawView v, Ind01Snapshot s)
		{
			var r = new List<int>();
			if (!v.HasTime || s.Profiles.Length == 0) return r;
			int lo, hi;
			CustomDrawPixels.CullRange(s.Starts, s.PrefixEnd, s.Profiles.Length, v.LeftTime, v.RightTime, out lo, out hi);
			for (int i = lo; i < hi; i++)
			{
				Ind01Profile p = s.Profiles[i];
				DateTime end = s.Extend[i] > p.End ? s.Extend[i] : p.End;
				if (!CustomDrawPixels.Overlaps(p.Start, end, v.LeftTime, v.RightTime)) continue;
				if (v.HasPrice && !CustomDrawPixels.PriceOverlaps(p.Low, p.High, v.PriceLow, v.PriceHigh, p.Tick)) continue;
				r.Add(i);
			}
			return r;
		}

		/// <summary>Geometry of one per-window profile: x0/x1 = first / last bar centres, anchor = the histogram base, dir = growth direction.</summary>
		internal struct Frame { public float X0, X1, Pitch, Anchor, Full; public int Dir; public bool Ok; }

		internal static Frame FrameOf(CustomDrawView v, Ind01Snapshot s, int i)
		{
			Ind01Style st = s.Style;
			Ind01Profile p = s.Profiles[i];
			Frame f = new Frame();
			if (p.RightAnchored)
			{
				f.X1 = v.View.Right - st.RightMarginPx; f.X0 = f.X1; f.Pitch = 0; f.Anchor = f.X1; f.Dir = -1;
				f.Full = (float)(CustomDrawPixels.Clamp01(st.RightAnchorWidthPct) * v.View.Width); f.Ok = true;
				return f;
			}
			f.X0 = v.XOf(p.Start, p.PocPrice); f.X1 = v.XOf(p.End, p.PocPrice);
			if (!CustomDrawView.Finite(f.X0) || !CustomDrawView.Finite(f.X1)) return f;
			f.Pitch = Math.Max(1f, v.BarPitchPx);
			float windowPx = Ind01Geometry.WindowPx(f.X0, f.X1, f.Pitch);
			if (st.Window == _IND_01_VolumeProfile.EProfileWindow.CustomWindows)
			{
				float gap = float.NaN;
				for (int j = i + 1; j < s.Profiles.Length; j++)
				{
					if (s.Profiles[j].Start <= p.Start) continue;
					float nx = v.XOf(s.Profiles[j].Start, s.Profiles[j].PocPrice);
					if (CustomDrawView.Finite(nx)) gap = nx - f.X0;
					break;
				}
				f.Full = Ind01Geometry.SliceWidth(windowPx, st.MaxWidthPct, st.MinProfileWidthPx, st.KeepSlicesSeparate, gap);
			}
			else f.Full = (float)(CustomDrawPixels.Clamp01(st.MaxWidthPct) * windowPx);
			float half = f.Pitch / 2f;
			if (st.Side == _IND_01_VolumeProfile.EVpSide.Right) { f.Anchor = f.X1 + half; f.Dir = -1; }
			else { f.Anchor = f.X0 - half; f.Dir = 1; }
			f.Ok = true;
			return f;
		}

		static Color colorOf(Ind01Style st, Ind01Profile p)
		{
			return st.Window == _IND_01_VolumeProfile.EProfileWindow.CustomWindows && st.ColorByWindow ? CustomDrawPalette.ForSlice(p.Lane, st.SliceColors) : st.ProfileColor;
		}

		public void DrawShapes(Graphics g, CustomDrawView v, Ind01Snapshot s)
		{
			Ind01Style st = s.Style;
			if (st.Window == _IND_01_VolumeProfile.EProfileWindow.VisibleRange)
			{
				Ind01Profile p = Visible(v, s);
				if (p != null) drawAnchored(g, v, s, p);
			}
			else if (st.Window == _IND_01_VolumeProfile.EProfileWindow.CompositeN)
			{
				if (s.Composite != null) drawAnchored(g, v, s, s.Composite);
			}
			else
			{
				foreach (int i in VisibleIndices(v, s))
				{
					Frame f = FrameOf(v, s, i);
					if (f.Ok) drawProfile(g, v, s, s.Profiles[i], f, s.Extend[i]);
				}
			}
			if (st.ShowRollMarkers && v.HasTime)
			{
				using (Pen pen = new Pen(CustomDrawPalette.Opaque(st.ValueAreaLineColor), 1f))
				{
					pen.DashStyle = DashStyle.Dash;
					foreach (DateTime t in s.RollTimes)
					{
						if (t < v.LeftTime || t > v.RightTime) continue;
						float x = v.XOf(t, MidPrice(v));
						if (CustomDrawView.Finite(x)) g.DrawLine(pen, x, v.View.Top, x, v.View.Bottom);
					}
				}
			}
		}

		void drawAnchored(Graphics g, CustomDrawView v, Ind01Snapshot s, Ind01Profile p)
		{
			Ind01Style st = s.Style;
			Frame f = new Frame { X1 = v.View.Right - st.RightMarginPx, Anchor = v.View.Right - st.RightMarginPx, Dir = -1, Ok = true };
			f.X0 = f.X1;
			f.Full = (float)(CustomDrawPixels.Clamp01(st.RightAnchorWidthPct) * v.View.Width);
			drawProfile(g, v, s, p, f, DateTime.MinValue);
		}

		void drawProfile(Graphics g, CustomDrawView v, Ind01Snapshot s, Ind01Profile p, Frame f, DateTime extend)
		{
			Ind01Style st = s.Style;
			Color baseColor = colorOf(st, p);
			double alpha = p.Developing && !p.RightAnchored ? st.DevelopingOpacity : st.FillOpacity;
			if (st.ShowValueAreaBox)
			{
				float top, bottom;
				v.BandY(p.Val - p.Tick / 2, p.Vah + p.Tick / 2, out top, out bottom);
				float xl = p.RightAnchored ? f.Anchor - f.Full : f.X0 - f.Pitch / 2f, xr = p.RightAnchored ? f.Anchor : f.X1 + f.Pitch / 2f;
				if (CustomDrawView.Finite(top) && CustomDrawView.Finite(bottom) && xr > xl)
					using (SolidBrush b = new SolidBrush(CustomDrawPalette.WithAlpha(st.ValueAreaColor, st.ValueAreaBoxOpacity))) g.FillRectangle(b, xl, top, xr - xl, Math.Max(1f, bottom - top));
			}
			List<CustomDrawRow> rows = CustomDrawPixels.MergeRows(p.Prices, p.Active, p.Tick, v.YOf, p.Poc, p.VaLo, p.VaHi);
			double max = CustomDrawPixels.PostMergeMax(rows);
			float hTop = float.MaxValue, hBottom = float.MinValue;
			if (st.ShowHistogram)
			{
				using (SolidBrush inVa = new SolidBrush(CustomDrawPalette.WithAlpha(st.ValueAreaColor, alpha)))
				using (SolidBrush outVa = new SolidBrush(CustomDrawPalette.WithAlpha(baseColor, alpha)))
				{
					foreach (CustomDrawRow r in rows)
					{
						float w = CustomDrawPixels.Width(r.Value, max, 1.0, f.Full);
						if (w <= 0f) continue;
						float x = f.Dir > 0 ? f.Anchor : f.Anchor - w;
						g.FillRectangle(r.InValueArea && !(st.Window == _IND_01_VolumeProfile.EProfileWindow.CustomWindows && st.ColorByWindow) ? inVa : outVa, x, r.Top, w, Math.Max(1f, r.Height));
						if (r.Top < hTop) hTop = r.Top; if (r.Bottom > hBottom) hBottom = r.Bottom;
					}
				}
			}
			if (st.ShowComparison && p.Other != null)
			{
				List<CustomDrawRow> other = CustomDrawPixels.MergeRows(p.Prices, p.Other, p.Tick, v.YOf, Math.Max(0, p.OtherPoc), p.VaLo, p.VaHi);
				using (Pen pen = new Pen(CustomDrawPalette.Opaque(st.ComparisonColor), 1f))
				{
					foreach (CustomDrawRow r in other)
					{
						float w = Math.Min(f.Full, CustomDrawPixels.Width(r.Value, max, 1.0, f.Full));
						if (w <= 0f) continue;
						g.DrawRectangle(pen, f.Dir > 0 ? f.Anchor : f.Anchor - w, r.Top, w, Math.Max(1f, r.Height));
					}
					if (p.OtherPoc >= 0)
					{
						float y = v.YOf(p.Prices[p.OtherPoc]);
						if (CustomDrawView.Finite(y)) g.DrawLine(pen, f.Anchor, y, f.Anchor + f.Dir * Math.Min(8f, f.Full), y);
					}
				}
			}
			if (st.ShowValueAreaLines)
			{
				using (Pen pen = new Pen(CustomDrawPalette.Opaque(st.ValueAreaLineColor), 1f))
				{
					hline(g, pen, v.YOf(p.Vah), f.Anchor, f.Anchor + f.Dir * f.Full);
					hline(g, pen, v.YOf(p.Val), f.Anchor, f.Anchor + f.Dir * f.Full);
				}
			}
			float pocY = v.YOf(p.PocPrice);
			if (st.ShowPoc)
				using (Pen pen = new Pen(CustomDrawPalette.Opaque(st.PocColor), Math.Max(1, st.PocWidthPx))) hline(g, pen, pocY, f.Anchor, f.Anchor + f.Dir * f.Full);
			if (st.ShowNakedPoc && extend != DateTime.MinValue && !p.RightAnchored && CustomDrawView.Finite(pocY))
			{
				float xs = f.X1 + f.Pitch / 2f;
				float xe = extend == DateTime.MaxValue ? v.View.Right : v.XOrRight(extend, p.PocPrice);
				using (Pen pen = new Pen(CustomDrawPalette.Opaque(st.NakedPocColor), 1f))
				{
					pen.DashStyle = DashStyle.Dot;
					if (CustomDrawView.Finite(xe) && xe > xs) g.DrawLine(pen, xs, pocY, xe, pocY);
				}
			}
			if (p.Developing && !p.RightAnchored && hBottom > hTop)
				using (Pen pen = new Pen(CustomDrawPalette.Opaque(baseColor), 1f))
				{
					pen.DashStyle = DashStyle.Dash;
					float xl = f.Dir > 0 ? f.Anchor : f.Anchor - f.Full;
					g.DrawRectangle(pen, xl, hTop, Math.Max(1f, f.Full), hBottom - hTop);
				}
		}

		static double MidPrice(CustomDrawView v) { return v.HasPrice ? 0.5 * (v.PriceHigh + v.PriceLow) : 0.0; }

		static void hline(Graphics g, Pen pen, float y, float xa, float xb)
		{
			if (!CustomDrawView.Finite(y)) return;
			g.DrawLine(pen, Math.Min(xa, xb), y, Math.Max(xa, xb), y);
		}

		/// <summary>The badge text: window, weight mode (F-TOD* when any visible profile fell back), and the active tags.</summary>
		internal string BadgeText(CustomDrawView v, Ind01Snapshot s)
		{
			Ind01Style st = s.Style;
			string mode = st.WeightMode == _IND_01_VolumeProfile.EVolumeWeightMode.Raw ? "RAW" : "F-TOD";
			bool rollCut = false, sampled = false;
			if (st.Window == _IND_01_VolumeProfile.EProfileWindow.VisibleRange) { if (m_visible != null) { sampled = m_visible.Sampled; if (m_visible.ModeBadge == "F-TOD*") mode = "F-TOD*"; } }
			else if (st.Window == _IND_01_VolumeProfile.EProfileWindow.CompositeN) { if (s.Composite != null) { rollCut = s.Composite.RollCut; if (s.Composite.ModeBadge == "F-TOD*") mode = "F-TOD*"; } }
			else foreach (int i in VisibleIndices(v, s)) if (s.Profiles[i].ModeBadge == "F-TOD*") mode = "F-TOD*";
			var t = new StringBuilder(s.WindowLabel).Append(' ').Append(mode);
			if (s.LadderFallback) t.Append(" LADDER→BARUNIFORM");
			if (rollCut) t.Append(" ROLL-CUT");
			if (s.SessionFallback) t.Append(" SESSION");
			if (sampled) t.Append(" SAMPLED");
			return t.ToString();
		}

		public void DrawLabels(Graphics g, CustomDrawView v, Ind01Snapshot s)
		{
			Ind01Style st = s.Style;
			using (Font font = new Font("Arial", Math.Max(6, st.LabelFontSize)))
			using (SolidBrush text = new SolidBrush(CustomDrawPalette.Opaque(st.ValueAreaLineColor)))
			{
				if (st.ShowBadge) g.DrawString(BadgeText(v, s), font, text, v.View.Left + 4f, v.View.Top + 4f);
				Ind01Profile anchored = st.Window == _IND_01_VolumeProfile.EProfileWindow.VisibleRange ? m_visible
					: st.Window == _IND_01_VolumeProfile.EProfileWindow.CompositeN ? s.Composite : null;
				if (anchored != null) anchoredLabels(g, v, st, anchored, font);
				else
				{
					foreach (int i in VisibleIndices(v, s))
					{
						Frame f = FrameOf(v, s, i);
						if (!f.Ok) continue;
						Ind01Profile p = s.Profiles[i];
						if (st.ShowNodes) nodes(g, v, st, p, f);
						if (st.Window == _IND_01_VolumeProfile.EProfileWindow.CustomWindows)
						{
							float y = v.YOf(p.High + p.Tick);
							if (CustomDrawView.Finite(y))
								using (SolidBrush b = new SolidBrush(CustomDrawPalette.Opaque(colorOf(st, p)))) g.DrawString(p.Label ?? "", font, b, Math.Min(f.Anchor, f.Anchor + f.Dir * f.Full), y - font.Height);
						}
						if (p.CrossesRoll || p.PostRoll)
						{
							float y = v.YOf(p.Low - p.Tick);
							if (CustomDrawView.Finite(y)) g.DrawString(p.CrossesRoll ? "PRE-ROLL" : "POST-ROLL", font, text, f.X0, y);
						}
					}
				}
				if (st.ShowRollMarkers && v.HasTime)
					foreach (DateTime t in s.RollTimes)
					{
						if (t < v.LeftTime || t > v.RightTime) continue;
						float x = v.XOf(t, MidPrice(v));
						if (CustomDrawView.Finite(x)) g.DrawString("ROLL", font, text, x + 2f, v.View.Top + 4f + font.Height);
					}
			}
		}

		void anchoredLabels(Graphics g, CustomDrawView v, Ind01Style st, Ind01Profile p, Font font)
		{
			float x0 = v.View.Right - st.RightMarginPx;
			Frame f = new Frame { Anchor = x0, X0 = x0, X1 = x0, Dir = -1, Ok = true, Full = (float)(CustomDrawPixels.Clamp01(st.RightAnchorWidthPct) * v.View.Width) };
			if (st.ShowNodes) nodes(g, v, st, p, f);
			var texts = new List<string>(); var ys = new List<float>(); var colors = new List<Color>();
			Action<string, double, Color> add = (name, price, c) =>
			{
				float y = v.YOf(price);
				if (!CustomDrawView.Finite(y)) return;
				texts.Add(name + " " + price.ToString("0.########", CultureInfo.InvariantCulture)); ys.Add(y); colors.Add(c);
			};
			if (st.ShowPoc) add("POC", p.PocPrice, st.PocColor);
			if (st.ShowValueAreaLines) { add("VAH", p.Vah, st.ValueAreaLineColor); add("VAL", p.Val, st.ValueAreaLineColor); }
			if (texts.Count == 0) return;
			var order = new List<int>(); for (int i = 0; i < ys.Count; i++) order.Add(i);
			order.Sort((a, b) => ys[a].CompareTo(ys[b]));
			var desired = new List<float>(); foreach (int i in order) desired.Add(ys[i] - font.Height / 2f);
			float[] placed = CustomDrawLabels.Decollide(desired, font.Height, v.View.Top, v.View.Bottom);
			for (int k = 0; k < order.Count; k++)
				using (SolidBrush b = new SolidBrush(CustomDrawPalette.Opaque(colors[order[k]]))) g.DrawString(texts[order[k]], font, b, x0 + 4f, placed[k]);
			if (!string.IsNullOrEmpty(p.Label)) using (SolidBrush lb = new SolidBrush(CustomDrawPalette.Opaque(st.ValueAreaLineColor))) g.DrawString(p.Label, font, lb, x0 - f.Full, v.View.Bottom - 2f * font.Height);
		}

		static void nodes(Graphics g, CustomDrawView v, Ind01Style st, Ind01Profile p, Frame f)
		{
			float edge = f.Anchor + f.Dir * (f.Full + 2f);
			using (SolidBrush hb = new SolidBrush(CustomDrawPalette.Opaque(st.HvnColor)))
			using (SolidBrush lb = new SolidBrush(CustomDrawPalette.Opaque(st.LvnColor)))
			{
				foreach (int i in p.Hvn) tri(g, hb, edge, v.YOf(p.Prices[i]), f.Dir);
				foreach (int i in p.Lvn) tri(g, lb, edge, v.YOf(p.Prices[i]), f.Dir);
			}
		}

		static void tri(Graphics g, Brush b, float x, float y, int dir)
		{
			if (!CustomDrawView.Finite(y)) return;
			const float s = 4f;
			g.FillPolygon(b, new[] { new PointF(x, y), new PointF(x + dir * s, y - s), new PointF(x + dir * s, y + s) });
		}
	}
}
