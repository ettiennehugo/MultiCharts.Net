// _IND_03_FibonacciLattice — custom-drawn Fibonacci lattice indicator: the M-DVP DV-5 24-ratio lattice as per-bar membership segments
// (SegmentPerBar, never repainted), the G0-F multi-timeframe Fib level sets as rays from their creation bar, swing anchors, ratio labels, confluence
// cluster bands and (Both) the combined highlight. Spec: specs/indicators/03-fibonacci-lattice-indicator.md (IND-03, Rev 1.2a) on the shared
// custom-draw layer and read-only engine host of specs/indicators/00-custom-draw-foundation.md (IND-00). Places no orders, sizes nothing, reads no
// cost rows.
//
// ## 1. Identity
// Indicator id IND-03. Class _IND_03_FibonacciLattice : IndicatorObject, IChartCustomDrawer, [SameAsSymbol(true)], [UpdateOnEveryTick(false)].
// File lives only in the repo root and is listed in PLStudies.csproj (IND-00 §3.1, Ettienne 2026-12-26 t1052u).
//
// ## 2. Provenance
// Requested by Ettienne 2026-12-26 (t1043u): a Fibonacci lattice indicator showing both the M-DVP lattice and the G0-F multi-timeframe Fibs with a
// mode switch; DvpLattice is the default mode (t1047u).
//
// ## 7. Instruments
// DvpLattice: futures and stocks (futures: Table roll detection from the profile, futures PriceAction preset on the lattice pivot engines, pa.OnRoll
// on roll-reset bars). G0-F: FibInstrumentRules.Supported (futures, stocks, spot FX), otherwise Error + throw; tie rule FibInstrumentRules.TieRule;
// roll reset on futures only.
//
// ## 8. Data
// DvpLattice: DvpDataStream closed bars. G0-F: Data1 1-minute or finer, Data2 15-minute, Data3 30-minute, Data4 Daily (FibStream1..3; 0 = off for
// slots 2 and 3). HTF bars are used only when closed (Status Close, or None with time at or before the Data1 time; FibHtfFeed.ClosedBarNumber);
// daily bars only when released (FibHtfFeed.DailyReleased, Globex-keyed on futures). A missing stream logs Error naming it and throws.
//
// ## 15. Dependencies
// _DvpEngine (SnapshotRaw, LatticeOf, RailsFor, ConfluenceOf / FamiliesAt for KD-09), DvpPaBridge, _PriceActionEngine, _FibLevels (FibCore,
// FibHtfFeed, FibAtr5, FibClusterer, FibConfluence, FibConfig.Check, FibWitnessList, FibInstrumentRules), _ProfileMath (prior RTH profile witness),
// IndicatorEngineHost / IndicatorDvpHost / IndicatorHtfRoll. Engines are used, never edited.
//
// ## 16. Pitfalls
// Draw runs on the UI thread: it reads only published immutable snapshots and never logs (faults are queued and written in CalcBar, StopCalc and
// Destroy). FinalDraw was false on every phase in the Step-0 probe, so drawing is gated on the phase only (BeforeSeries shapes, BeforeFGShapes
// labels). DvpLattice / FibLevel lists are engine-owned and reused, so each bar copies them by value (an unchanged level array is shared with the
// previous record). The G0-F feed publishes one Data1 bar late (T-F22), as in _CustomSignal.stepFib. The indicator reads HTF history one bar back
// (FibHtfFeed maxBack 1), so the first feed of a slot drops older bars like a strategy with a small MaxBarsBack.
//
// ## 17. Parameters
// Inputs mirror DvpConfig (fib fields) and FibConfig; set them to a strategy's values to compare. Fixed overrides: DvpConfig.useFib = true,
// journal = null, streams = { DvpDataStream }; FibConfig.enabled = true in G0FibMtf / Both; htfStreams = the enabled FibStream values on the chart.
// Percent, opacity and fraction inputs are 0-1 fractions (1 = 100%). Invalid inputs log Error naming the input and throw ArgumentException.
//
// Input: LatticeMode
// Purpose: which Fibonacci engine is drawn (§2)
// Default: DvpLattice (confirmed by Ettienne 2026-12-26, t1047u)
// Units: enum
// Range: DvpLattice, G0FibMtf, Both
// Effect: DvpLattice = M-DVP 24-ratio lattice segments; G0FibMtf = G0-F multi-timeframe rays and clusters; Both = both plus the combined highlight
// Interactions: DvpDataStream, FibStream1..3, ShowClusters
// Fixed or research-tuned: research-tuned (display)
//
// Input: DvpDataStream
// Purpose: data stream of the DVP lattice engine
// Default: 1
// Units: data stream
// Range: 1 or higher, an existing stream of the Data1 root
// Effect: Data n > 1 uses only closed HTF bars (HtfClosedIndex rule)
// Interactions: LatticeMode
// Fixed or research-tuned: research-tuned
//
// Input: DvpFibRanges
// Purpose: DvpConfig.fibRanges: lattice ranges
// Default: 3
// Units: ranges
// Range: 1-4
// Effect: adds or removes pivot ranges (strength fibPivot << j)
// Interactions: DvpFibPivot
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpFibPivot
// Purpose: DvpConfig.fibPivot: strength of range 1 (range j uses fibPivot << j: 20 / 40 / 80 / 160)
// Default: 20
// Units: bars (pivot strength)
// Range: 2 or more
// Effect: larger swings, slower anchors
// Interactions: DvpFibRanges, DvpFibLookMult
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpFibLookMult
// Purpose: DvpConfig.fibLookMult: anchor lookback = this x strength
// Default: 8
// Units: multiplier
// Range: 1 or more
// Effect: older anchors allowed
// Interactions: DvpFibPivot
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpFibMergeAtr
// Purpose: DvpConfig.fibMerge: levels closer than this merge; also the merged-count band width
// Default: 0.40
// Units: ATR
// Range: 0 or more
// Effect: wider merge bands
// Interactions: ShowClusters
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: DvpFibNearAtr
// Purpose: DvpConfig.fibNear: lattice levels farther than this from the close are clipped
// Default: 14
// Units: ATR
// Range: greater than 0
// Effect: smaller values drop far levels (they leave and re-enter, giving new segments)
// Interactions: none
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibStream1
// Purpose: G0-F timeframe slot 1 data stream
// Default: 2 (15-minute)
// Units: data stream
// Range: 2 or higher
// Effect: slot 1 rays and its witness group
// Interactions: FibStream2, FibStream3
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibStream2
// Purpose: G0-F timeframe slot 2 data stream
// Default: 3 (30-minute)
// Units: data stream
// Range: 0 (off) or 2 or higher
// Effect: slot 2 rays and its witness group
// Interactions: FibStream1, FibStream3
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibStream3
// Purpose: G0-F timeframe slot 3 data stream
// Default: 4 (Daily)
// Units: data stream
// Range: 0 (off) or 2 or higher
// Effect: slot 3 rays and its witness group
// Interactions: FibStream1, FibStream2
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibPivot
// Purpose: FibConfig.pivot: G0-F pivot strength of range 1
// Default: 20
// Units: bars
// Range: 2-100
// Effect: larger swings
// Interactions: FibRanges
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibRanges
// Purpose: FibConfig.ranges: G0-F ranges per slot
// Default: 3
// Units: ranges
// Range: 1-4
// Effect: more level sets
// Interactions: FibPivot
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibRatioSet
// Purpose: FibConfig.ratioSet: ratios drawn
// Default: StandardExt
// Units: enum
// Range: Standard, Core, StandardExt, Wide, Custom
// Effect: changes the level set
// Interactions: FibRatioMask
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibRatioMask
// Purpose: FibConfig.ratioMask: EFibRatio bit mask for Custom
// Default: 0
// Units: bit mask
// Range: read only for Custom (non-zero defined bits)
// Effect: Custom ratio selection
// Interactions: FibRatioSet
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibMinLegAtr
// Purpose: FibConfig.minLegAtr: minimum leg
// Default: 1.5
// Units: ATR of the slot
// Range: 0 or more
// Effect: short legs give no set (EFibEmpty.MinLeg)
// Interactions: FibPivot
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibTolAtr
// Purpose: FibConfig.tolAtr: cluster tolerance
// Default: 0.30
// Units: 5m ATR
// Range: greater than 0, at most 1
// Effect: wider clusters
// Interactions: FibConfMode, FibMinScore
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibConfMode
// Purpose: FibConfig.mode: qualification
// Default: Any
// Units: enum
// Range: MtfOnly, FibPlusFamily, Any
// Effect: FibPlusFamily without a computable witness falls back to Any (one Warning, badge NO WITNESS)
// Interactions: FibWitness*
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibMinScore
// Purpose: FibConfig.minScore: witness groups needed
// Default: 2
// Units: witness groups
// Range: 2-8
// Effect: fewer, stronger clusters
// Interactions: FibConfMode
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibNearAtr
// Purpose: FibConfig.nearAtr: near filter for clustering and ShowOnlyNear
// Default: 6.0
// Units: 5m ATR
// Range: greater than 0
// Effect: levels farther from the last close are not clustered (and hidden with ShowOnlyNear)
// Interactions: ShowOnlyNear
// Fixed or research-tuned: research-tuned (set to the strategy's value to compare)
//
// Input: FibWitnessVp
// Purpose: prior completed RTH volume profile POC / VAH / VAL as a witness
// Default: true
// Units: bool
// Range: true, false
// Effect: adds the VolumeProfile group
// Interactions: FibConfMode
// Fixed or research-tuned: research-tuned
//
// Input: FibWitnessVwap
// Purpose: session VWAP as a witness
// Default: true
// Units: bool
// Range: true, false
// Effect: adds the Vwap group
// Interactions: FibConfMode
// Fixed or research-tuned: research-tuned
//
// Input: FibWitnessPriorDay
// Purpose: prior-day high / low / close as witnesses
// Default: true
// Units: bool
// Range: true, false
// Effect: adds the PriorDay group
// Interactions: FibConfMode
// Fixed or research-tuned: research-tuned
//
// Input: FibWitnessDvp
// Purpose: DVP rails of DvpDataStream as witnesses
// Default: false
// Units: bool
// Range: true, false
// Effect: adds the Dvp group (runs the DVP engine in G0FibMtf mode too)
// Interactions: DvpDataStream
// Fixed or research-tuned: research-tuned
//
// Input: ShowRatioLabels
// Purpose: ratio labels at the right end of each ray / segment
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the labels
// Interactions: LabelFontSize, RightMarginPx
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowAnchors
// Purpose: swing anchors A and B with a thin connector
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the anchors
// Interactions: AnchorColor
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowClusters
// Purpose: confluence cluster bands and DVP merged-count bands
// Default: true
// Units: bool
// Range: true, false
// Effect: hides the bands
// Interactions: ClusterOpacity
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowHistory
// Purpose: keep replaced level sets and ended segments visible (lighter)
// Default: true
// Units: bool
// Range: true, false
// Effect: false draws only current sets and segments active on the newest bar
// Interactions: MaxHistorySets
// Fixed or research-tuned: research-tuned (display)
//
// Input: MaxHistorySets
// Purpose: replaced G0-F level sets kept
// Default: 20
// Units: level sets
// Range: 0-500
// Effect: older replaced sets are dropped
// Interactions: ShowHistory
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowOnlyNear
// Purpose: hide levels farther than FibNearAtr x ATR5 from the last close
// Default: false
// Units: bool
// Range: true, false
// Effect: fewer levels
// Interactions: FibNearAtr
// Fixed or research-tuned: research-tuned (display)
//
// Input: ShowKd09Badge
// Purpose: KD-09 family-count badge (display only)
// Default: false
// Units: bool
// Range: true, false
// Effect: adds the KD09 PASS / DISAGREE? / — badge at the top right
// Interactions: Kd09Reference
// Fixed or research-tuned: research-tuned (display)
//
// Input: Kd09Reference
// Purpose: reference price of the KD-09 badge
// Default: NearestLevel
// Units: enum
// Range: NearestLevel, Close
// Effect: NearestLevel = lattice level nearest the close; Close = the close
// Interactions: ShowKd09Badge
// Fixed or research-tuned: research-tuned (display)
//
// Input: ClusterOpacity
// Purpose: base opacity of cluster and merged-count bands
// Default: 0.15
// Units: fraction (1 = 100%)
// Range: 0-1
// Effect: scaled x 1.0 / 1.5 / 2.0 for score 2 / 3 / 4 or more, capped at 0.60
// Interactions: ShowClusters
// Fixed or research-tuned: research-tuned (display)
//
// Input: DvpLatticeColor
// Purpose: DVP lattice segment colour
// Default: Teal
// Units: colour
// Range: any
// Effect: line colour (range by width: R1 1 px .. R4 2.5 px)
// Interactions: LatticeMode
// Fixed or research-tuned: fixed (display)
//
// Input: Fib15Color
// Purpose: G0-F slot 1 (15m) ray colour
// Default: RoyalBlue
// Units: colour
// Range: any
// Effect: ray colour (Dash)
// Interactions: FibStream1
// Fixed or research-tuned: fixed (display)
//
// Input: Fib30Color
// Purpose: G0-F slot 2 (30m) ray colour
// Default: DarkViolet
// Units: colour
// Range: any
// Effect: ray colour (DashDot)
// Interactions: FibStream2
// Fixed or research-tuned: fixed (display)
//
// Input: FibDailyColor
// Purpose: G0-F slot 3 (Daily) ray colour
// Default: SaddleBrown
// Units: colour
// Range: any
// Effect: ray colour (Dot)
// Interactions: FibStream3
// Fixed or research-tuned: fixed (display)
//
// Input: AnchorColor
// Purpose: anchor markers and connector colour
// Default: Black
// Units: colour
// Range: any
// Effect: marker colour
// Interactions: ShowAnchors
// Fixed or research-tuned: fixed (display)
//
// Input: ClusterMtfColor
// Purpose: Mtf cluster band colour
// Default: SteelBlue
// Units: colour
// Range: any
// Effect: band colour
// Interactions: ShowClusters
// Fixed or research-tuned: fixed (display)
//
// Input: ClusterFibFamColor
// Purpose: FibFam cluster band colour
// Default: Goldenrod
// Units: colour
// Range: any
// Effect: band colour
// Interactions: ShowClusters
// Fixed or research-tuned: fixed (display)
//
// Input: ClusterMtfFamColor
// Purpose: MtfFam cluster band colour
// Default: DarkOrange
// Units: colour
// Range: any
// Effect: band colour
// Interactions: ShowClusters
// Fixed or research-tuned: fixed (display)
//
// Input: CombinedColor
// Purpose: Both-mode combined highlight outline
// Default: Crimson
// Units: colour
// Range: any
// Effect: outline colour
// Interactions: LatticeMode
// Fixed or research-tuned: fixed (display)
//
// Input: RollDetection
// Purpose: roll mode of the indicator host (IND-00 §7.6)
// Default: Auto (Table on futures with roll dates from the profile, Off otherwise)
// Units: enum
// Range: Auto, Off, Series, Table, SeriesOrTable
// Effect: rolls reset the lattice pivot engines and the G0-F core; set to the strategy's mode to compare
// Interactions: DvpDataStream
// Fixed or research-tuned: fixed (host parity)
//
// Input: RightMarginPx
// Purpose: right margin kept for labels
// Default: 140
// Units: px
// Range: 0-600
// Effect: wider margin for long labels
// Interactions: ShowRatioLabels, LabelFontSize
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
// Purpose: status badge (mode, ranges, slots, NO WITNESS)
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
// Purpose: per-bar records and closed cluster spans kept for drawing
// Default: 40000
// Units: records
// Range: 1000-500000
// Effect: older records are dropped (memory cap)
// Interactions: none
// Fixed or research-tuned: research-tuned (display)
//
// ## 19. Validation
// tests/IndicatorDrawTests (FIB-T1 .. FIB-T12 incl. full lifecycle runs on the multi-stream harness), tests/SandboxCompile, tests/RepoLintTests.
// Native: IND-03 §10.2 and IND-00 §10.2 on EttienneMiniPC with 2024 data.
//
// ## 21. Log diagnostics
// First bar: IND-03 START line (mode, host, DVP lattice config, Fib slots, witnesses, non-default inputs) and the INSTR line; a NO WITNESS Warning
// when FibPlusFamily has no computable non-Fib witness (validated as Any). Errors: invalid inputs, DvpConfig / FibConfig problems, missing
// streams, unsupported asset class. Draw faults are queued once per distinct message.
//
// ## 22. Notes
// KD-09 badge is display only (the 0.30-1.0 ATR disagreement band is an open gap in the Keller addendum). DVP lattice anchors are drawn for the
// newest visible record only.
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
	public class _IND_03_FibonacciLattice : IndicatorObject, IChartCustomDrawer
	{
		//types
		public enum EFibLatticeMode { DvpLattice = 0, G0FibMtf = 1, Both = 2 }
		public enum EKd09Reference { NearestLevel = 0, Close = 1 }

		//constants
		internal const int LevelInfo = 0, LevelWarning = 1, LevelError = 2;
		/// <summary>FibHtfFeed maxBack: closed HTF bars behind the newest the indicator reads on one call.</summary>
		internal const int FeedMaxBack = 1;

		//inputs
		[Input] public EFibLatticeMode LatticeMode { get; set; }
		[Input] public int DvpDataStream { get; set; }
		[Input] public int DvpFibRanges { get; set; }
		[Input] public int DvpFibPivot { get; set; }
		[Input] public int DvpFibLookMult { get; set; }
		[Input] public double DvpFibMergeAtr { get; set; }
		[Input] public double DvpFibNearAtr { get; set; }
		[Input] public int FibStream1 { get; set; }
		[Input] public int FibStream2 { get; set; }
		[Input] public int FibStream3 { get; set; }
		[Input] public int FibPivot { get; set; }
		[Input] public int FibRanges { get; set; }
		[Input] public EFibRatioSet FibRatioSet { get; set; }
		[Input] public int FibRatioMask { get; set; }
		[Input] public double FibMinLegAtr { get; set; }
		[Input] public double FibTolAtr { get; set; }
		[Input] public EFibConfMode FibConfMode { get; set; }
		[Input] public int FibMinScore { get; set; }
		[Input] public double FibNearAtr { get; set; }
		[Input] public bool FibWitnessVp { get; set; }
		[Input] public bool FibWitnessVwap { get; set; }
		[Input] public bool FibWitnessPriorDay { get; set; }
		[Input] public bool FibWitnessDvp { get; set; }
		[Input] public bool ShowRatioLabels { get; set; }
		[Input] public bool ShowAnchors { get; set; }
		[Input] public bool ShowClusters { get; set; }
		[Input] public bool ShowHistory { get; set; }
		[Input] public int MaxHistorySets { get; set; }
		[Input] public bool ShowOnlyNear { get; set; }
		[Input] public bool ShowKd09Badge { get; set; }
		[Input] public EKd09Reference Kd09Reference { get; set; }
		[Input] public double ClusterOpacity { get; set; }
		[Input] public Color DvpLatticeColor { get; set; }
		[Input] public Color Fib15Color { get; set; }
		[Input] public Color Fib30Color { get; set; }
		[Input] public Color FibDailyColor { get; set; }
		[Input] public Color AnchorColor { get; set; }
		[Input] public Color ClusterMtfColor { get; set; }
		[Input] public Color ClusterFibFamColor { get; set; }
		[Input] public Color ClusterMtfFamColor { get; set; }
		[Input] public Color CombinedColor { get; set; }
		[Input] public EIndRollDetection RollDetection { get; set; }
		[Input] public int RightMarginPx { get; set; }
		[Input] public int LabelFontSize { get; set; }
		[Input] public bool ShowBadge { get; set; }
		[Input] public string LogFileName { get; set; }
		[Input] public int MaxHistoryRecords { get; set; }

		//fields
		bool m_registered, m_firstBar;
		int m_lastHtf = int.MinValue, m_fibCallBar = -1;
		IndicatorEngineHost m_host;
		IndicatorDvpHost m_dvp;
		readonly IndicatorHtfRoll m_htfRoll = new IndicatorHtfRoll();
		Ind03FibHost m_fib;
		FibAtr5 m_atr5;
		Ind03Witnesses m_wit;
		Ind03Model m_model;
		Ind03Style m_style;
		double[] m_dvpRailPrices = new double[0];
		readonly CustomDrawSnapshotBox<Ind03Snapshot> m_box = new CustomDrawSnapshotBox<Ind03Snapshot>();
		readonly CustomDrawLogQueue m_drawLog = new CustomDrawLogQueue();
		long m_revision;
		string m_logFile = "";

		internal IndicatorDvpHost DvpHost { get { return m_dvp; } }
		internal Ind03FibHost FibHost { get { return m_fib; } }
		internal Ind03Model Model { get { return m_model; } }
		internal Ind03Snapshot Published { get { return m_box.Get(); } }
		bool UsesDvp { get { return LatticeMode != EFibLatticeMode.G0FibMtf || FibWitnessDvp; } }
		bool UsesFib { get { return LatticeMode != EFibLatticeMode.DvpLattice; } }

		//interface methods
		public _IND_03_FibonacciLattice(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			LatticeMode = EFibLatticeMode.DvpLattice;
			DvpDataStream = 1;
			DvpFibRanges = 3;
			DvpFibPivot = 20;
			DvpFibLookMult = 8;
			DvpFibMergeAtr = 0.40;
			DvpFibNearAtr = 14;
			FibStream1 = 2;
			FibStream2 = 3;
			FibStream3 = 4;
			FibPivot = 20;
			FibRanges = 3;
			FibRatioSet = EFibRatioSet.StandardExt;
			FibRatioMask = 0;
			FibMinLegAtr = 1.5;
			FibTolAtr = 0.30;
			FibConfMode = EFibConfMode.Any;
			FibMinScore = 2;
			FibNearAtr = 6.0;
			FibWitnessVp = true;
			FibWitnessVwap = true;
			FibWitnessPriorDay = true;
			FibWitnessDvp = false;
			ShowRatioLabels = true;
			ShowAnchors = true;
			ShowClusters = true;
			ShowHistory = true;
			MaxHistorySets = 20;
			ShowOnlyNear = false;
			ShowKd09Badge = false;
			Kd09Reference = EKd09Reference.NearestLevel;
			ClusterOpacity = 0.15;
			DvpLatticeColor = Color.Teal;
			Fib15Color = Color.RoyalBlue;
			Fib30Color = Color.DarkViolet;
			FibDailyColor = Color.SaddleBrown;
			AnchorColor = Color.Black;
			ClusterMtfColor = Color.SteelBlue;
			ClusterFibFamColor = Color.Goldenrod;
			ClusterMtfFamColor = Color.DarkOrange;
			CombinedColor = Color.Crimson;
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
			m_lastHtf = int.MinValue; m_fibCallBar = -1;
			m_revision = 0;
			m_dvpRailPrices = new double[0];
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

			if (UsesFib)
			{
				string refuse = FibInstrumentRules.RefusalReason(m_host.AssetClass);
				if (refuse != null) { string msg = "IND-03 G0-F: " + refuse + " (class " + m_host.AssetClass.ToString() + ")"; Log(LevelError, msg); throw new ArgumentException(msg); }
				for (int sl = 0; sl < FibConst.StrategySlots; sl++) RequireStream(FibStreamOf(sl), "FibStream" + (sl + 1).ToString(CultureInfo.InvariantCulture));
			}
			m_dvp = null;
			if (UsesDvp)
			{
				RequireStream(DvpDataStream, "DvpDataStream");
				if (DvpDataStream > 1)
				{
					string n1 = info.Name ?? "", nd = BarsOfData(DvpDataStream).Info.Name ?? "";
					string rerr = DvpHtf.RootError(DvpDataStream, n1, _MtfMath.SymbolRoot(n1), nd, _MtfMath.SymbolRoot(nd));
					if (rerr != null) { Log(LevelError, "IND-03 " + rerr); throw new ArgumentException(rerr); }
				}
				DvpConfig cfg = BuildDvpConfig();
				List<string> errs = cfg.Validate();
				if (errs != null && errs.Count > 0)
				{
					foreach (string e in errs) Log(LevelError, "IND-03 DvpConfig: " + e);
					throw new ArgumentException("IND-03 DvpConfig: " + string.Join("; ", errs));
				}
				m_dvp = new IndicatorDvpHost();
				m_dvp.Start(cfg, m_host.AssetClass, _MtfMath.SymbolRoot(info.Name ?? ""), m_host.Tick, m_host.RollMode != EIndRollDetection.Off, m_host.RthKnown, warn);
			}
			m_fib = null;   // built on the first bar (FibHostFacts need the completed profile)
			m_atr5 = new FibAtr5(FibInstrumentRules.RollReset(m_host.AssetClass));
			m_wit = new Ind03Witnesses(m_host.Tick);
			m_style = BuildStyle();
			m_model = new Ind03Model(MaxHistoryRecords, MaxHistorySets);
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
			DateTime t1 = Bars.Time[0];
			HostBar hb = new HostBar
			{
				bar = cur, cb = Bars.CurrentBar, time = t1, o = Bars.Open[0], h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0], v = Bars.Volume[0],
				up = Bars.UpTicks[0], down = Bars.DownTicks[0], prevClose = cur > 1 ? Bars.Close[1] : double.NaN
			};
			HostRoll roll;
			RingBar rb = m_host.Step(hb, out roll);
			m_wit.Bar(rb.tradingDay, rb.rth, t1, hb.o, hb.h, hb.l, hb.c, hb.v);
			if (m_dvp != null) StepDvp(rb, roll, hb);
			if (m_fib != null) StepFib(t1, hb, roll);
			else m_atr5.Bar(m_host.ToEt(t1), hb.o, hb.h, hb.l, hb.c, hb.v, roll.Event);
			m_model.OnData1(t1, hb.c, m_fib != null ? m_fib.Atr5.Value : m_atr5.Value, LatticeMode == EFibLatticeMode.Both, m_fib);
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
			Ind03Snapshot snap = m_box.Get();
			if (snap == null) return;
			Graphics g = context.graphics;
			GraphicsState state = g.Save();
			try
			{
				g.SetClip(view);
				CustomDrawView v = CustomDrawView.From(new Ind03Coords(context.Environment), view);
				if (phase == EDrawPhases.BeforeSeries) Ind03Painter.DrawShapes(g, v, snap);
				else Ind03Painter.DrawLabels(g, v, snap);
			}
			catch (Exception ex)
			{
				m_drawLog.EnqueueOnce(LevelError, "IND-03 draw fault " + ex.GetType().Name + ": " + ex.Message);
			}
			finally
			{
				g.Restore(state);
			}
		}
		// </draw-path>

		//methods
		/// <summary>HtfClosedIndex rule (IND-03 §4): Status Close, or Status None with the HTF bar time at or before the Data1 time.</summary>
		internal static bool HtfClosed(EBarState status, DateTime htfTime, DateTime data1Time)
		{
			return status == EBarState.Close || (status == EBarState.None && htfTime <= data1Time);
		}

		int FibStreamOf(int slot) { return slot == 0 ? FibStream1 : slot == 1 ? FibStream2 : slot == 2 ? FibStream3 : 0; }

		void RequireStream(int ds, string input)
		{
			if (ds <= 1) return;
			if (ds > MaxDataStream)
			{
				string msg = "IND-03 " + input + " = Data" + I(ds) + " is not a data stream of this chart (MaxDataStream " + I(MaxDataStream) + ")";
				Log(LevelError, msg);
				throw new ArgumentException(msg);
			}
		}

		/// <summary>stepDvp for the lattice stream (IND-00 §7.4): Data1 directly, Data n on its closed bars (HtfClosedIndex rule).</summary>
		void StepDvp(RingBar rb, HostRoll roll, HostBar hb)
		{
			if (DvpDataStream == 1)
			{
				if (m_dvp.Step(rb, Bars.CurrentBar, m_host.TodHalfDay(rb.tradingDay))) RecordDvp(m_dvp.EndAgo(true, hb.bar));
				return;
			}
			m_htfRoll.Data1(roll, hb.time);
			IInstrument b = BarsOfData(DvpDataStream);
			bool closed = HtfClosed(b.Status, b.Time[0], hb.time);
			int bcur = b.FullSymbolData.Current;
			if (!DvpHtf.ShouldStep(closed, m_lastHtf, bcur)) return;
			m_lastHtf = bcur;
			DateTime t = b.Time[0];
			bool mixed;
			bool reset = m_htfRoll.Fire(t, out mixed);
			var hh = new HostBar { bar = bcur, cb = b.CurrentBar, time = t, o = b.Open[0], h = b.High[0], l = b.Low[0], c = b.Close[0], v = b.Volume[0], up = b.UpTicks[0], down = b.DownTicks[0] };
			RingBar hr = _IndicatorHostHelper.RingBarOf(hh, m_host.TradingDayKey(t), m_host.IsRthBar(t), reset, mixed);
			if (m_dvp.Step(hr, b.CurrentBar, m_host.TodHalfDay(hr.tradingDay))) RecordDvp(m_dvp.EndAgo(b.Status == EBarState.Close, bcur));
		}

		/// <summary>SegmentPerBar membership of one closed DVP-stream bar: SnapshotRaw, RailsFor of the same slot (KD-09 / Dvp witness), the
		/// lattice (pivots filled at query time), then the KD-09 point query on the loaded confluence.</summary>
		void RecordDvp(int endAgo)
		{
			DvpSnapshot raw = m_dvp.SnapshotRaw(endAgo);
			bool valid = raw != null && raw.valid;
			DvpRails rails = valid && (ShowKd09Badge || FibWitnessDvp) ? m_dvp.RailsFor(raw) : null;
			if (FibWitnessDvp)
			{
				var rp = new double[rails != null ? rails.Count : 0];
				for (int i = 0; i < rp.Length; i++) rp[i] = rails.Price(rails.Items[i].z);
				m_dvpRailPrices = rp;
			}
			DvpLattice lat = valid && LatticeMode != EFibLatticeMode.G0FibMtf ? m_dvp.Lattice(raw, endAgo) : null;
			DvpConfluence cf = ShowKd09Badge && rails != null && lat != null ? m_dvp.Confluence(raw, rails, lat, endAgo) : null;
			RingBar r0 = m_dvp.Ring[0];
			m_model.AddDvp(Ind03Model.MakeDvp(r0.bar, r0.time, r0.c, valid ? raw.atr : double.NaN, lat, m_dvp.Ring, DvpFibMergeAtr, cf, Kd09Reference, m_model.LastDvp));
		}

		/// <summary>_CustomSignal.stepFib order: BeginCall (publish the held revision), tolerance from ATR5, roll (futures) -> core.OnRoll,
		/// ATR5 bar (ET), confluence on the published set, feed every slot's closed / released bars, Hold(revision).</summary>
		void StepFib(DateTime t1, HostBar hb, HostRoll roll)
		{
			if (Bars.CurrentBar == m_fibCallBar) return;
			m_fibCallBar = Bars.CurrentBar;
			bool published = m_fib.BeginCall();
			double atr5 = m_fib.Atr5.Value;
			EFibConfSkip skip;
			double tol = FibConfluence.Tolerance(m_fib.Config.tolAtr, atr5, out skip);
			bool rollNow = m_fib.RollReset && roll.Event;
			if (rollNow) m_fib.Core.OnRoll(t1);
			m_fib.Atr5.Bar(m_host.ToEt(t1), hb.o, hb.h, hb.l, hb.c, hb.v, rollNow);
			m_fib.Wit.Clear();
			if (m_fib.Config.mode != EFibConfMode.MtfOnly) m_wit.Fill(m_fib.Wit, FibWitnessVp, FibWitnessVwap, FibWitnessPriorDay, FibWitnessDvp ? m_dvpRailPrices : null);
			List<FibCluster> q = m_fib.Confluence(tol, atr5, hb.c);
			if (published) m_model.OnPublish(t1, m_fib);
			m_model.OnClusters(t1, q);
			for (int sl = 0; sl < m_fib.Ds.Length; sl++) if (m_fib.Ds[sl] != 0) FeedSlot(sl, t1);
			m_fib.Feed.Hold(m_fib.Core.Revision);
		}

		/// <summary>fibFeedSlot: intraday n = FibHtfFeed.ClosedBarNumber (closed-bar rule), daily n = FibHtfFeed.DailyReleased; missed bars replayed
		/// oldest first within FeedMaxBack.</summary>
		void FeedSlot(int sl, DateTime t1)
		{
			IInstrument b = BarsOfData(m_fib.Ds[sl]);
			int cur = b.CurrentBar, n;
			if (m_fib.Daily[sl]) n = FibHtfFeed.DailyReleased(cur, m_host.IsFuture, m_host.TradingDayKey(t1), m_host.TradingDayKey(b.Time[0]));
			else { EBarState st = b.Status; n = FibHtfFeed.ClosedBarNumber(cur, st == EBarState.Close, st == EBarState.None, b.Time[0], t1); }
			int maxBack = Math.Max(0, FeedMaxBack - (cur - n));
			FibFeedPlan plan = m_fib.Feed.Plan(sl, n, maxBack);
			if (plan.action == EFibFeedAction.Skip) return;
			for (int k = plan.first; k <= plan.last; k++)
			{
				int ago = cur - k;
				DateTime t = m_fib.Daily[sl] ? t1 : b.Time[ago];
				m_fib.Core.Add(sl, k, t, b.Open[ago], b.High[ago], b.Low[ago], b.Close[ago], b.Volume[ago]);
				m_fib.Feed.Fed(sl, k);
			}
		}

		internal DvpConfig BuildDvpConfig()
		{
			return new DvpConfig
			{
				enabled = true, streams = new[] { DvpDataStream }, useFib = LatticeMode != EFibLatticeMode.G0FibMtf, fibRanges = DvpFibRanges, fibPivot = DvpFibPivot,
				fibLookMult = DvpFibLookMult, fibMerge = DvpFibMergeAtr, fibNear = DvpFibNearAtr, journalFits = false, journalRails = false
			};
		}

		internal FibConfig BuildFibConfig()
		{
			return new FibConfig
			{
				enabled = true, stream1 = FibStream1, stream2 = FibStream2, stream3 = FibStream3, pivot = FibPivot, ranges = FibRanges, ratioSet = FibRatioSet,
				ratioMask = FibRatioMask, minLegAtr = FibMinLegAtr, tolAtr = FibTolAtr, mode = FibConfMode, minScore = FibMinScore, nearAtr = FibNearAtr,
				witnessVp = FibWitnessVp, witnessVwap = FibWitnessVwap, witnessPriorDay = FibWitnessPriorDay, witnessDvp = FibWitnessDvp
			};
		}

		/// <summary>Bits over EFibWitness of the non-Fib groups this indicator computes AND whose FibWitness* input is on (IND-03 §4).</summary>
		internal int WitnessGroups()
		{
			int g = 0;
			if (FibWitnessVp) g |= 1 << (int)EFibWitness.VolumeProfile;
			if (FibWitnessVwap) g |= 1 << (int)EFibWitness.Vwap;
			if (FibWitnessPriorDay) g |= 1 << (int)EFibWitness.PriorDay;
			if (FibWitnessDvp && m_dvp != null) g |= 1 << (int)EFibWitness.Dvp;
			return g;
		}

		/// <summary>IND-03 §4: FibHostFacts from the chart (Data1 resolution, Data2..MaxDataStream facts, enabled Fib streams, witness groups).</summary>
		internal FibHostFacts BuildFacts()
		{
			var r1 = Bars.Info.Resolution;
			var facts = new List<FibStreamFacts>();
			for (int ds = 2; ds <= MaxDataStream; ds++)
			{
				var r = BarsOfData(ds).Info.Resolution;
				facts.Add(new FibStreamFacts(ds, r.ChartType == ChartType.Regular, Ind03FibHost.TfUnit(r.Type), (long)r.Size));
			}
			var enabled = new List<int>();
			for (int sl = 0; sl < FibConst.StrategySlots; sl++) { int ds = FibStreamOf(sl); if (ds >= 2 && ds <= MaxDataStream) enabled.Add(ds); }
			return Ind03FibHost.Facts(r1.ChartType == ChartType.Regular, Ind03FibHost.Data1Unit(r1.Type), (long)r1.Size, facts, enabled.ToArray(), WitnessGroups());
		}

		Ind03Style BuildStyle()
		{
			return new Ind03Style
			{
				Mode = LatticeMode, ShowRatioLabels = ShowRatioLabels, ShowAnchors = ShowAnchors, ShowClusters = ShowClusters, ShowHistory = ShowHistory,
				ShowOnlyNear = ShowOnlyNear, ShowKd09Badge = ShowKd09Badge, Kd09Reference = Kd09Reference, ClusterOpacity = ClusterOpacity, NearAtr = FibNearAtr,
				DvpLatticeColor = DvpLatticeColor, Fib15Color = Fib15Color, Fib30Color = Fib30Color, FibDailyColor = FibDailyColor, AnchorColor = AnchorColor,
				ClusterMtfColor = ClusterMtfColor, ClusterFibFamColor = ClusterFibFamColor, ClusterMtfFamColor = ClusterMtfFamColor, CombinedColor = CombinedColor,
				RightMarginPx = RightMarginPx, LabelFontSize = LabelFontSize, ShowBadge = ShowBadge, DvpDs = DvpDataStream, DvpRanges = DvpFibRanges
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
			string fibLine = "off";
			if (UsesFib)
			{
				FibHostFacts f = BuildFacts();
				m_fib = new Ind03FibHost();
				try { m_fib.Start(BuildFibConfig(), f, m_host.AssetClass, m_host.Tick, m => Log(LevelError, m), m => Log(LevelWarning, m)); }
				catch (Exception) { m_fib = null; throw; }
				m_style.NoWitness = m_fib.NoWitness;
				m_style.FibLabels = m_fib.Labels;
				m_style.FibDaily = m_fib.Daily;
				m_style.MissingWitnesses = MissingWitnesses();
				fibLine = m_fib.Describe();
			}
			Log(LevelInfo, "IND-03 START symbol(" + (si.Name ?? "") + ") mode(" + LatticeMode.ToString() + ") " + m_host.Describe()
				+ (m_dvp != null ? " dvp(Data" + I(DvpDataStream) + " ranges " + I(DvpFibRanges) + " pivot " + I(DvpFibPivot) + " pa " + (m_dvp.PaLabels ?? "none") + ")" : " dvp(off)")
				+ " fib(" + fibLine + ") nonDefault(" + NonDefaultInputs() + ")" + (instr == null ? "" : " | " + instr));
		}

		string MissingWitnesses()
		{
			var miss = new List<string>();
			if (!FibWitnessVp) miss.Add("VP");
			if (!FibWitnessVwap) miss.Add("VWAP");
			if (!FibWitnessPriorDay) miss.Add("PriorDay");
			if (!FibWitnessDvp || m_dvp == null) miss.Add("DVP");
			return string.Join(",", miss);
		}

		void Publish()
		{
			m_revision++;
			m_box.Publish(m_model.Snapshot(m_revision, m_style));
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
			try { File.AppendAllText(m_logFile, DateTime.Now.ToString(@"yyyy-MM-dd HH\:mm\:ss", CultureInfo.InvariantCulture) + " " + line + System.Environment.NewLine); }
			catch (Exception) { }
		}

		void Bad(string input, string value, string range)
		{
			string msg = "IND-03 input " + input + " = " + value + " is out of range (" + range + ")";
			Log(LevelError, msg);
			throw new ArgumentException(msg);
		}

		static string D(double x) { return x.ToString("R", CultureInfo.InvariantCulture); }
		static string I(int x) { return x.ToString(CultureInfo.InvariantCulture); }

		void ValidateInputs()
		{
			if (DvpDataStream < 1) Bad("DvpDataStream", I(DvpDataStream), ">= 1");
			if (DvpFibRanges < 1 || DvpFibRanges > 4) Bad("DvpFibRanges", I(DvpFibRanges), "1-4");
			if (DvpFibPivot < 2) Bad("DvpFibPivot", I(DvpFibPivot), ">= 2");
			if (DvpFibLookMult < 1) Bad("DvpFibLookMult", I(DvpFibLookMult), ">= 1");
			if (!(DvpFibMergeAtr >= 0) || double.IsInfinity(DvpFibMergeAtr)) Bad("DvpFibMergeAtr", D(DvpFibMergeAtr), ">= 0 ATR");
			if (!(DvpFibNearAtr > 0) || double.IsInfinity(DvpFibNearAtr)) Bad("DvpFibNearAtr", D(DvpFibNearAtr), "> 0 ATR");
			if (FibStream1 < 2) Bad("FibStream1", I(FibStream1), ">= 2");
			if (FibStream2 != 0 && FibStream2 < 2) Bad("FibStream2", I(FibStream2), "0 or >= 2");
			if (FibStream3 != 0 && FibStream3 < 2) Bad("FibStream3", I(FibStream3), "0 or >= 2");
			if (MaxHistorySets < 0 || MaxHistorySets > 500) Bad("MaxHistorySets", I(MaxHistorySets), "0-500");
			if (!CustomDrawPixels.IsFraction(ClusterOpacity)) Bad("ClusterOpacity", D(ClusterOpacity), "0-1 (fraction)");
			if (RightMarginPx < 0 || RightMarginPx > 600) Bad("RightMarginPx", I(RightMarginPx), "0-600");
			if (LabelFontSize < 6 || LabelFontSize > 24) Bad("LabelFontSize", I(LabelFontSize), "6-24");
			if (MaxHistoryRecords < 1000 || MaxHistoryRecords > 500000) Bad("MaxHistoryRecords", I(MaxHistoryRecords), "1000-500000");
		}

		string NonDefaultInputs()
		{
			var sb = new StringBuilder();
			Action<string, bool, string> add = (n, on, v) => { if (!on) return; if (sb.Length > 0) sb.Append(' '); sb.Append(n).Append('=').Append(v); };
			add("LatticeMode", LatticeMode != EFibLatticeMode.DvpLattice, LatticeMode.ToString());
			add("DvpDataStream", DvpDataStream != 1, I(DvpDataStream));
			add("DvpFibRanges", DvpFibRanges != 3, I(DvpFibRanges));
			add("DvpFibPivot", DvpFibPivot != 20, I(DvpFibPivot));
			add("DvpFibLookMult", DvpFibLookMult != 8, I(DvpFibLookMult));
			add("DvpFibMergeAtr", DvpFibMergeAtr != 0.40, D(DvpFibMergeAtr));
			add("DvpFibNearAtr", DvpFibNearAtr != 14, D(DvpFibNearAtr));
			add("FibStream1", FibStream1 != 2, I(FibStream1));
			add("FibStream2", FibStream2 != 3, I(FibStream2));
			add("FibStream3", FibStream3 != 4, I(FibStream3));
			add("FibPivot", FibPivot != 20, I(FibPivot));
			add("FibRanges", FibRanges != 3, I(FibRanges));
			add("FibRatioSet", FibRatioSet != EFibRatioSet.StandardExt, FibRatioSet.ToString());
			add("FibRatioMask", FibRatioMask != 0, I(FibRatioMask));
			add("FibMinLegAtr", FibMinLegAtr != 1.5, D(FibMinLegAtr));
			add("FibTolAtr", FibTolAtr != 0.30, D(FibTolAtr));
			add("FibConfMode", FibConfMode != EFibConfMode.Any, FibConfMode.ToString());
			add("FibMinScore", FibMinScore != 2, I(FibMinScore));
			add("FibNearAtr", FibNearAtr != 6.0, D(FibNearAtr));
			add("FibWitnessVp", !FibWitnessVp, "false");
			add("FibWitnessVwap", !FibWitnessVwap, "false");
			add("FibWitnessPriorDay", !FibWitnessPriorDay, "false");
			add("FibWitnessDvp", FibWitnessDvp, "true");
			add("ShowRatioLabels", !ShowRatioLabels, "false");
			add("ShowAnchors", !ShowAnchors, "false");
			add("ShowClusters", !ShowClusters, "false");
			add("ShowHistory", !ShowHistory, "false");
			add("MaxHistorySets", MaxHistorySets != 20, I(MaxHistorySets));
			add("ShowOnlyNear", ShowOnlyNear, "true");
			add("ShowKd09Badge", ShowKd09Badge, "true");
			add("Kd09Reference", Kd09Reference != EKd09Reference.NearestLevel, Kd09Reference.ToString());
			add("ClusterOpacity", ClusterOpacity != 0.15, D(ClusterOpacity));
			add("RollDetection", RollDetection != EIndRollDetection.Auto, RollDetection.ToString());
			add("RightMarginPx", RightMarginPx != 140, I(RightMarginPx));
			add("LabelFontSize", LabelFontSize != 8, I(LabelFontSize));
			add("ShowBadge", !ShowBadge, "false");
			add("LogFileName", !string.IsNullOrEmpty(LogFileName), "'" + LogFileName + "'");
			add("MaxHistoryRecords", MaxHistoryRecords != 40000, I(MaxHistoryRecords));
			return sb.Length == 0 ? "none" : sb.ToString();
		}

		/// <summary>IND-00 §10.1 IChartCoords over IDrawDataEnviroment.</summary>
		sealed class Ind03Coords : IChartCoords
		{
			readonly IDrawDataEnviroment m_env;
			public Ind03Coords(IDrawDataEnviroment env) { m_env = env; }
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

	/// <summary>G0-F host state of the indicator (MC-free): FibHostFacts, FibConfig.Check with the NO WITNESS fallback, FibCore, FibHtfFeed,
	/// FibAtr5, FibClusterer and the deferred-publish copy of the level sets (T-F22), as _CustomSignal.startFib / fibPublish /
	/// fibConfluenceStep. The per-slot feed loop lives in the indicator (it reads MC bars).</summary>
	internal sealed class Ind03FibHost
	{
		public FibConfig Config;
		public FibCore Core;
		public FibHtfFeed Feed;
		public FibAtr5 Atr5;
		public FibClusterer Clu;
		public FibWitnessList Wit;
		public int[] Ds;
		public bool[] Daily;
		public string[] Labels;
		public bool RollReset;
		public bool NoWitness;
		public List<FibLevel>[] Pub;
		public FibSwingInfo[][] PubRange;
		public long PubCount;

		public static EGate0BarUnit Data1Unit(EResolution t)
		{
			switch (t)
			{
				case EResolution.Tick: return EGate0BarUnit.Tick;
				case EResolution.Second: return EGate0BarUnit.Second;
				case EResolution.Minute: return EGate0BarUnit.Minute;
				default: return EGate0BarUnit.Other;
			}
		}

		public static EFibTfUnit TfUnit(EResolution t)
		{
			switch (t)
			{
				case EResolution.Minute: return EFibTfUnit.Minute;
				case EResolution.Hour: return EFibTfUnit.Hour;
				case EResolution.Day: return EFibTfUnit.Day;
				default: return EFibTfUnit.Other;
			}
		}

		public static string TfLabel(EFibTfUnit unit, long size)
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

		/// <summary>IND-03 §4 FibHostFacts: Data1 resolution, the chart's Data2..N facts, htfStreams = the enabled Fib streams on the chart,
		/// nonFibGroups = the computable witness groups that are on.</summary>
		public static FibHostFacts Facts(bool data1Regular, EGate0BarUnit unit, long size, IList<FibStreamFacts> streams, int[] enabledFibStreams, int nonFibGroups)
		{
			var f = new FibHostFacts();
			f.data1Regular = data1Regular; f.data1Unit = unit; f.data1Size = size;
			f.data1Label = (data1Regular ? "Regular " : "non-Regular ") + unit.ToString() + " " + size.ToString(CultureInfo.InvariantCulture);
			f.htfStreams = enabledFibStreams ?? new int[0];
			var s = new FibStreamFacts[streams == null ? 0 : streams.Count];
			for (int i = 0; i < s.Length; i++) s[i] = streams[i];
			f.streams = s;
			f.nonFibGroups = nonFibGroups;
			return f;
		}

		/// <summary>startFib: refusal of unsupported classes, the NO WITNESS fallback (FibPlusFamily without a non-Fib group: one Warning, then
		/// validate as Any), FibConfig.Check (Error + FibConfigException), then the engines. cfg is changed in place by the fallback.</summary>
		public void Start(FibConfig cfg, FibHostFacts f, EAssetClass cls, double tick, Action<string> err, Action<string> warn)
		{
			string refuse = FibInstrumentRules.RefusalReason(cls);
			if (refuse != null) { err("IND-03 G0-F: " + refuse); throw new ArgumentException(refuse); }
			cfg.enabled = true;
			NoWitness = false;
			if (cfg.mode == EFibConfMode.FibPlusFamily && (f.nonFibGroups & ~FibConst.FibGroupMask) == 0)
			{
				NoWitness = true;
				warn("IND-03 NO WITNESS: FibConfMode FibPlusFamily has no computable non-Fib witness (" + FibConfig.NoNonFibGroup + "); validated as Any");
				cfg.mode = EFibConfMode.Any;
			}
			cfg.Check(f, err, warn);
			Config = cfg;
			int slots = FibConst.StrategySlots;
			Ds = new int[slots]; Daily = new bool[slots]; Labels = new string[slots];
			for (int sl = 0; sl < slots; sl++)
			{
				int ds = cfg.Stream(sl);
				Ds[sl] = ds;
				if (ds == 0) { Labels[sl] = "off"; continue; }
				FibStreamFacts sf = default(FibStreamFacts);
				foreach (FibStreamFacts q in f.streams) if (q.ds == ds) sf = q;
				Labels[sl] = TfLabel(sf.unit, sf.size);
				Daily[sl] = sf.unit == EFibTfUnit.Day;
			}
			RollReset = FibInstrumentRules.RollReset(cls);
			Core = new FibCore(cfg.CoreSettings(tick, FibInstrumentRules.TieRule(cls), Labels));
			Feed = new FibHtfFeed(slots);
			Atr5 = new FibAtr5(RollReset);
			Clu = new FibClusterer();
			Wit = new FibWitnessList { tick = tick };
			Pub = new List<FibLevel>[slots]; PubRange = new FibSwingInfo[slots][];
			for (int sl = 0; sl < slots; sl++) { Pub[sl] = new List<FibLevel>(); PubRange[sl] = new FibSwingInfo[cfg.ranges]; }
			PubCount = 0;
		}

		public string Describe()
		{
			return "slots " + string.Join("|", Labels) + " pivot " + Config.pivot.ToString(CultureInfo.InvariantCulture) + " ranges " + Config.ranges.ToString(CultureInfo.InvariantCulture)
				+ " ratios " + FibRatios.MaskText(Config.EffectiveRatioMask) + " mode " + Config.mode.ToString() + (NoWitness ? " NO WITNESS" : "");
		}

		/// <summary>BeginCall: publishes the revision held from the previous call (copies the core's sets, fibPublish). True when it did.</summary>
		public bool BeginCall()
		{
			if (!Feed.BeginCall()) return false;
			for (int sl = 0; sl < Pub.Length; sl++)
			{
				Pub[sl].Clear();
				Core.CollectLevels(sl, Pub[sl]);
				for (int j = 1; j <= Core.Ranges; j++) { FibSwingInfo s; Core.Range(sl, j, out s); PubRange[sl][j - 1] = s == null ? null : s.Copy(); }
			}
			PubCount++;
			return true;
		}

		/// <summary>fibConfluenceStep on the published set: near levels and (not MtfOnly) the witnesses in Wit, clustered at tol around the last
		/// close; returns copies of the qualifying clusters (empty while tol is not usable).</summary>
		public List<FibCluster> Confluence(double tol, double atr5, double close)
		{
			var outp = new List<FibCluster>();
			Clu.Clear();
			if (!(tol > 0)) return outp;
			for (int sl = 0; sl < Pub.Length; sl++)
				foreach (FibLevel lv in Pub[sl])
					if (FibConfluence.Near(lv.price, close, Config.nearAtr, atr5)) Clu.Add(lv.price, (EFibWitness)sl, lv.rangeId);
			if (Config.mode != EFibConfMode.MtfOnly)
				for (int i = 0; i < Wit.Count; i++) Clu.Add(Wit.Price(i), Wit.Group(i), -1);
			int n = Clu.Cluster(tol, close);
			for (int c = 0; c < n; c++)
			{
				FibCluster cl = Clu.At(c);
				if (!FibConfluence.Qualifies(cl, Config.mode, Config.minScore)) continue;
				outp.Add(new FibCluster { price = cl.price, lo = cl.lo, hi = cl.hi, tfMask = cl.tfMask, famMask = cl.famMask, tfCount = cl.tfCount, famCount = cl.famCount,
					score = cl.score, nRanges = cl.nRanges, size = cl.size, hasFib = cl.hasFib });
			}
			return outp;
		}
	}

	/// <summary>Non-Fib witnesses the indicator computes itself (IND-03 §4): prior completed RTH volume profile POC / VAH / VAL (70% value
	/// area, volume spread over each bar's range at tick rows), session VWAP (typical price) and prior-day high / low / close. Keyed by the
	/// host trading day. MC-free.</summary>
	internal sealed class Ind03Witnesses
	{
		readonly _ProfileMath.Accumulator m_rth;
		DateTime m_day = DateTime.MinValue;
		double m_h = double.NaN, m_l = double.NaN, m_c = double.NaN, m_pv, m_v;
		int m_bar;
		public double Poc = double.NaN, Vah = double.NaN, Val = double.NaN, PrevHigh = double.NaN, PrevLow = double.NaN, PrevClose = double.NaN, Vwap = double.NaN;
		public const double VaFraction = 0.70;

		public Ind03Witnesses(double tick) { m_rth = new _ProfileMath.Accumulator(tick); }

		public void Bar(DateTime tradingDay, bool rth, DateTime time, double o, double h, double l, double c, double v)
		{
			if (tradingDay != m_day)
			{
				if (m_day != DateTime.MinValue) finish();
				m_day = tradingDay; m_h = h; m_l = l; m_pv = 0; m_v = 0; m_rth.Reset();
			}
			if (h > m_h || double.IsNaN(m_h)) m_h = h;
			if (l < m_l || double.IsNaN(m_l)) m_l = l;
			m_c = c;
			if (v > 0) { m_pv += (h + l + c) / 3.0 * v; m_v += v; }
			Vwap = m_v > 0 ? m_pv / m_v : double.NaN;
			if (rth) m_rth.Add(++m_bar, time, o, h, l, c, v, 2);
		}

		void finish()
		{
			PrevHigh = m_h; PrevLow = m_l; PrevClose = m_c;
			double[] p, vol;
			m_rth.Dense(out p, out vol);
			int lo, hi, poc;
			if (p.Length > 0 && _ProfileMath.ValueAreaExpansion(vol, VaFraction, out lo, out hi, out poc)) { Poc = p[poc]; Val = p[lo]; Vah = p[hi]; }
		}

		/// <summary>Adds the on-groups (fibWitnesses): NaN / not-yet-seen values are skipped by the list.</summary>
		public void Fill(FibWitnessList w, bool vp, bool vwap, bool priorDay, double[] dvpRails)
		{
			if (vp) { w.Add(EFibWitness.VolumeProfile, Poc); w.Add(EFibWitness.VolumeProfile, Vah); w.Add(EFibWitness.VolumeProfile, Val); }
			if (vwap) w.Add(EFibWitness.Vwap, Vwap);
			if (priorDay) { w.Add(EFibWitness.PriorDay, PrevHigh); w.Add(EFibWitness.PriorDay, PrevLow); w.Add(EFibWitness.PriorDay, PrevClose); }
			if (dvpRails != null) foreach (double p in dvpRails) w.Add(EFibWitness.Dvp, p);
		}
	}

	/// <summary>One DVP lattice level of one bar (range 1-based, ratio f, price).</summary>
	internal struct Ind03Level
	{
		public int Range; public double F, Price;
	}

	/// <summary>KD-09 badge state (display only).</summary>
	internal enum EKd09State { None = 0, Pass = 1, Disagree = 2 }

	/// <summary>SegmentPerBar membership of one closed DVP-stream bar (IND-03 §5). Levels is null when LatticeFor returned nothing
	/// (warm-up, crossesRoll skip); an unchanged level array is shared with the previous record.</summary>
	internal struct Ind03DvpRec
	{
		public int Bar; public DateTime Time; public double Close, Atr;
		public Ind03Level[] Levels;
		public double[] MergeLo, MergeHi; public int[] MergeCount;
		public double[] AnchorA, AnchorB; public DateTime[] AnchorATime, AnchorBTime;
		public EKd09State Kd09; public double Kd09Ref;
		public bool Valid { get { return Levels != null; } }
	}

	/// <summary>One G0-F level set (slot, rangeId): rays from Created (FibLevel.createdTime) to End (the replacement / retirement bar; MaxValue
	/// while current). Immutable once built; closing makes a new object.</summary>
	internal sealed class Ind03Set
	{
		public int Slot, Range; public long RangeId; public string Label;
		public DateTime Created, End = DateTime.MaxValue;
		public bool Up;
		public double APrice, BPrice; public DateTime ATime, BTime;
		public double[] Ratios = new double[0], Prices = new double[0];
		public bool Current { get { return End == DateTime.MaxValue; } }
		public Ind03Set ClosedAt(DateTime t)
		{
			var s = (Ind03Set)MemberwiseClone();
			s.End = t;
			return s;
		}
	}

	/// <summary>Kind of a shaded span.</summary>
	internal enum EInd03Span { Mtf = 1, FibFam = 2, MtfFam = 3, Combined = 4 }

	/// <summary>One shaded span over consecutive Data1 bars (cluster lifetime or combined highlight): per-bar lo / hi. Immutable once published.</summary>
	internal sealed class Ind03Span
	{
		public EInd03Span Kind; public int Score;
		public DateTime[] Times = new DateTime[0];
		public double[] Lo = new double[0], Hi = new double[0];
		public DateTime Start { get { return Times.Length > 0 ? Times[0] : DateTime.MinValue; } }
		public DateTime End { get { return Times.Length > 0 ? Times[Times.Length - 1] : DateTime.MinValue; } }
	}

	/// <summary>Chunk-store entry of a closed span, keyed by its end time (appended in end order).</summary>
	internal struct Ind03SpanRef
	{
		public DateTime End; public Ind03Span Span;
	}

	/// <summary>Builder of the open spans of one kind family: a band that overlaps an open span of the same kind on the previous bar extends it,
	/// otherwise a new span starts; open spans not extended on a bar close.</summary>
	internal sealed class Ind03SpanTracker
	{
		sealed class Open { public EInd03Span Kind; public int Score; public readonly List<DateTime> T = new List<DateTime>(); public readonly List<double> Lo = new List<double>(), Hi = new List<double>(); }
		readonly List<Open> m_open = new List<Open>();

		public struct Band { public EInd03Span Kind; public int Score; public double Lo, Hi; }

		/// <summary>One bar's bands; closed spans are appended to closed.</summary>
		public void Step(DateTime t, IList<Band> bands, List<Ind03Span> closed)
		{
			var used = new bool[m_open.Count];
			var next = new List<Open>();
			foreach (Band b in bands)
			{
				int hit = -1;
				for (int i = 0; i < m_open.Count; i++)
				{
					if (used[i] || m_open[i].Kind != b.Kind) continue;
					Open o = m_open[i];
					if (b.Lo <= o.Hi[o.Hi.Count - 1] && b.Hi >= o.Lo[o.Lo.Count - 1]) { hit = i; break; }
				}
				Open x;
				if (hit >= 0) { used[hit] = true; x = m_open[hit]; }
				else x = new Open { Kind = b.Kind };
				x.T.Add(t); x.Lo.Add(b.Lo); x.Hi.Add(b.Hi);
				if (b.Score > x.Score) x.Score = b.Score;
				next.Add(x);
			}
			for (int i = 0; i < m_open.Count; i++) if (!used[i]) closed.Add(Freeze(m_open[i]));
			m_open.Clear();
			m_open.AddRange(next);
		}

		static Ind03Span Freeze(Open o) { return new Ind03Span { Kind = o.Kind, Score = o.Score, Times = o.T.ToArray(), Lo = o.Lo.ToArray(), Hi = o.Hi.ToArray() }; }

		/// <summary>Immutable copies of the open spans (for a publish).</summary>
		public Ind03Span[] OpenCopies()
		{
			var a = new Ind03Span[m_open.Count];
			for (int i = 0; i < a.Length; i++) a[i] = Freeze(m_open[i]);
			return a;
		}
	}

	/// <summary>Immutable style copy.</summary>
	internal sealed class Ind03Style
	{
		public _IND_03_FibonacciLattice.EFibLatticeMode Mode;
		public bool ShowRatioLabels = true, ShowAnchors = true, ShowClusters = true, ShowHistory = true, ShowOnlyNear, ShowKd09Badge, ShowBadge = true, NoWitness;
		public _IND_03_FibonacciLattice.EKd09Reference Kd09Reference;
		public double ClusterOpacity = 0.15, NearAtr = 6.0;
		public Color DvpLatticeColor = Color.Teal, Fib15Color = Color.RoyalBlue, Fib30Color = Color.DarkViolet, FibDailyColor = Color.SaddleBrown, AnchorColor = Color.Black,
			ClusterMtfColor = Color.SteelBlue, ClusterFibFamColor = Color.Goldenrod, ClusterMtfFamColor = Color.DarkOrange, CombinedColor = Color.Crimson;
		public int RightMarginPx = 140, LabelFontSize = 8, DvpDs = 1, DvpRanges = 3;
		public string[] FibLabels = new string[0];
		public bool[] FibDaily = new bool[0];
		public string MissingWitnesses = "";
		public bool ShowDvp { get { return Mode != _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; } }
		public bool ShowFib { get { return Mode != _IND_03_FibonacciLattice.EFibLatticeMode.DvpLattice; } }
	}

	/// <summary>Published view.</summary>
	internal sealed class Ind03Snapshot
	{
		public CustomDrawChunkStore<Ind03DvpRec>.View Dvp;
		public CustomDrawChunkStore<Ind03SpanRef>.View ClosedSpans;
		public Ind03Span[] OpenSpans = new Ind03Span[0];
		public Ind03Set[] Sets = new Ind03Set[0];
		public Ind03Style Style;
		public double LastClose = double.NaN, LastAtr5 = double.NaN;
		public DateTime LastTime;
		public long Revision;
	}

	/// <summary>Calculation-thread model of IND-03: DVP membership records, G0-F level sets (current and replaced), cluster and combined spans.</summary>
	internal sealed class Ind03Model
	{
		readonly CustomDrawChunkStore<Ind03DvpRec> m_dvp = new CustomDrawChunkStore<Ind03DvpRec>();
		readonly CustomDrawChunkStore<Ind03SpanRef> m_spans = new CustomDrawChunkStore<Ind03SpanRef>();
		readonly Ind03SpanTracker m_clu = new Ind03SpanTracker(), m_comb = new Ind03SpanTracker();
		readonly List<Ind03Set> m_current = new List<Ind03Set>(), m_history = new List<Ind03Set>();
		readonly List<Ind03Span> m_closedScratch = new List<Ind03Span>();
		readonly int m_max, m_maxSets;
		double m_lastClose = double.NaN, m_lastAtr5 = double.NaN;
		DateTime m_lastTime;
		public const double CombinedTolAtr = 0.30;

		public Ind03Model(int maxRecords, int maxSets) { m_max = Math.Max(1, maxRecords); m_maxSets = Math.Max(0, maxSets); }

		public int DvpCount { get { return m_dvp.Count; } }
		public Ind03DvpRec LastDvp { get { return m_dvp.Count > 0 ? m_dvp.Last : default(Ind03DvpRec); } }
		public IList<Ind03Set> CurrentSets { get { return m_current; } }
		public IList<Ind03Set> HistorySets { get { return m_history; } }
		public int ClosedSpanCount { get { return m_spans.Count; } }
		public CustomDrawChunkStore<Ind03DvpRec>.View DvpView() { m_dvp.Publish(); return m_dvp.Snapshot(); }

		public void AddDvp(Ind03DvpRec r)
		{
			m_dvp.Append(r);
			if (m_dvp.Count > m_max) m_dvp.DropFront(m_dvp.Count - m_max);
		}

		/// <summary>KD-09 state from the point query: PASS at nRanges &gt;= 2; DISAGREE? when the nearest disagreeing lattice level is 0.30-1.0
		/// ATR away (open gap, display only); otherwise None.</summary>
		public static EKd09State Kd09State(int nRanges, double nearestDisagreeAtr)
		{
			if (nRanges >= 2) return EKd09State.Pass;
			if (nearestDisagreeAtr >= 0.30 && nearestDisagreeAtr <= 1.0) return EKd09State.Disagree;
			return EKd09State.None;
		}

		/// <summary>DVP merged-count bands (IND-03 §6): price-sorted levels chained while each is within mergeAtr x ATR of the previous; a chain
		/// holding levels of 2 or more ranges is one band (lo, hi, distinct ranges).</summary>
		public static void MergeBands(Ind03Level[] lv, double atr, double mergeAtr, out double[] lo, out double[] hi, out int[] count)
		{
			var l = new List<double>(); var h = new List<double>(); var c = new List<int>();
			double tol = mergeAtr * atr;
			if (lv != null && lv.Length > 1 && tol > 0)
			{
				var s = (Ind03Level[])lv.Clone();
				Array.Sort(s, (a, b) => a.Price.CompareTo(b.Price));
				int start = 0;
				for (int i = 1; i <= s.Length; i++)
				{
					if (i < s.Length && s[i].Price - s[i - 1].Price <= tol * (1 + 1e-12)) continue;
					int mask = 0;
					for (int k = start; k < i; k++) mask |= 1 << Math.Max(0, Math.Min(30, s[k].Range));
					int n = 0; for (int m = mask; m != 0; m >>= 1) n += m & 1;
					if (n >= 2)
					{
						double lo0 = s[start].Price, hi0 = s[i - 1].Price, minH = 0.25 * tol;
						if (hi0 - lo0 < minH) { double mid = 0.5 * (lo0 + hi0); lo0 = mid - 0.5 * minH; hi0 = mid + 0.5 * minH; }
						l.Add(lo0); h.Add(hi0); c.Add(n);
					}
					start = i;
				}
			}
			lo = l.ToArray(); hi = h.ToArray(); count = c.ToArray();
		}

		static bool SameLevels(Ind03Level[] a, Ind03Level[] b)
		{
			if (a == null || b == null || a.Length != b.Length) return false;
			for (int i = 0; i < a.Length; i++) if (a[i].Range != b[i].Range || a[i].F != b[i].F || a[i].Price != b[i].Price) return false;
			return true;
		}

		/// <summary>SegmentPerBar record: copy the engine-owned lattice by value (null when LatticeFor returned nothing), merged-count bands,
		/// anchors (ring bar numbers mapped to times) and the KD-09 point query on the loaded confluence cf.</summary>
		public static Ind03DvpRec MakeDvp(int bar, DateTime time, double close, double atr, DvpLattice lat, _BarRing ring, double mergeAtr, DvpConfluence cf,
			_IND_03_FibonacciLattice.EKd09Reference refMode, Ind03DvpRec prev)
		{
			var r = new Ind03DvpRec { Bar = bar, Time = time, Close = close, Atr = atr, Kd09Ref = double.NaN };
			if (lat == null) return r;
			var lv = new Ind03Level[lat.Count];
			for (int i = 0; i < lat.Count; i++) lv[i] = new Ind03Level { Range = lat.Range[i] + 1, F = lat.F[i], Price = lat.Price[i] };
			r.Levels = SameLevels(lv, prev.Levels) ? prev.Levels : lv;
			if (ReferenceEquals(r.Levels, prev.Levels) && prev.Atr == atr) { r.MergeLo = prev.MergeLo; r.MergeHi = prev.MergeHi; r.MergeCount = prev.MergeCount; }
			else MergeBands(r.Levels, atr, mergeAtr, out r.MergeLo, out r.MergeHi, out r.MergeCount);
			int nr = lat.Ranges;
			var aa = new double[nr]; var bb = new double[nr]; var at = new DateTime[nr]; var bt = new DateTime[nr];
			int newest = ring != null && ring.Count > 0 ? ring[0].bar : int.MinValue;
			for (int j = 0; j < nr; j++)
			{
				aa[j] = bb[j] = double.NaN;
				if (!lat.RangeOk[j]) continue;
				aa[j] = lat.AnchorA[j]; bb[j] = lat.AnchorB[j];
				at[j] = TimeOf(ring, newest, lat.AnchorABar[j]); bt[j] = TimeOf(ring, newest, lat.AnchorBBar[j]);
			}
			bool same = prev.AnchorA != null && prev.AnchorA.Length == nr;
			for (int j = 0; same && j < nr; j++)
				same = (prev.AnchorA[j].Equals(aa[j])) && prev.AnchorB[j].Equals(bb[j]) && prev.AnchorATime[j] == at[j] && prev.AnchorBTime[j] == bt[j];
			if (same) { r.AnchorA = prev.AnchorA; r.AnchorB = prev.AnchorB; r.AnchorATime = prev.AnchorATime; r.AnchorBTime = prev.AnchorBTime; }
			else { r.AnchorA = aa; r.AnchorB = bb; r.AnchorATime = at; r.AnchorBTime = bt; }
			if (cf != null)
			{
				double refPx = close; int refRange = -1;
				if (refMode == _IND_03_FibonacciLattice.EKd09Reference.NearestLevel)
				{
					double best = double.MaxValue;
					foreach (Ind03Level x in r.Levels) { double d = Math.Abs(x.Price - close); if (d < best) { best = d; refPx = x.Price; refRange = x.Range; } }
				}
				int fam, nRanges;
				cf.FamiliesAt(refPx, 0.30, out fam, out nRanges);
				double dis = double.NaN;
				if (atr > 0)
				{
					double best = double.MaxValue;
					foreach (Ind03Level x in r.Levels)
					{
						if (x.Range == refRange) continue;
						double d = Math.Abs(x.Price - refPx);
						if (refRange < 0 && d <= 0.30 * atr) continue;
						if (d < best) best = d;
					}
					if (best < double.MaxValue) dis = best / atr;
				}
				r.Kd09 = Kd09State(nRanges, dis);
				r.Kd09Ref = refPx;
			}
			return r;
		}

		static DateTime TimeOf(_BarRing ring, int newest, int bar)
		{
			if (ring == null || bar == int.MinValue) return DateTime.MinValue;
			int ago = newest - bar;
			return ago >= 0 && ago < ring.Count ? ring[ago].time : DateTime.MinValue;
		}

		/// <summary>IND-03 §5 G0-F lifetime on a publish at Data1 time t1: a current set whose (slot, rangeId) is gone is closed at t1 (kept as
		/// history up to MaxHistorySets); a new (slot, rangeId) opens a set starting at its levels' createdTime.</summary>
		public void OnPublish(DateTime t1, Ind03FibHost fib)
		{
			var seen = new HashSet<long>();
			var fresh = new List<Ind03Set>();
			for (int sl = 0; sl < fib.Pub.Length; sl++)
			{
				List<FibLevel> pub = fib.Pub[sl];
				var byId = new Dictionary<long, List<FibLevel>>();
				foreach (FibLevel lv in pub)
				{
					List<FibLevel> g;
					if (!byId.TryGetValue(lv.rangeId, out g)) { g = new List<FibLevel>(); byId[lv.rangeId] = g; }
					g.Add(lv);
				}
				foreach (KeyValuePair<long, List<FibLevel>> kv in byId)
				{
					long key = ((long)sl << 56) ^ kv.Key;
					seen.Add(key);
					if (m_current.Exists(s => s.Slot == sl && s.RangeId == kv.Key)) continue;
					FibLevel f0 = kv.Value[0];
					var s0 = new Ind03Set { Slot = sl, Range = f0.range, RangeId = kv.Key, Label = fib.Labels[sl], Created = f0.createdTime, Up = f0.up, ATime = f0.aTime, BTime = f0.bTime };
					FibSwingInfo si = f0.range >= 1 && f0.range <= fib.PubRange[sl].Length ? fib.PubRange[sl][f0.range - 1] : null;
					s0.APrice = si != null && si.rangeId == kv.Key ? si.aPrice : double.NaN;
					s0.BPrice = si != null && si.rangeId == kv.Key ? si.bPrice : double.NaN;
					s0.Ratios = new double[kv.Value.Count]; s0.Prices = new double[kv.Value.Count];
					for (int i = 0; i < kv.Value.Count; i++) { s0.Ratios[i] = FibRatios.Value(kv.Value[i].ratio); s0.Prices[i] = kv.Value[i].price; }
					fresh.Add(s0);
				}
			}
			for (int i = m_current.Count - 1; i >= 0; i--)
			{
				Ind03Set s = m_current[i];
				if (seen.Contains(((long)s.Slot << 56) ^ s.RangeId)) continue;
				m_current.RemoveAt(i);
				if (m_maxSets > 0) m_history.Add(s.ClosedAt(t1));
			}
			while (m_history.Count > m_maxSets) m_history.RemoveAt(0);
			m_current.AddRange(fresh);
		}

		/// <summary>Per-Data1-bar qualifying clusters -> cluster spans (colour by FibConfluence.ConfType).</summary>
		public void OnClusters(DateTime t1, List<FibCluster> q)
		{
			var bands = new List<Ind03SpanTracker.Band>();
			foreach (FibCluster c in q)
			{
				EFibConfType ty = FibConfluence.ConfType(c.tfCount, c.famCount);
				if (ty == EFibConfType.None) continue;
				bands.Add(new Ind03SpanTracker.Band { Kind = (EInd03Span)(int)ty, Score = c.score, Lo = c.lo, Hi = c.hi });
			}
			stepTracker(m_clu, t1, bands);
		}

		void stepTracker(Ind03SpanTracker tr, DateTime t, List<Ind03SpanTracker.Band> bands)
		{
			m_closedScratch.Clear();
			tr.Step(t, bands, m_closedScratch);
			foreach (Ind03Span s in m_closedScratch) m_spans.Append(new Ind03SpanRef { End = s.End, Span = s });
			if (m_spans.Count > m_max) m_spans.DropFront(m_spans.Count - m_max);
		}

		/// <summary>Both mode (§6): bands where a DVP lattice level of the newest record and a published G0-F level lie within 0.30 x ATR5;
		/// overlapping pair bands merge. Nothing while ATR5 is not usable.</summary>
		public static List<Ind03SpanTracker.Band> CombinedBands(Ind03Level[] dvp, IList<List<FibLevel>> pub, double atr5)
		{
			var pairs = new List<Ind03SpanTracker.Band>();
			double tol = CombinedTolAtr * atr5;
			if (dvp == null || pub == null || !(tol > 0)) return pairs;
			foreach (Ind03Level d in dvp)
				foreach (List<FibLevel> sl in pub)
					foreach (FibLevel f in sl)
						if (Math.Abs(d.Price - f.price) <= tol * (1 + 1e-12))
							pairs.Add(new Ind03SpanTracker.Band { Kind = EInd03Span.Combined, Score = 1, Lo = Math.Min(d.Price, f.price), Hi = Math.Max(d.Price, f.price) });
			pairs.Sort((a, b) => a.Lo.CompareTo(b.Lo));
			var merged = new List<Ind03SpanTracker.Band>();
			foreach (Ind03SpanTracker.Band b in pairs)
			{
				if (merged.Count > 0 && b.Lo <= merged[merged.Count - 1].Hi)
				{
					Ind03SpanTracker.Band m = merged[merged.Count - 1];
					m.Hi = Math.Max(m.Hi, b.Hi); m.Score++;
					merged[merged.Count - 1] = m;
				}
				else merged.Add(b);
			}
			return merged;
		}

		/// <summary>End of one Data1 bar: last close / ATR5 (near filter) and, in Both, the combined highlight step.</summary>
		public void OnData1(DateTime t1, double close, double atr5, bool both, Ind03FibHost fib)
		{
			m_lastTime = t1; m_lastClose = close; m_lastAtr5 = atr5;
			if (!both || fib == null) return;
			Ind03DvpRec last = LastDvp;
			stepTracker(m_comb, t1, CombinedBands(last.Levels, fib.Pub, atr5));
		}

		public Ind03Snapshot Snapshot(long revision, Ind03Style style)
		{
			m_dvp.Publish(); m_spans.Publish();
			var open = new List<Ind03Span>();
			open.AddRange(m_clu.OpenCopies()); open.AddRange(m_comb.OpenCopies());
			var sets = new List<Ind03Set>(m_history.Count + m_current.Count);
			sets.AddRange(m_history); sets.AddRange(m_current);
			return new Ind03Snapshot { Dvp = m_dvp.Snapshot(), ClosedSpans = m_spans.Snapshot(), OpenSpans = open.ToArray(), Sets = sets.ToArray(), Style = style,
				LastClose = m_lastClose, LastAtr5 = m_lastAtr5, LastTime = m_lastTime, Revision = revision };
		}
	}

	/// <summary>One drawn DVP lattice segment: key (range, ratio) at one price over records [FirstIdx, LastIdx].</summary>
	internal struct Ind03Segment
	{
		public int Range; public double F, Price; public int FirstIdx, LastIdx; public DateTime Start, End;
	}

	/// <summary>One right-margin label after layout.</summary>
	internal struct Ind03Label
	{
		public string Text; public float DesiredY, Y; public Color Color;
	}

	/// <summary>IND-03 geometry (testable in data space) and the GDI+ painter.</summary>
	internal static class Ind03Painter
	{
		/// <summary>IND-03 §5 SegmentPerBar over records [lo, hi]: consecutive records emitting the same key (range, ratio) at the same price
		/// form one segment; a missing key, a price change or an invalid record (no lattice) breaks it. Start = the first emitting record's time.</summary>
		public static List<Ind03Segment> Segments(CustomDrawChunkStore<Ind03DvpRec>.View recs, int lo, int hi)
		{
			var done = new List<Ind03Segment>();
			var open = new Dictionary<long, Ind03Segment>();
			Ind03Level[] prevArr = null;
			for (int i = lo; i <= hi; i++)
			{
				Ind03DvpRec r = recs[i];
				if (!r.Valid)
				{
					foreach (Ind03Segment s in open.Values) done.Add(s);
					open.Clear(); prevArr = null;
					continue;
				}
				if (ReferenceEquals(r.Levels, prevArr))
				{
					var keys = new List<long>(open.Keys);
					foreach (long k in keys) { Ind03Segment s = open[k]; s.LastIdx = i; s.End = r.Time; open[k] = s; }
					continue;
				}
				var next = new Dictionary<long, Ind03Segment>();
				foreach (Ind03Level lv in r.Levels)
				{
					long key = Key(lv.Range, lv.F);
					if (next.ContainsKey(key)) continue;
					Ind03Segment s;
					if (open.TryGetValue(key, out s) && s.Price == lv.Price) { s.LastIdx = i; s.End = r.Time; open.Remove(key); }
					else s = new Ind03Segment { Range = lv.Range, F = lv.F, Price = lv.Price, FirstIdx = i, LastIdx = i, Start = r.Time, End = r.Time };
					next[key] = s;
				}
				foreach (Ind03Segment s in open.Values) done.Add(s);
				open = next;
				prevArr = r.Levels;
			}
			foreach (Ind03Segment s in open.Values) done.Add(s);
			done.Sort((a, b) => a.FirstIdx != b.FirstIdx ? a.FirstIdx.CompareTo(b.FirstIdx) : a.Price.CompareTo(b.Price));
			return done;
		}

		/// <summary>Segments still active on the newest record (ShowHistory = false): walks back from the newest record while the key is
		/// emitted at the same price.</summary>
		public static List<Ind03Segment> ActiveSegments(CustomDrawChunkStore<Ind03DvpRec>.View recs)
		{
			var outp = new List<Ind03Segment>();
			if (recs == null || recs.Count == 0) return outp;
			int last = recs.Count - 1;
			Ind03DvpRec r = recs[last];
			if (!r.Valid) return outp;
			foreach (Ind03Level lv in r.Levels)
			{
				int first = last;
				for (int i = last - 1; i >= 0; i--)
				{
					Ind03DvpRec p = recs[i];
					if (!p.Valid || !Has(p.Levels, lv)) break;
					first = i;
				}
				outp.Add(new Ind03Segment { Range = lv.Range, F = lv.F, Price = lv.Price, FirstIdx = first, LastIdx = last, Start = recs[first].Time, End = r.Time });
			}
			return outp;
		}

		static bool Has(Ind03Level[] a, Ind03Level x)
		{
			foreach (Ind03Level y in a) if (y.Range == x.Range && y.F == x.F && y.Price == x.Price) return true;
			return false;
		}

		static long Key(int range, double f) { return ((long)range << 32) ^ (long)Math.Round((f + 10) * 100000); }

		/// <summary>§6 cluster opacity: base x 1.0 / 1.5 / 2.0 for score 2 / 3 / 4 or more, capped at 0.60.</summary>
		public static double ClusterAlpha(double baseOpacity, int score)
		{
			double m = score >= 4 ? 2.0 : score == 3 ? 1.5 : 1.0;
			return Math.Min(0.60, baseOpacity * m);
		}

		/// <summary>§6 DVP range line width: R1 1 px, R2 1.5 px, R3 2 px, R4 2.5 px.</summary>
		public static float RangeWidth(int range) { return 1f + 0.5f * (Math.Max(1, Math.Min(4, range)) - 1); }

		/// <summary>§6 G0-F ray dash per slot: daily Dot, slot 1 Dash, slot 2 DashDot.</summary>
		public static DashStyle SlotDash(int slot, bool daily) { return daily ? DashStyle.Dot : slot == 0 ? DashStyle.Dash : slot == 1 ? DashStyle.DashDot : DashStyle.Dot; }

		public static Color SlotColor(Ind03Style st, int slot) { return slot == 0 ? st.Fib15Color : slot == 1 ? st.Fib30Color : st.FibDailyColor; }

		public static Color SpanColor(Ind03Style st, EInd03Span k)
		{
			switch (k)
			{
				case EInd03Span.Mtf: return st.ClusterMtfColor;
				case EInd03Span.FibFam: return st.ClusterFibFamColor;
				case EInd03Span.MtfFam: return st.ClusterMtfFamColor;
				default: return st.CombinedColor;
			}
		}

		/// <summary>IND-00 F-T7 / IND-03 §6 label layout: sorted by Y; labels whose desired Y lie within one label height of the previous group when
		/// the view cannot hold them all are merged ("0.62/0.618"); then de-collided in price order inside [top, bottom].</summary>
		public static List<Ind03Label> Layout(List<Ind03Label> labels, float lineHeight, float top, float bottom)
		{
			var s = new List<Ind03Label>(labels);
			s.Sort((a, b) => a.DesiredY.CompareTo(b.DesiredY));
			int fit = lineHeight > 0 ? (int)Math.Floor((bottom - top) / lineHeight) : s.Count;
			if (s.Count > fit && s.Count > 0)
			{
				var merged = new List<Ind03Label>();
				foreach (Ind03Label l in s)
				{
					if (merged.Count > 0 && l.DesiredY - merged[merged.Count - 1].DesiredY < lineHeight)
					{
						Ind03Label m = merged[merged.Count - 1];
						m.Text = m.Text + "/" + l.Text;
						merged[merged.Count - 1] = m;
					}
					else merged.Add(l);
				}
				s = merged;
			}
			var ys = new List<float>(s.Count);
			foreach (Ind03Label l in s) ys.Add(l.DesiredY);
			float[] placed = CustomDrawLabels.Decollide(ys, lineHeight, top, bottom);
			for (int i = 0; i < s.Count; i++) { Ind03Label l = s[i]; l.Y = placed[i]; s[i] = l; }
			return s;
		}

		public static string Ratio(double f) { return f.ToString("0.###", CultureInfo.InvariantCulture); }

		static bool NearOk(Ind03Snapshot s, double price)
		{
			if (!s.Style.ShowOnlyNear) return true;
			return FibConfluence.Near(price, s.LastClose, s.Style.NearAtr, s.LastAtr5);
		}

		/// <summary>Visible record range of a DVP view (clamped to [first, last], widened by one record).</summary>
		public static bool VisibleRange(CustomDrawView v, CustomDrawChunkStore<Ind03DvpRec>.View recs, out int lo, out int hi)
		{
			lo = 0; hi = -1;
			if (recs == null || recs.Count == 0) return false;
			if (!v.Clamp(recs[0].Time, recs[recs.Count - 1].Time)) return false;
			lo = recs.LowerBound(r => r.Time, v.LeftTime);
			hi = recs.UpperBound(r => r.Time, v.RightTime) - 1;
			if (lo > 0) lo--;
			if (hi < recs.Count - 1) hi++;
			return hi >= lo;
		}

		/// <summary>DVP segments drawn for the view: all visible segments (ShowHistory) or only those active on the newest record.</summary>
		public static List<Ind03Segment> DrawnSegments(CustomDrawView v, Ind03Snapshot s)
		{
			var recs = s.Dvp;
			if (recs == null || recs.Count == 0) return new List<Ind03Segment>();
			if (!s.Style.ShowHistory) return ActiveSegments(recs);
			int lo, hi;
			if (!VisibleRange(v, recs, out lo, out hi)) return new List<Ind03Segment>();
			return Segments(recs, lo, hi);
		}

		/// <summary>BeforeSeries: cluster / merged / combined bands, DVP segments, G0-F rays, anchors.</summary>
		public static void DrawShapes(Graphics g, CustomDrawView v, Ind03Snapshot s)
		{
			Ind03Style st = s.Style;
			DateTime first = DateTime.MaxValue, last = s.LastTime;
			if (s.Dvp != null && s.Dvp.Count > 0) { first = s.Dvp[0].Time; if (s.Dvp[s.Dvp.Count - 1].Time > last) last = s.Dvp[s.Dvp.Count - 1].Time; }
			foreach (Ind03Set x in s.Sets) if (x.Created < first) first = x.Created;
			if (s.ClosedSpans != null && s.ClosedSpans.Count > 0 && s.ClosedSpans[0].Span.Start < first) first = s.ClosedSpans[0].Span.Start;
			if (first == DateTime.MaxValue || last == default(DateTime)) return;
			if (!v.Clamp(first, last)) return;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			if (st.ShowClusters) drawSpans(g, v, s);
			if (st.ShowDvp) drawDvp(g, v, s);
			if (st.ShowFib) drawSets(g, v, s);
		}

		static void drawSpans(Graphics g, CustomDrawView v, Ind03Snapshot s)
		{
			Ind03Style st = s.Style;
			if (st.ShowDvp && s.Dvp != null && s.Dvp.Count > 0)
			{
				int lo, hi;
				if (VisibleRange(v, s.Dvp, out lo, out hi))
					for (int i = lo; i <= hi; i++)
					{
						Ind03DvpRec r = s.Dvp[i];
						if (r.MergeLo == null || r.MergeLo.Length == 0) continue;
						float x0 = v.XOf(r.Time, r.Close), x1 = i + 1 < s.Dvp.Count ? v.XOf(s.Dvp[i + 1].Time, r.Close) : x0 + Math.Max(1f, v.BarPitchPx);
						if (!CustomDrawView.Finite(x0) || !CustomDrawView.Finite(x1) || x1 <= x0) continue;
						for (int k = 0; k < r.MergeLo.Length; k++)
						{
							float top, bottom; v.BandY(r.MergeLo[k], r.MergeHi[k], out top, out bottom);
							if (!CustomDrawView.Finite(top) || !CustomDrawView.Finite(bottom)) continue;
							using (var br = new SolidBrush(CustomDrawPalette.WithAlpha(st.DvpLatticeColor, ClusterAlpha(st.ClusterOpacity, r.MergeCount[k] + 1))))
								g.FillRectangle(br, x0, top, x1 - x0, Math.Max(1f, bottom - top));
						}
					}
			}
			if (!st.ShowFib) return;
			var spans = new List<Ind03Span>();
			if (s.ClosedSpans != null && s.ClosedSpans.Count > 0)
				for (int i = s.ClosedSpans.LowerBound(r => r.End, v.LeftTime); i < s.ClosedSpans.Count; i++)
				{
					Ind03Span sp = s.ClosedSpans[i].Span;
					if (sp.Start <= v.RightTime) spans.Add(sp);
				}
			spans.AddRange(s.OpenSpans);
			foreach (Ind03Span sp in spans)
			{
				if (sp.Kind == EInd03Span.Combined && st.Mode != _IND_03_FibonacciLattice.EFibLatticeMode.Both) continue;
				var pts = new List<PointF>(2 * sp.Times.Length + 2);
				for (int i = 0; i < sp.Times.Length; i++) { float x = v.XOf(sp.Times[i], sp.Hi[i]), y = v.YOf(sp.Hi[i]); if (CustomDrawView.Finite(x) && CustomDrawView.Finite(y)) pts.Add(new PointF(x, y)); }
				for (int i = sp.Times.Length - 1; i >= 0; i--) { float x = v.XOf(sp.Times[i], sp.Lo[i]), y = v.YOf(sp.Lo[i]); if (CustomDrawView.Finite(x) && CustomDrawView.Finite(y)) pts.Add(new PointF(x, y)); }
				if (pts.Count < 2) continue;
				if (pts.Count == 2) { pts.Add(new PointF(pts[1].X + 2f, pts[1].Y)); pts.Add(new PointF(pts[0].X + 2f, pts[0].Y)); }
				Color c = SpanColor(st, sp.Kind);
				if (sp.Kind == EInd03Span.Combined) using (var pen = new Pen(CustomDrawPalette.Opaque(c), 1.5f)) g.DrawPolygon(pen, pts.ToArray());
				else using (var br = new SolidBrush(CustomDrawPalette.WithAlpha(c, ClusterAlpha(st.ClusterOpacity, sp.Score)))) g.FillPolygon(br, pts.ToArray());
			}
		}

		static void drawDvp(Graphics g, CustomDrawView v, Ind03Snapshot s)
		{
			Ind03Style st = s.Style;
			var recs = s.Dvp;
			if (recs == null || recs.Count == 0) return;
			foreach (Ind03Segment seg in DrawnSegments(v, s))
			{
				if (!NearOk(s, seg.Price)) continue;
				bool active = seg.LastIdx == recs.Count - 1;
				float y = v.YOf(seg.Price), x0, x1;
				if (!CustomDrawView.Finite(y) || !SegmentX(v, st, seg, active, out x0, out x1)) continue;
				using (var pen = new Pen(CustomDrawPalette.WithAlpha(st.DvpLatticeColor, active ? 1.0 : 0.55), RangeWidth(seg.Range))) g.DrawLine(pen, x0, y, x1, y);
			}
			if (!st.ShowAnchors) return;
			int lo, hi;
			if (!VisibleRange(v, recs, out lo, out hi)) return;
			Ind03DvpRec r = recs[hi];
			if (r.AnchorA == null) return;
			for (int j = 0; j < r.AnchorA.Length; j++) anchor(g, v, st, r.AnchorATime[j], r.AnchorA[j], r.AnchorBTime[j], r.AnchorB[j]);
		}

		static void anchor(Graphics g, CustomDrawView v, Ind03Style st, DateTime at, double a, DateTime bt, double b)
		{
			if (at == DateTime.MinValue || bt == DateTime.MinValue || !CustomDrawView.IsPrice(a) || !CustomDrawView.IsPrice(b)) return;
			float xa = v.XOf(at, a), ya = v.YOf(a), xb = v.XOf(bt, b), yb = v.YOf(b);
			if (!CustomDrawView.Finite(xa) || !CustomDrawView.Finite(ya) || !CustomDrawView.Finite(xb) || !CustomDrawView.Finite(yb)) return;
			using (var pen = new Pen(CustomDrawPalette.WithAlpha(st.AnchorColor, 0.5), 1f)) g.DrawLine(pen, xa, ya, xb, yb);
			using (var br = new SolidBrush(st.AnchorColor)) { g.FillRectangle(br, xa - 2f, ya - 2f, 4f, 4f); g.FillRectangle(br, xb - 2f, yb - 2f, 4f, 4f); }
		}

		/// <summary>§5 SegmentPerBar x span: from the first emitting record's time to the last one's (active on the newest record: to the right
		/// edge, left of the label margin). One bar pitch wide when both ends coincide.</summary>
		public static bool SegmentX(CustomDrawView v, Ind03Style st, Ind03Segment seg, bool active, out float x0, out float x1)
		{
			x0 = v.XOf(seg.Start, seg.Price);
			x1 = active ? v.View.Right - Math.Max(0, st.RightMarginPx) : v.XOf(seg.End, seg.Price);
			if (!CustomDrawView.Finite(x0) || !CustomDrawView.Finite(x1)) return false;
			if (x1 <= x0) x1 = x0 + Math.Max(1f, v.BarPitchPx);
			return true;
		}

		/// <summary>§5 G0-F ray x span: starts at the creation bar (never earlier; clipped at the view's left edge only when the creation bar is
		/// off-screen to the left), ends at the replacement bar or, while current, at the right edge. False when nothing is visible.</summary>
		public static bool RayX(CustomDrawView v, Ind03Style st, Ind03Set x, double price, out float x0, out float x1)
		{
			x0 = v.XOf(x.Created, price);
			x1 = x.Current ? v.View.Right - Math.Max(0, st.RightMarginPx) : v.XOf(x.End, price);
			if (!CustomDrawView.Finite(x1)) return false;
			if (!CustomDrawView.Finite(x0)) { if (x.Created > v.RightTime) return false; x0 = v.View.Left; }
			return x1 > x0;
		}

		/// <summary>G0-F rays drawn for the view: current sets always, replaced sets only with ShowHistory; a ray starts at Created (never
		/// earlier) and ends at End (current: the right edge).</summary>
		public static List<Ind03Set> DrawnSets(CustomDrawView v, Ind03Snapshot s)
		{
			var outp = new List<Ind03Set>();
			foreach (Ind03Set x in s.Sets)
			{
				if (!x.Current && !s.Style.ShowHistory) continue;
				if (x.Created > v.RightTime || (!x.Current && x.End < v.LeftTime)) continue;
				outp.Add(x);
			}
			return outp;
		}

		static void drawSets(Graphics g, CustomDrawView v, Ind03Snapshot s)
		{
			Ind03Style st = s.Style;
			foreach (Ind03Set x in DrawnSets(v, s))
			{
				bool daily = x.Slot < st.FibDaily.Length && st.FibDaily[x.Slot];
				Color c = SlotColor(st, x.Slot);
				for (int i = 0; i < x.Prices.Length; i++)
				{
					double p = x.Prices[i];
					if (!NearOk(s, p)) continue;
					float y = v.YOf(p), x0, x1;
					if (!CustomDrawView.Finite(y) || !RayX(v, st, x, p, out x0, out x1)) continue;
					using (var pen = new Pen(CustomDrawPalette.WithAlpha(c, x.Current ? 1.0 : 0.45), 1f) { DashStyle = SlotDash(x.Slot, daily) }) g.DrawLine(pen, x0, y, x1, y);
				}
				if (st.ShowAnchors && x.Current) anchor(g, v, st, x.ATime, x.APrice, x.BTime, x.BPrice);
			}
		}

		/// <summary>Labels of the lines that reach the right edge (active DVP segments, current G0-F sets).</summary>
		public static List<Ind03Label> Labels(CustomDrawView v, Ind03Snapshot s)
		{
			Ind03Style st = s.Style;
			var outp = new List<Ind03Label>();
			if (st.ShowDvp && s.Dvp != null && s.Dvp.Count > 0)
				foreach (Ind03Segment seg in DrawnSegments(v, s))
				{
					if (seg.LastIdx != s.Dvp.Count - 1 || !NearOk(s, seg.Price)) continue;
					float y = v.YOf(seg.Price);
					if (CustomDrawView.Finite(y)) outp.Add(new Ind03Label { Text = Ratio(seg.F) + " R" + seg.Range.ToString(CultureInfo.InvariantCulture), DesiredY = y, Color = st.DvpLatticeColor });
				}
			if (st.ShowFib)
				foreach (Ind03Set x in DrawnSets(v, s))
				{
					if (!x.Current) continue;
					for (int i = 0; i < x.Prices.Length; i++)
					{
						if (!NearOk(s, x.Prices[i])) continue;
						float y = v.YOf(x.Prices[i]);
						if (CustomDrawView.Finite(y)) outp.Add(new Ind03Label { Text = Ratio(x.Ratios[i]) + " " + (x.Label ?? ""), DesiredY = y, Color = SlotColor(st, x.Slot) });
					}
				}
			return outp;
		}

		/// <summary>Status badge text.</summary>
		public static string Badge(Ind03Snapshot s)
		{
			Ind03Style st = s.Style;
			var sb = new StringBuilder("FIB ");
			sb.Append(st.Mode.ToString());
			if (st.ShowDvp) sb.Append(" DVP Data").Append(st.DvpDs.ToString(CultureInfo.InvariantCulture)).Append(" R").Append(st.DvpRanges.ToString(CultureInfo.InvariantCulture));
			if (st.ShowFib && st.FibLabels.Length > 0) sb.Append(" G0 ").Append(string.Join("|", st.FibLabels));
			if (st.NoWitness) sb.Append(" NO WITNESS");
			if (st.ShowFib && !string.IsNullOrEmpty(st.MissingWitnesses)) sb.Append(" (no ").Append(st.MissingWitnesses).Append(')');
			if (s.Dvp != null && s.Dvp.Count > 0 && st.ShowDvp && !s.Dvp[s.Dvp.Count - 1].Valid) sb.Append(" WARMUP");
			return sb.ToString();
		}

		/// <summary>KD-09 badge text of the newest record.</summary>
		public static string Kd09Text(Ind03DvpRec r)
		{
			string px = CustomDrawView.IsPrice(r.Kd09Ref) ? " @ " + r.Kd09Ref.ToString("0.00###", CultureInfo.InvariantCulture) : "";
			switch (r.Kd09)
			{
				case EKd09State.Pass: return "KD09 PASS" + px;
				case EKd09State.Disagree: return "KD09 DISAGREE?" + px;
				default: return "KD09 —" + px;
			}
		}

		/// <summary>BeforeFGShapes: de-collided right-margin labels with leader lines, the badge and the KD-09 badge.</summary>
		public static void DrawLabels(Graphics g, CustomDrawView v, Ind03Snapshot s)
		{
			Ind03Style st = s.Style;
			using (var font = new Font("Arial", Math.Max(6, st.LabelFontSize)))
			{
				float lh = font.Height;
				if (st.ShowRatioLabels)
				{
					DateTime first = s.Dvp != null && s.Dvp.Count > 0 ? s.Dvp[0].Time : s.LastTime;
					DateTime last = s.LastTime > (s.Dvp != null && s.Dvp.Count > 0 ? s.Dvp[s.Dvp.Count - 1].Time : DateTime.MinValue) ? s.LastTime : s.Dvp[s.Dvp.Count - 1].Time;
					foreach (Ind03Set x in s.Sets) if (x.Created < first) first = x.Created;
					if (v.Clamp(first, last))
					{
						var raw = Labels(v, s);
						for (int i = 0; i < raw.Count; i++) { Ind03Label l = raw[i]; l.DesiredY -= lh / 2f; raw[i] = l; }
						float lx = v.View.Right - Math.Max(0, st.RightMarginPx) + 4f;
						foreach (Ind03Label l in Layout(raw, lh, v.View.Top, v.View.Bottom))
						{
							if (Math.Abs(l.Y - l.DesiredY) > 1f)
								using (var pen = new Pen(CustomDrawPalette.WithAlpha(l.Color, 0.6), 1f)) g.DrawLine(pen, lx - 4f, l.DesiredY + lh / 2f, lx, l.Y + lh / 2f);
							using (var br = new SolidBrush(CustomDrawPalette.Opaque(l.Color))) g.DrawString(l.Text, font, br, lx, l.Y);
						}
					}
				}
				using (var br = new SolidBrush(st.AnchorColor))
				{
					if (st.ShowBadge) g.DrawString(Badge(s), font, br, v.View.Left + 4f, v.View.Top + 4f);
					if (st.ShowKd09Badge && st.ShowDvp && s.Dvp != null && s.Dvp.Count > 0)
					{
						string k = Kd09Text(s.Dvp[s.Dvp.Count - 1]);
						float w = Math.Max(0, st.RightMarginPx);
						g.DrawString(k, font, br, v.View.Right - Math.Max(w, 8f * k.Length), v.View.Top + 4f);
					}
				}
			}
		}
	}
}
