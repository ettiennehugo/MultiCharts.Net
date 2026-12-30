using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PowerLanguage.Function
{
	// GX-1 (specs/generic-exit-manager-spec.md rev 1.1 §8.1). Pure C#: no MultiCharts types.
	// Trade management only. The engine never opens a position and never reverses one. It takes an existing position to flat.
	// T1 and the final target are planned from the planned entry and the planned R. T1-SKIPPED compares the actual fill with that planned T1.
	// Idx companions are resolved here. GX-3 puts the eight Idx Inputs on _GenericExit and on hosts (owner 2026-11-12 07:31 ET). GX-1 adds no [Input].

	public enum EInitialStop { EntryProvided, AtrMultiple, FixedTicks, SignalBarExtreme, SwingExtreme, Percent }
	public enum ETargetMode { ScaleOutThenRunner, SingleTarget, None }
	public enum ESingleLotMode { ExitAtT1, RunnerOnly }
	/// <summary>PercentOfEntry: the trigger value is a fraction of the entry price, 0 to 1 with 1 = 100% (0.01 = 1%; Ettienne 2026-12-09).</summary>
	public enum ETriggerUnit { RMultiple, PercentOfEntry, Ticks, Points, CurrencyPerContract }
	public enum EBreakEven { AfterT1, AtTrigger, Off }
	public enum ETrailMode { Chandelier, Atr, BarExtreme, Ema, RollLevel, None }
	public enum ETrailStart { AfterT1, AtTrigger, Immediately }
	public enum ESessionExit { FlatBy, HoldOvernight }
	public enum ERollExit { FlattenBeforeSplice, Ignore }
	public enum EExitControl { None, FixedBars, RandomBars }
	public enum EAddStopMode { RaiseToAddLow, KeepCurrent }
	public enum EGxBarKind { Minute, Day, Week, Month, Second, Tick, Range }
	/// <summary>T-SR1 SR-4 (specs/toolkit-orderflow-sandboxrules-spec.md): named exit presets, promoted from the sandbox ESandboxExit.
	/// Decision E6: same member order and values as ESandboxExit, so saved workspace Inputs keep their meaning. Append only.</summary>
	public enum EGxPreset { Off = 0, HvnTarget = 1, NakedPoc = 2, BalanceWidth = 3, Partial1R = 4, FixedR = 5, Partial15R = 6, BreakEven3R = 7, FreeRoll = 8 }
	/// <summary>T-SR1 SR-10 (decision E7): how T1 is planned. Trigger = T1Unit / T1Value (the default, unchanged). MidToTarget = the
	/// tick-rounded midpoint of the planned entry and the final target level, at least 1 tick past the entry and 1 tick short of the
	/// target; a target under 2 ticks away turns T1 off for that trade. T1Value is not read in MidToTarget.</summary>
	public enum ET1Mode { Trigger = 0, MidToTarget = 1 }

	public sealed class ExitConfig
	{
		public string Id = "GX";
		public bool Embedded;
		public bool InPortfolio;
		public int ControlSeed = 12345;

		public EInitialStop InitialStop = EInitialStop.AtrMultiple;
		public double StopAtrMult = 1.5;
		public int StopAtrLength = 14;
		public int StopTicks;
		public int StopSwingBars = 5;
		public double StopPct;   // fraction of the entry price, 0 to 1 (0.02 = 2%)
		public bool FillBarDisasterStop = true;

		public ETargetMode TargetMode = ETargetMode.ScaleOutThenRunner;
		public ETriggerUnit T1Unit = ETriggerUnit.RMultiple;
		public double T1Value = 1.0;
		public double T1ScalePct = 0.5;   // fraction of the initial position closed at T1, 0 to 1 (0.5 = 50%)
		public ETriggerUnit FinalTargetUnit = ETriggerUnit.RMultiple;
		public double FinalTargetValue;
		public ESingleLotMode SingleLotMode = ESingleLotMode.ExitAtT1;
		public ET1Mode T1Mode = ET1Mode.Trigger;

		public EBreakEven BreakEven = EBreakEven.AfterT1;
		public ETriggerUnit BreakEvenUnit = ETriggerUnit.RMultiple;
		public double BreakEvenValue = 1.0;
		public int BreakEvenOffsetTicks = 1;

		public ETrailMode TrailMode = ETrailMode.Chandelier;
		public ETrailStart TrailStart = ETrailStart.AfterT1;
		public ETriggerUnit TrailStartUnit = ETriggerUnit.RMultiple;
		public double TrailStartValue = 1.0;
		public double TrailAtrMult = 3.0;
		public int TrailAtrLength = 22;
		public int TrailBars = 2;
		public int TrailEmaLength = 20;

		public int TimeStopBars;
		public int TimeStopMinutes;
		public ESessionExit SessionExit = ESessionExit.FlatBy;
		public int FlatByHHMM = -1;
		public int MaxHoldDays;

		public int NewsExitMinutes;
		public ERollExit RollExit = ERollExit.FlattenBeforeSplice;
		public EAddStopMode AddStopMode = EAddStopMode.RaiseToAddLow;
		public EExitControl ExitControl = EExitControl.None;
		public int ControlExitBarsM1 = 30;
		public int ControlExitBarsM5 = 12;
		public int ControlExitBarsM15 = 8;
		public int ControlExitBarsH1 = 6;
		public int ControlExitBarsD1 = 5;

		public int InitialStopIdx = -1;
		public int T1UnitIdx = -1;
		public int FinalTargetUnitIdx = -1;
		public int BreakEvenIdx = -1;
		public int BreakEvenUnitIdx = -1;
		public int TrailModeIdx = -1;
		public int TrailStartIdx = -1;
		public int TrailStartUnitIdx = -1;

		/// <summary>SR-4: the R-multiple preset values (the sandbox ScaleExit table, unchanged). False for Off and the level-based
		/// presets (HvnTarget, NakedPoc, BalanceWidth): the host supplies that level as the target itself.</summary>
		public static bool PresetParams(EGxPreset preset, out double t1R, out double scalePct, out bool breakEven)
		{
			t1R = 0; scalePct = 0; breakEven = false;
			if (preset == EGxPreset.Partial1R) { t1R = 1; scalePct = 0.5; breakEven = true; return true; }
			if (preset == EGxPreset.Partial15R) { t1R = 1.5; scalePct = 0.5; breakEven = true; return true; }
			if (preset == EGxPreset.FreeRoll) { t1R = 2.5; scalePct = 0.5; breakEven = true; return true; }
			if (preset == EGxPreset.BreakEven3R) { t1R = 3; scalePct = 0; breakEven = true; return true; }
			if (preset == EGxPreset.FixedR) { t1R = 1; scalePct = 0; breakEven = false; return true; }
			return false;
		}

		/// <summary>SR-4: set the targets from an R-multiple preset exactly as the sandbox hosts' honorExit does after ScaleExit
		/// (target mode, T1 in R, scale %, final target in R, break-even after T1 when the preset has it, single lot exits at T1).
		/// Returns false and changes nothing for Off and the level-based presets. Fields the preset does not set keep their values.</summary>
		public bool ApplyPreset(EGxPreset preset)
		{
			double t1, pct; bool be;
			if (!PresetParams(preset, out t1, out pct, out be)) return false;
			TargetMode = pct > 0 ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
			T1Unit = ETriggerUnit.RMultiple;
			T1Value = t1;
			T1ScalePct = pct;
			FinalTargetUnit = ETriggerUnit.RMultiple;
			FinalTargetValue = t1;
			if (be) BreakEven = EBreakEven.AfterT1;
			SingleLotMode = ESingleLotMode.ExitAtT1;
			return true;
		}
	}

	public struct ExitMarket
	{
		public double Tick;
		public double Bpv;
		public int FloorTicks;
		public double AtrStop;
		public double AtrTrail;
		public double Ema;
		public double SignalLow;
		public double SignalHigh;
		public double SwingLow;
		public double SwingHigh;
		public double EntryStop;
		public int BarMinutes;
		public EGxBarKind BarKind;
		public bool DailyOrLonger;
		public string ResolutionLabel;
	}

	public struct ExitLot
	{
		public double Fill;
		public int Qty;
	}

	public sealed class ExitPosition
	{
		public bool Open;
		public bool Long = true;
		public double PlannedEntry;
		public double Fill;
		public double Stop;
		public double InitialStop;
		public double T1Level = double.NaN;
		public double FinalLevel = double.NaN;
		public int Qty;
		public int OpenQty;
		public int T1Qty;
		public bool T1Skipped;
		public bool T1Filled;
		public bool FinalSkipped;
		public bool TrailOn;
		public bool BeDone;
		public bool GapThroughStop;
		public bool TrailThroughNext;
		public double Extreme;
		public bool ExtremeSet;
		public int ClosedBars;
		public DateTime FillTime = DateTime.MinValue;
		public string EntryOrder = "";
		public double DisasterDistance;
		public bool DisasterCalling;
		public double EquityAtEntry;
		public double MaeTradeDollars;
		public double MaeOpenDollars;
		public double RealizedDollars;
		public double SegmentRealized;
		public int AddCount;
		public double InitialRDollars;
		public double InitialRPrice;
		public double PeakRiskDollars;
		public int SegmentQty;
		public double SegmentOneR;
		public double ClosedSegmentR;
		public string RiskFlag = "";
		/// <summary>Set when the flat-by that fired was moved earlier by that day's early close or holiday halt. EXIT CLOSE appends it.</summary>
		public string FlatNote;
		/// <summary>Set when MaxHoldDays closed the trade (TIME): the session count and the cutoff date. EXIT CLOSE appends it.</summary>
		public string HoldNote;
		public string T1PlanSource = "";
		public double PlannedStop;
		public double PlannedRPrice;
		public int ControlN;
		public int RandomHold;
		public int TradeIndex;
		public readonly List<ExitLot> Lots = new List<ExitLot>();
	}

	public struct ExitBar
	{
		public double High;
		public double Low;
		public double Close;
		public double Tick;
		public double Bpv;
		public double AtrTrail;
		public double Ema;
		public double TrailLow;
		public double TrailHigh;
		public double PriorDayLow;
		public double PriorDayHigh;
		public bool HavePriorDay;
		public double EntryBarLow;
		public double EntryBarHigh;
		public DateTime TimeEt;
		public bool EarlyClose;
		public int RthCloseHHMM;
		public bool HolidayClosed;
		public double MinutesToNews;
		public int BarMinutes;
		public bool RollFlattenBar;
		public bool Invalidate;
		public bool ForceClose;
		public bool IsExitBar;
		public double ExitPrice;
		/// <summary>Embedded: a T1 touch sends the limit and keeps the stop. It does not scale out or move to breakeven until MC's quantity drops.</summary>
		public bool DeferPartial;
	}

	public struct ExitDecision
	{
		public string Reason;
		public double Stop;
		public bool StopChanged;
		public bool SendT1;
		public int T1Qty;
		public int PartialQty;
		public bool TrailThrough;
	}

	/// <summary>Orders that stay working while a position is open. A partial T1 does not replace the stop.</summary>
	public struct WorkingExit
	{
		public bool Stop;
		public int StopQty;
		public bool T1;
		public int T1Qty;
	}

	/// <summary>The one exit order a decided reason must keep working until MC is flat. Kind is market, stop, t1, target, or empty.</summary>
	public struct ExitOrder
	{
		public string Kind;
		public double Price;
		public int Qty;
	}

	/// <summary>
	/// Wrapper bar policy. The fill bar keeps the disaster stop already working and does not send an explicit stop.
	/// A later bar keeps managing, so an unfilled T1 limit does not block a stop or a flat-by.
	/// </summary>
	public sealed class WrapperRun
	{
		public bool InTrade;
		public int Opens;
		public int Journals;

		public struct Plan
		{
			public bool Disaster;
			public bool OpenTrade;
			public bool Reopen;
			public bool SkipFillBarStop;
			public bool WorkingStop;
			public bool RestingT1;
		}

		public Plan OnBar(int mcPos, bool disasterStop)
		{
			var p = new Plan();
			if (mcPos == 0)
			{
				if (InTrade) Journals++;
				InTrade = false;
				p.Disaster = disasterStop;
				return p;
			}
			p.OpenTrade = !InTrade;
			if (p.OpenTrade) Opens++;
			p.SkipFillBarStop = p.OpenTrade;
			p.Reopen = true;
			p.WorkingStop = !p.OpenTrade;
			p.RestingT1 = true;
			InTrade = true;
			return p;
		}

		public static string ExitToSend(Plan plan, string reason, bool gapThrough, ExitPosition pos, int lots)
		{
			if (!string.IsNullOrEmpty(reason))
			{
				if (plan.SkipFillBarStop && reason == "STOP" && !gapThrough) return "";
				return ExitSession.OrderFor(reason, gapThrough, pos, lots).Kind ?? "";
			}
			if (plan.WorkingStop && plan.RestingT1) return "stop+t1";
			if (plan.WorkingStop) return "stop";
			if (plan.RestingT1) return "t1";
			return "";
		}
	}

	/// <summary>
	/// Per-run GX memory. MultiCharts reuses the study instance, so StartCalc must clear this
	/// or the next run journals the previous run's package, plan and equity.
	/// </summary>
	public sealed class GxRunMemory
	{
		public bool Used, Started, Armed, PlanLive, JournalGx, PlacesT1, NextLong = true;
		public int Qty, Wait;
		public string EntryOrder = "", PlanSource = "", ExitReason = "", Package = "";
		public double PlanEntry = double.NaN, PlanStop = double.NaN, Equity = double.NaN, PlannedRisk = double.NaN;
		public readonly ExitOpenGate Gate = new ExitOpenGate();

		public void Reset()
		{
			Used = Started = Armed = PlanLive = JournalGx = PlacesT1 = false;
			NextLong = true;
			Qty = Wait = 0;
			EntryOrder = PlanSource = ExitReason = Package = "";
			PlanEntry = PlanStop = Equity = PlannedRisk = double.NaN;
			Gate.OnFlat();
		}

		public string JournalSource() { return PlacesT1 ? (PlanSource ?? "") : ""; }
		public string JournalReason(string exitName) { return PlacesT1 ? ExitSession.ReasonFromExitOrder(exitName, ExitReason) : ""; }
		public string JournalEquity() { return Used && Equity > 0 ? ExitSession.Money(Equity) : ""; }
		public string JournalRisk() { return Used && PlannedRisk > 0 ? ExitSession.Money(PlannedRisk) : ""; }
	}

	/// <summary>
	/// One engine open per MC position. Flat, or a different entry time, closes it.
	/// The same entry time does not open again.
	/// </summary>
	public sealed class ExitOpenGate
	{
		public bool EngineOpen;
		public DateTime SeenEntry = DateTime.MinValue;

		public void OnFlat()
		{
			EngineOpen = false;
			SeenEntry = DateTime.MinValue;
		}

		public bool BeginPosition(DateTime liveEntry)
		{
			bool different = EngineOpen && liveEntry != DateTime.MinValue && SeenEntry != DateTime.MinValue && liveEntry != SeenEntry;
			if (different) EngineOpen = false;
			if (!EngineOpen)
			{
				EngineOpen = true;
				if (liveEntry != DateTime.MinValue) SeenEntry = liveEntry;
				return true;
			}
			if (SeenEntry == DateTime.MinValue && liveEntry != DateTime.MinValue) SeenEntry = liveEntry;
			return false;
		}
	}

	/// <summary>GX spec rev 1.4 §4.14.3: the role of a strategy price, which sets the rounding direction (longSide = the trade's side).
	/// Stop and Target round away from the entry; LimitEntry and StopEntry round the harder way.</summary>
	public enum EPriceRole { Stop, Target, LimitEntry, StopEntry }

	/// <summary>
	/// GX spec rev 1.4 §4.14.3: the one tick-rounding helper for GX, _CustomSignal and every host. Absolute grid anchored at 0 (never at
	/// the entry), a scaled tolerance max(1e-9, 1.5e-14 x |q|) in grid steps, and a decimal result built from the tick's decimal places
	/// so grid prices do not drift. The tick is always the instrument's own MinMove / PriceScale (§4.14.2): no asset-class branch and no
	/// tick table here. BigPointValue never enters this class.
	/// </summary>
	public static class TickGrid
	{
		/// <summary>Largest decimal place count tried by <see cref="TickDecimals"/> (§4.14.3 item 4).</summary>
		public const int MaxDecimals = 10;
		/// <summary>|q| above this is an Error and a throw (§4.14.3 item 5).</summary>
		public const double MaxSteps = 1e13;
		const double Eps52 = 2.220446049250313e-16;   // 2^-52, the double epsilon

		sealed class TickInfo
		{
			public readonly double Tick; public readonly int D; public readonly decimal TickDec;
			public TickInfo(double tick, int d) { Tick = tick; D = d; TickDec = d >= 0 ? (decimal)Math.Round(tick, d) : 0m; }
		}

		static volatile TickInfo s_last;   // the last tick used (one per symbol in practice); one immutable object, so a reader never sees a torn pair

		/// <summary>True for a usable tick: finite and &gt; 0.</summary>
		public static bool IsValid(double tick) { return tick > 0 && !double.IsInfinity(tick) && !double.IsNaN(tick); }

		/// <summary>§4.14.3 item 4: the smallest d in 0..10 with |Math.Round(tick, d) - tick| &lt;= 4 x 2^-52 x |tick|, or -1 when there is none
		/// (1/3, 0.1/3, 1/7: the double grid fallback of item 5).</summary>
		public static int TickDecimals(double tick)
		{
			if (!IsValid(tick)) return -1;
			double lim = 4 * Eps52 * Math.Abs(tick);
			for (int d = 0; d <= MaxDecimals; d++)
				if (Math.Abs(Math.Round(tick, d) - tick) <= lim) return d;
			return -1;
		}

		/// <summary>The Error text for an unusable tick (§4.14.2 item 5).</summary>
		public static string InvalidTickText(double tick)
		{
			return "TICK Error: tick " + tick.ToString("R", CultureInfo.InvariantCulture) + " is not a usable tick (NaN, infinite or <= 0); there is no fallback tick: set Min Movement / Price Scale for the symbol";
		}

		/// <summary>The Warning text for a tick with no exact decimal form (§4.14.3 item 5).</summary>
		public static string NonDecimalText(double tick)
		{
			return "TICK Warning: tick " + tick.ToString("R", CultureInfo.InvariantCulture) + " has no exact decimal form within " + MaxDecimals.ToString(CultureInfo.InvariantCulture) + " places; prices use double grid math";
		}

		/// <summary>§4.14.2 item 1: the Warning when the M-INSTR profile tick differs from the MinMove / PriceScale tick (order prices use the latter).</summary>
		public static string ProfileTickText(double profileTick, double tick)
		{
			string t = tick.ToString("R", CultureInfo.InvariantCulture);
			return "TICK Warning: profile tick " + profileTick.ToString("R", CultureInfo.InvariantCulture) + " differs from MinMove / PriceScale tick " + t + "; order prices use " + t;
		}

		/// <summary>§4.14.3 item 6: the startup tick check, run where the tick is resolved. An unusable tick adds the Error line to log and throws
		/// InvalidOperationException; a tick with no decimal form adds the Warning line and returns -1 (double grid math); else returns d.
		/// Also caches d for <see cref="Round"/>.</summary>
		public static int Validate(double tick, IList<string> log)
		{
			if (!IsValid(tick))
			{
				string e = InvalidTickText(tick);
				if (log != null) log.Add(e);
				throw new InvalidOperationException(e);
			}
			TickInfo ti = InfoOf(tick);
			if (ti.D < 0 && log != null) log.Add(NonDecimalText(tick));
			return ti.D;
		}

		/// <summary>The startup CFG / INSTR fields of §4.14.7: " tick(t) tickDp(d)", tickDp(double) for the double fallback.</summary>
		public static string CfgFields(double tick)
		{
			int d = IsValid(tick) ? InfoOf(tick).D : -1;
			return " tick(" + tick.ToString("0.##########", CultureInfo.InvariantCulture) + ") tickDp(" + (d < 0 ? "double" : d.ToString(CultureInfo.InvariantCulture)) + ")";
		}

		static TickInfo InfoOf(double tick)
		{
			TickInfo ti = s_last;
			if (ti != null && ti.Tick == tick) return ti;
			ti = new TickInfo(tick, TickDecimals(tick));
			s_last = ti;
			return ti;
		}

		/// <summary>True when the role rounds up for this side (§4.14.3 table): Stop long down / short up; Target long up / short down;
		/// LimitEntry buy down / sell up; StopEntry buy up / sell down.</summary>
		public static bool RoundsUp(EPriceRole role, bool longSide)
		{
			return role == EPriceRole.Target || role == EPriceRole.StopEntry ? longSide : !longSide;
		}

		/// <summary>§4.14.3: px on the absolute grid of tick, in the role's direction. NaN / infinite px gives NaN (the caller's NaN check applies).
		/// An unusable tick or |q| &gt; 1e13 throws InvalidOperationException whose message is the Error line.</summary>
		public static double Round(EPriceRole role, bool longSide, double px, double tick)
		{
			return Snap(px, tick, RoundsUp(role, longSide));
		}

		/// <summary>px rounded down to the grid (an on-grid price, within the tolerance, stays).</summary>
		public static double Down(double px, double tick) { return Snap(px, tick, false); }

		/// <summary>px rounded up to the grid (an on-grid price, within the tolerance, stays).</summary>
		public static double Up(double px, double tick) { return Snap(px, tick, true); }

		/// <summary>The grid step n of a price (the same n Round uses before it builds the price).</summary>
		public static long Step(double px, double tick, bool up)
		{
			if (!IsValid(tick)) throw new InvalidOperationException(InvalidTickText(tick));
			double q = px / tick;
			if (double.IsNaN(q) || double.IsInfinity(q) || Math.Abs(q) > MaxSteps)
				throw new InvalidOperationException("TICK Error: price " + px.ToString("R", CultureInfo.InvariantCulture) + " is " + q.ToString("R", CultureInfo.InvariantCulture)
					+ " steps of tick " + tick.ToString("R", CultureInfo.InvariantCulture) + ", beyond the " + MaxSteps.ToString("0e0", CultureInfo.InvariantCulture) + " steps a double resolves");
			double tol = Math.Max(1e-9, 1.5e-14 * Math.Abs(q));
			double n0 = Math.Round(q);
			double n = Math.Abs(q - n0) <= tol ? n0 : (up ? Math.Ceiling(q) : Math.Floor(q));
			return (long)n;
		}

		static double Snap(double px, double tick, bool up)
		{
			if (double.IsNaN(px) || double.IsInfinity(px)) return double.NaN;
			long n = Step(px, tick, up);
			TickInfo ti = InfoOf(tick);
			if (ti.D < 0) return n * tick;
			return (double)(n * ti.TickDec);
		}
	}

	/// <summary>One run of the exit state machine. Hosts send orders. This type decides levels, quantities and the one exit reason.</summary>
	public sealed class ExitSession
	{
		public ExitConfig Config = new ExitConfig();
		public readonly List<string> Log = new List<string>();

		/// <summary>Copy the queued lines and clear them so a later bar cannot emit them again.</summary>
		public List<string> DrainLog()
		{
			var copy = new List<string>(Log);
			Log.Clear();
			return copy;
		}

		/// <summary>Map an MC exit order name to the §4.10 reason. Market exits (LX/SX) keep the reason stored when the order was sent.</summary>
		public static string ReasonFromExitOrder(string exitName, string pendingMarket)
		{
			if (string.IsNullOrEmpty(exitName)) return pendingMarket ?? "";
			if (exitName == "Stop Loss") return "STOP";
			if (exitName.EndsWith("LT1", StringComparison.Ordinal) || exitName.EndsWith("ST1", StringComparison.Ordinal)) return "T1";
			if (exitName.EndsWith("LT", StringComparison.Ordinal) || exitName.EndsWith("ST", StringComparison.Ordinal)) return "TARGET";
			if (exitName.EndsWith("LS", StringComparison.Ordinal) || exitName.EndsWith("SS", StringComparison.Ordinal)) return "STOP";
			if (exitName.EndsWith("LF", StringComparison.Ordinal) || exitName.EndsWith("SF", StringComparison.Ordinal)) return "STOP";
			if (exitName.EndsWith("LX", StringComparison.Ordinal) || exitName.EndsWith("SX", StringComparison.Ordinal)) return pendingMarket ?? "";
			return pendingMarket ?? "";
		}

		/// <summary>Reason for the EXIT CLOSE line once MC is flat: the decided reason, unless the order that actually closed the position was a
		/// resting stop or limit of a different kind. A TARGET decided on one bar leaves its limit resting while the stop stays live, so the next
		/// bar's stop fill closed the trade at -1R and EXIT CLOSE still said TARGET (D-10 follow-up, 2024-09-06 PPBLE). Market exits (LX / SX)
		/// and an unknown name keep the decided reason; a STOP / TRAIL-THROUGH decided reason stays when the fill was the stop.</summary>
		public static string ReconcileFillReason(string pendingReason, string exitOrderName)
		{
			if (string.IsNullOrEmpty(pendingReason)) return UnloggedFillReason("", exitOrderName);
			string actual = ReasonFromExitOrder(exitOrderName, "");
			if (string.IsNullOrEmpty(actual) || actual == pendingReason) return pendingReason;
			bool pendingStop = pendingReason == "STOP" || pendingReason == "TRAIL-THROUGH";
			return pendingStop && actual == "STOP" ? pendingReason : actual;
		}

		/// <summary>Reason to log when a resting limit filled before this bar's Manage. Null when a decision was already logged, or the order name does not say.</summary>
		public static string UnloggedFillReason(string pendingReason, string exitOrderName)
		{
			if (!string.IsNullOrEmpty(pendingReason)) return null;
			string reason = ReasonFromExitOrder(exitOrderName, "");
			return string.IsNullOrEmpty(reason) ? null : reason;
		}

		/// <summary>Order to send for a decided exit. A T1 or target limit is included; a gap through the stop is a market exit.</summary>
		public static ExitOrder OrderFor(string reason, bool gapThrough, ExitPosition p, int lots)
		{
			var o = new ExitOrder();
			if (string.IsNullOrEmpty(reason) || p == null || lots < 1) return o;
			if (gapThrough || (reason != "STOP" && reason != "T1" && reason != "TARGET"))
			{
				o.Kind = "market";
				o.Qty = lots;
				return o;
			}
			if (reason == "STOP")
			{
				o.Kind = "stop";
				o.Price = p.Stop;
				o.Qty = lots;
				return o;
			}
			if (reason == "T1" && !double.IsNaN(p.T1Level))
			{
				int q = p.T1Qty > 0 && p.T1Qty < lots ? p.T1Qty : lots;
				if (q > 0) { o.Kind = "t1"; o.Price = p.T1Level; o.Qty = q; }
				return o;
			}
			if (reason == "TARGET" && !double.IsNaN(p.FinalLevel))
			{
				o.Kind = "target";
				o.Price = p.FinalLevel;
				o.Qty = lots;
			}
			return o;
		}

		/// <summary>
		/// Stop to keep working while MC is not flat. Once the fill is known, StopQty is MC's contracts, not the arm code.
		/// The FromAll stop is sent only with the entry. EXIT CLOSE is only when mcLots is 0, and only once.
		/// </summary>
		public struct RemainderBook
		{
			public bool SendFull;
			public bool SendSized;
			public int StopQty;
			public bool LogClose;
			public string CloseReason;
		}

		public static RemainderBook Protection(int mcLots, bool closeLogged, string pendingReason)
		{
			var b = new RemainderBook();
			if (mcLots <= 0)
			{
				if (!closeLogged)
				{
					b.LogClose = true;
					b.CloseReason = pendingReason ?? "";
				}
				return b;
			}
			b.StopQty = mcLots;
			b.SendSized = true;
			return b;
		}

		/// <summary>
		/// While the engine position is open and this bar is not a full exit, the stop covers every contract MC still holds.
		/// The T1 limit stays up for the scale-out until MC's open quantity has fallen to the runner.
		/// </summary>
		public static WorkingExit OrdersAfter(ExitDecision d, ExitPosition p, int mcLots)
		{
			var w = new WorkingExit();
			if (p == null || !p.Open || mcLots < 1 || !string.IsNullOrEmpty(d.Reason)) return w;
			w.Stop = true;
			w.StopQty = mcLots;
			int t1 = 0;
			if (p.T1Filled || d.PartialQty > 0)
			{
				if (mcLots > p.OpenQty)
				{
					int want = d.PartialQty > 0 ? d.PartialQty : p.T1Qty;
					int gap = mcLots - p.OpenQty;
					if (want > 0 && gap > 0) t1 = want < gap ? want : gap;
				}
			}
			else if (d.SendT1 && d.T1Qty > 0) t1 = d.T1Qty < mcLots ? d.T1Qty : mcLots;
			if (t1 > mcLots) t1 = mcLots;
			if (t1 > 0 && !double.IsNaN(p.T1Level)) { w.T1 = true; w.T1Qty = t1; }
			return w;
		}
		public ExitEffective Effective;
		public string Package;
		public int FillBarStops;
		public bool PlanFallbackLogged;
		public string PlanSource = "";
		public bool T1On = true;
		public bool FinalOn;
		public bool BeUsesTrigger;
		public bool BeDisabled;
		public bool TrailUsesTrigger;
		public bool TrailTriggerDisabled;
		public int MappedBars;
		public string MappedTf;
		readonly HashSet<string> _budgetKeys = new HashSet<string>();

		public void Start(ExitMarket mkt)
		{
			Log.Clear();
			_budgetKeys.Clear();
			FillBarStops = 0;
			PlanFallbackLogged = false;
			Effective = ExitEffective.Resolve(Config, Log);
			string bad = InvalidReason(Effective.InitialStop, Config, Config.Embedded);
			if (bad != null)
			{
				Log.Add(Config.Id + " Error: GX INITIAL-STOP invalid(" + bad + ") using AtrMultiple");
				Effective.InitialStop = EInitialStop.AtrMultiple;
			}
			ApplyFeatureGates();
			NoteFallbacks();
			Package = ExitEffective.Hash(Effective, Config);
			bool warn;
			MappedBars = ControlBars(Config, mkt, out MappedTf, out warn);
			Log.Add(Config.Id + " Info: CONTROL-BARS tf(" + (mkt.ResolutionLabel ?? "") + ") mapped(" + MappedTf + ") bars(" + MappedBars.ToString(CultureInfo.InvariantCulture) + ")");
			if (warn)
				Log.Add(Config.Id + " Warning: CONTROL-BARS no listed timeframe at or below " + (mkt.ResolutionLabel ?? "") + ": using ControlExitBarsM1");
			if (Config.SessionExit == ESessionExit.FlatBy && (mkt.DailyOrLonger || mkt.BarKind == EGxBarKind.Day || mkt.BarKind == EGxBarKind.Week || mkt.BarKind == EGxBarKind.Month))
				Log.Add(Config.Id + " Warning: GX SESSION FlatBy ignored on " + (mkt.ResolutionLabel ?? "daily") + " bars: HoldOvernight");
			Log.Add(StartLine(Config, Effective, Package));
			if (!Config.Embedded)
			{
				if (Config.FillBarDisasterStop)
					Log.Add("EXIT Info: GX FILLBAR-PROTECTION mode(DisasterStop) builtin(GenerateStopLoss PerContract) handover(next bar after fill)");
				else
					Log.Add("EXIT Warning: GX FILLBAR-UNPROTECTED the wrapper's stop starts on the bar after the fill (E2); set FillBarDisasterStop = true or embed the engine");
			}
		}

		/// <summary>Coder 2026-11-22 (Analyst #152 recheck: A2-28 never filled T1): Start resolves Effective and the feature gates
		/// (T1On, FinalOn, BreakEven, trail) once per run, so an embedded host that sets GxConfig per trade (TargetMode, BreakEven,
		/// T1ScalePct, ...) kept the first trade's modes for the whole run. exitPlan calls this while flat: it re-resolves from the
		/// current Config and re-applies the gates. Returns true when a mode changed; that change gets one START line.</summary>
		public bool Reconfigure()
		{
			var scratch = new List<string>();
			ExitEffective e = ExitEffective.Resolve(Config, scratch);
			if (InvalidReason(e.InitialStop, Config, Config.Embedded) != null) e.InitialStop = EInitialStop.AtrMultiple;
			string pkg = ExitEffective.Hash(e, Config);
			if (pkg == Package) return false;
			bool t1 = T1On, fin = FinalOn, beT = BeUsesTrigger, beOff = BeDisabled, trT = TrailUsesTrigger;
			ExitEffective was = Effective; bool first = Package == null;
			Effective = e;
			Package = pkg;
			ApplyFeatureGates();
			bool changed = first || t1 != T1On || fin != FinalOn || beT != BeUsesTrigger || beOff != BeDisabled || trT != TrailUsesTrigger
				|| was.TargetMode != e.TargetMode || was.BreakEven != e.BreakEven || was.TrailMode != e.TrailMode || was.SingleLotMode != e.SingleLotMode;
			if (changed) { NoteFallbacks(); Log.Add(StartLine(Config, Effective, Package)); }
			return changed;
		}

		void ApplyFeatureGates()
		{
			T1On = Effective.TargetMode == ETargetMode.ScaleOutThenRunner && Config.T1ScalePct > 0;
			if (T1On && Config.T1Mode != ET1Mode.MidToTarget && !(Config.T1Value > 0))
			{
				Log.Add(Config.Id + " Error: GX T1 value(" + Num(Config.T1Value) + ") <= 0: feature off");
				T1On = false;
			}
			FinalOn = Config.FinalTargetValue > 0 || Effective.TargetMode == ETargetMode.SingleTarget;
			if (Effective.TargetMode == ETargetMode.SingleTarget && !(Config.FinalTargetValue > 0))
			{
				Log.Add(Config.Id + " Error: GX FINAL value(" + Num(Config.FinalTargetValue) + ") <= 0: feature off");
				FinalOn = false;
			}
			else if (Config.FinalTargetValue < 0)
			{
				Log.Add(Config.Id + " Error: GX FINAL value(" + Num(Config.FinalTargetValue) + ") <= 0: feature off");
				FinalOn = false;
			}
			else if (!(Config.FinalTargetValue > 0)) FinalOn = false;
			if (T1On && Config.T1Mode == ET1Mode.MidToTarget && !FinalOn)
			{
				Log.Add(Config.Id + " Error: GX T1 MidToTarget needs a final target (FINAL value " + Num(Config.FinalTargetValue) + "): feature off");
				T1On = false;
			}

			bool beTrigger = Effective.BreakEven == EBreakEven.AtTrigger
				|| (Effective.BreakEven == EBreakEven.AfterT1 && !ScaleOutHasT1());
			BeUsesTrigger = beTrigger && Effective.BreakEven != EBreakEven.Off;
			BeDisabled = Effective.BreakEven == EBreakEven.Off;
			if (BeUsesTrigger && !(Config.BreakEvenValue > 0))
			{
				Log.Add(Config.Id + " Error: GX BE value(" + Num(Config.BreakEvenValue) + ") <= 0: feature off");
				BeUsesTrigger = false;
				BeDisabled = true;
			}
			bool trailTrigger = Effective.TrailStart == ETrailStart.AtTrigger
				|| (Effective.TrailStart == ETrailStart.AfterT1 && !ScaleOutHasT1());
			TrailUsesTrigger = trailTrigger;
			TrailTriggerDisabled = false;
			if (Effective.TrailMode == ETrailMode.None) TrailUsesTrigger = false;
			if (TrailUsesTrigger && !(Config.TrailStartValue > 0))
			{
				Log.Add(Config.Id + " Error: GX TRAIL value(" + Num(Config.TrailStartValue) + ") <= 0: feature off");
				TrailUsesTrigger = false;
				TrailTriggerDisabled = true;
			}
		}

		bool ScaleOutHasT1()
		{
			return Effective.TargetMode == ETargetMode.ScaleOutThenRunner && Config.T1ScalePct > 0
				&& (Config.T1Mode == ET1Mode.MidToTarget ? Config.FinalTargetValue > 0 : Config.T1Value > 0);
		}

		void NoteFallbacks()
		{
			if (Effective.BreakEven == EBreakEven.AfterT1 && !ScaleOutHasT1())
				Log.Add(Config.Id + " Info: GX BE AfterT1 fallback(AtTrigger) unit(" + Effective.BreakEvenUnit + ") value(" + Num(Config.BreakEvenValue) + ")");
			if (Effective.TrailStart == ETrailStart.AfterT1 && Effective.TrailMode != ETrailMode.None && !ScaleOutHasT1())
				Log.Add(Config.Id + " Info: GX TRAIL AfterT1 fallback(AtTrigger) unit(" + Effective.TrailStartUnit + ") value(" + Num(Config.TrailStartValue) + ")");
		}

		public static string StartLine(ExitConfig c, ExitEffective e, string pkg)
		{
			return c.Id + " Info: GX START pkg(" + pkg + ") seed(" + c.ControlSeed.ToString(CultureInfo.InvariantCulture) + ")"
				+ Pair("InitialStop", c.InitialStop, c.InitialStopIdx, e.InitialStop)
				+ Pair("T1Unit", c.T1Unit, c.T1UnitIdx, e.T1Unit)
				+ Pair("FinalTargetUnit", c.FinalTargetUnit, c.FinalTargetUnitIdx, e.FinalTargetUnit)
				+ Pair("BreakEven", c.BreakEven, c.BreakEvenIdx, e.BreakEven)
				+ Pair("BreakEvenUnit", c.BreakEvenUnit, c.BreakEvenUnitIdx, e.BreakEvenUnit)
				+ Pair("TrailMode", c.TrailMode, c.TrailModeIdx, e.TrailMode)
				+ Pair("TrailStart", c.TrailStart, c.TrailStartIdx, e.TrailStart)
				+ Pair("TrailStartUnit", c.TrailStartUnit, c.TrailStartUnitIdx, e.TrailStartUnit)
				+ (c.T1Mode == ET1Mode.Trigger ? "" : " T1Mode(" + c.T1Mode + ")");
		}

		static string Pair(string name, object input, int idx, object eff)
		{
			return " " + name + "(" + input + ") " + name + "Idx(" + idx.ToString(CultureInfo.InvariantCulture) + ") " + name + "Eff(" + eff + ")";
		}

		public static double Widen(double entry, double stop, double floorDistance)
		{
			double use = Math.Max(Math.Abs(entry - stop), floorDistance > 0 ? floorDistance : 0);
			return stop < entry ? entry - use : entry + use;
		}

		public static double FloorDistance(double tick, int floorTicks) { return floorTicks > 0 && tick > 0 ? floorTicks * tick : 0; }

		public static string InvalidReason(EInitialStop mode, ExitConfig c, bool entryProvidedOk)
		{
			if (mode == EInitialStop.FixedTicks && c.StopTicks <= 0) return "FixedTicks StopTicks=" + c.StopTicks.ToString(CultureInfo.InvariantCulture);
			if (mode == EInitialStop.Percent && !(c.StopPct > 0)) return "Percent StopPct=" + Num(c.StopPct);
			if (mode == EInitialStop.SwingExtreme && c.StopSwingBars <= 0) return "SwingExtreme StopSwingBars=" + c.StopSwingBars.ToString(CultureInfo.InvariantCulture);
			if (mode == EInitialStop.EntryProvided && !entryProvidedOk) return "EntryProvided EntryProvided=wrapper";
			return null;
		}

		public static double RawStop(EInitialStop mode, bool longSide, double entry, ExitMarket mkt, ExitConfig c)
		{
			double tick = mkt.Tick;   // rev 1.4 §4.14.2 item 4: the instrument's own tick, no futures fallback (an unusable tick is the startup Error)
			if (mode == EInitialStop.EntryProvided) return mkt.EntryStop;
			if (mode == EInitialStop.FixedTicks) return longSide ? entry - c.StopTicks * tick : entry + c.StopTicks * tick;
			if (mode == EInitialStop.SignalBarExtreme) return longSide ? mkt.SignalLow - tick : mkt.SignalHigh + tick;
			if (mode == EInitialStop.SwingExtreme) return longSide ? mkt.SwingLow - tick : mkt.SwingHigh + tick;
			if (mode == EInitialStop.Percent) return longSide ? entry * (1.0 - c.StopPct) : entry * (1.0 + c.StopPct);
			return longSide ? entry - c.StopAtrMult * mkt.AtrStop : entry + c.StopAtrMult * mkt.AtrStop;
		}

		public double InitialStop(bool longSide, double entry, ExitMarket mkt)
		{
			return GridStop(Effective.InitialStop, longSide, entry, mkt, Config);
		}

		/// <summary>Rev 1.4 §4.14.5: RawStop rounded with the Stop role (away from the entry), widened to the cost floor (Widen stays a pure
		/// distance function), then rounded again, on the absolute grid of mkt.Tick. Every EInitialStop mode, Percent and EntryProvided included.</summary>
		public static double GridStop(EInitialStop mode, bool longSide, double entry, ExitMarket mkt, ExitConfig c)
		{
			double raw = TickGrid.Round(EPriceRole.Stop, longSide, RawStop(mode, longSide, entry, mkt, c), mkt.Tick);
			return TickGrid.Round(EPriceRole.Stop, longSide, Widen(entry, raw, FloorDistance(mkt.Tick, mkt.FloorTicks)), mkt.Tick);
		}

		/// <summary>§4.12 price distance from a flat bar's close. Level modes use the larger of the two sides. Never below the cost floor.</summary>
		public double DisasterDistance(double close, ExitMarket mkt)
		{
			EInitialStop mode = Effective.InitialStop;
			if (InvalidReason(mode, Config, false) != null) mode = EInitialStop.AtrMultiple;
			double floor = FloorDistance(mkt.Tick, mkt.FloorTicks);
			double dist;
			if (mode == EInitialStop.SignalBarExtreme || mode == EInitialStop.SwingExtreme)
			{
				double lo = RawStop(mode, true, close, mkt, Config);
				double hi = RawStop(mode, false, close, mkt, Config);
				dist = Math.Max(Math.Abs(close - lo), Math.Abs(hi - close));
			}
			else
			{
				double stop = RawStop(mode, true, close, mkt, Config);
				dist = Math.Abs(close - stop);
			}
			if (dist < floor) dist = floor;
			return dist;
		}

		public double DisasterDollars(double close, ExitMarket mkt)
		{
			return DisasterDistance(close, mkt) * (mkt.Bpv > 0 ? mkt.Bpv : 0);
		}

		public bool DisasterThisBar(ExitPosition p, bool flat, double close, ExitMarket mkt)
		{
			if (Config.Embedded || !Config.FillBarDisasterStop) { p.DisasterCalling = false; return false; }
			if (!flat) { p.DisasterCalling = false; return false; }
			p.DisasterDistance = DisasterDistance(close, mkt);
			p.DisasterCalling = true;
			return true;
		}

		/// <summary>The live stop rebuilt from the fill (fill -/+ the planned distance), rounded with the Stop role (rev 1.4 §4.14.5).</summary>
		public static double HandoverStop(bool longSide, double fill, double priorDisasterDistance, double tick)
		{
			return TickGrid.Round(EPriceRole.Stop, longSide, longSide ? fill - priorDisasterDistance : fill + priorDisasterDistance, tick);
		}

		public bool NoteFillBarStop(bool prevFlat, bool nowFlat, double prevNet, double nowNet, int bar)
		{
			if (!(prevFlat && nowFlat) || nowNet == prevNet) return false;
			FillBarStops++;
			Log.Add("EXIT Info: GX FILLBAR-STOP bar(" + bar.ToString(CultureInfo.InvariantCulture) + ") netChange($" + (nowNet - prevNet).ToString("0.00", CultureInfo.InvariantCulture) + ") - closed on its fill bar by the built-in disaster stop, not seen by the wrapper");
			return true;
		}

		/// <summary>GX spec rev 1.4 §4.14.5 / §4.14.8 item 3 (Phase 3): a target level rounded away from the entry on the absolute tick grid,
		/// TickGrid.Round(Target, ..) with the side taken from where the level lies (above the entry = long, up; below = short, down). No longer
		/// anchored at the entry: an off-grid entry no longer shifts the grid. A NaN entry or level gives NaN; an unusable tick throws (TickGrid, no fallback).</summary>
		public static double RoundAway(double entry, double level, double tick)
		{
			if (double.IsNaN(level) || double.IsNaN(entry)) return double.NaN;
			return TickGrid.Round(EPriceRole.Target, level >= entry, level, tick);
		}

		public static double TriggerDistance(ETriggerUnit unit, double value, double entry, double initialRPrice, double tick, double bpv, out string error)
		{
			error = null;
			if (!(value > 0)) { error = "value<=0"; return double.NaN; }
			double d;
			if (unit == ETriggerUnit.RMultiple) d = value * initialRPrice;
			else if (unit == ETriggerUnit.PercentOfEntry) d = Math.Abs(entry) * value;   // value is a fraction of the entry price (0.01 = 1%)
			else if (unit == ETriggerUnit.Ticks) d = value * tick;
			else if (unit == ETriggerUnit.Points) d = value;
			else d = bpv > 0 ? value / bpv : double.NaN;
			if (double.IsNaN(d) || d <= 0) { error = "value<=0"; return double.NaN; }
			return d;
		}

		/// <summary>Rev 1.4 §4.14.5: the level on the absolute grid, Target role (away from the entry; replaces the entry-anchored RoundAway here).</summary>
		public static double TriggerLevel(bool longSide, double entry, double distance, double tick)
		{
			double raw = longSide ? entry + distance : entry - distance;
			return TickGrid.Round(EPriceRole.Target, longSide, raw, tick);
		}

		public static int T1Qty(int q, double scalePct, ESingleLotMode single, ETargetMode mode)
		{
			if (q <= 0 || mode == ETargetMode.None) return 0;
			if (mode == ETargetMode.SingleTarget) return q;
			if (scalePct <= 0) return 0;
			if (q == 1) return single == ESingleLotMode.ExitAtT1 ? 1 : 0;
			if (scalePct >= 1) return q;
			int raw = (int)Math.Floor(q * scalePct);
			if (raw < 1) raw = 1;
			if (raw > q - 1) raw = q - 1;
			return raw;
		}

		/// <summary>T1-SKIPPED: the actual fill is at or beyond the planned T1 (long: fill ≥ t1; short: fill ≤ t1).</summary>
		public static bool SkipT1(bool longSide, double fill, double t1Level)
		{
			if (double.IsNaN(t1Level)) return false;
			return longSide ? fill >= t1Level : fill <= t1Level;
		}

		/// <summary>SR-10 MidToTarget: the T1 price from the planned entry and the final target level, or NaN (T1 off for the trade).</summary>
		public double MidT1Level(bool longSide, double plannedEntry, double finalLevel, double tick)
		{
			double d = _ExitEngine.MidT1Points(longSide, plannedEntry, finalLevel, tick);
			if (double.IsNaN(d)) return double.NaN;
			return TriggerLevel(longSide, plannedEntry, d, tick);
		}

		public double PlanTrigger(bool longSide, ETriggerUnit unit, double value, double anchor, double initialRPrice, double tick, double bpv, out string error)
		{
			double d = TriggerDistance(unit, value, anchor, initialRPrice, tick, bpv, out error);
			if (double.IsNaN(d)) return double.NaN;
			return TriggerLevel(longSide, anchor, d, tick);
		}

		public void Open(ExitPosition p, bool longSide, double plannedEntry, double fill, double initialStop, int qty, double tick, double bpv, double equity, string orderName, DateTime fillTime, int tradeIndex)
		{
			Open(p, longSide, plannedEntry, initialStop, fill, initialStop, qty, tick, bpv, equity, orderName, fillTime, tradeIndex);
		}

		/// <summary>plannedStop is the planned widened stop. T1 and the final target use |plannedEntry − plannedStop|. The live stop and BE/trail R use the fill and initialStop.</summary>
		public void Open(ExitPosition p, bool longSide, double plannedEntry, double plannedStop, double fill, double initialStop, int qty, double tick, double bpv, double equity, string orderName, DateTime fillTime, int tradeIndex)
		{
			p.Open = true; p.Long = longSide; p.PlannedEntry = plannedEntry; p.PlannedStop = plannedStop; p.Fill = fill;
			p.Stop = initialStop; p.InitialStop = initialStop; p.Qty = qty; p.OpenQty = qty;
			p.FillTime = fillTime; p.EntryOrder = orderName ?? ""; p.ClosedBars = 0; p.TradeIndex = tradeIndex;
			p.Extreme = longSide ? fill : fill; p.ExtremeSet = true; p.EquityAtEntry = equity;
			p.DisasterCalling = false; p.BeDone = false; p.T1Filled = false; p.TrailOn = false; p.T1Skipped = false; p.FinalSkipped = false;
			p.GapThroughStop = longSide ? fill <= initialStop : fill >= initialStop;
			p.TrailThroughNext = false; p.AddCount = 0; p.RealizedDollars = 0; p.SegmentRealized = 0; p.ClosedSegmentR = 0;
			p.MaeTradeDollars = 0; p.MaeOpenDollars = 0; p.RiskFlag = ""; p.FlatNote = null; p.HoldNote = null;
			p.Lots.Clear(); p.Lots.Add(new ExitLot { Fill = fill, Qty = qty });
			p.SegmentQty = qty;
			p.PlannedRPrice = Math.Abs(plannedEntry - plannedStop);
			p.InitialRPrice = Math.Abs(fill - initialStop);
			p.InitialRDollars = p.InitialRPrice * bpv * qty;
			p.SegmentOneR = p.InitialRDollars;
			p.PeakRiskDollars = p.InitialRDollars;
			p.ControlN = MappedBars;
			p.RandomHold = Config.ExitControl == EExitControl.RandomBars ? RandomHold(Config.ControlSeed, MappedBars, tradeIndex) : MappedBars;
			string err;
			p.T1Level = double.NaN; p.T1Qty = 0;
			if (T1On)
			{
				p.T1Level = Config.T1Mode == ET1Mode.MidToTarget
					? MidT1Level(longSide, plannedEntry, PlanTrigger(longSide, Effective.FinalTargetUnit, Config.FinalTargetValue, plannedEntry, p.PlannedRPrice, tick, bpv, out err), tick)
					: PlanTrigger(longSide, Effective.T1Unit, Config.T1Value, plannedEntry, p.PlannedRPrice, tick, bpv, out err);
				if (Config.T1Mode == ET1Mode.MidToTarget && double.IsNaN(p.T1Level))
					Log.Add(Config.Id + " Info: GX T1 MidToTarget off: final target under 2 ticks from the planned entry");
				if (!double.IsNaN(p.T1Level) && SkipT1(longSide, fill, p.T1Level))
				{
					p.T1Skipped = true; p.TrailOn = true; p.T1Qty = 0;
					Log.Add(T1SkippedLine(longSide, fill, p.T1Level, tick, qty));
				}
				else if (!double.IsNaN(p.T1Level) || Config.T1Mode != ET1Mode.MidToTarget) p.T1Qty = T1Qty(qty, Config.T1ScalePct, Effective.SingleLotMode, Effective.TargetMode);
			}
			p.FinalLevel = double.NaN;
			if (FinalOn)
			{
				p.FinalLevel = PlanTrigger(longSide, Effective.FinalTargetUnit, Config.FinalTargetValue, plannedEntry, p.PlannedRPrice, tick, bpv, out err);
				if (Effective.TargetMode == ETargetMode.SingleTarget && !double.IsNaN(p.FinalLevel) && SkipT1(longSide, fill, p.FinalLevel))
				{
					p.FinalSkipped = true; p.T1Skipped = true; p.TrailOn = true;
					Log.Add(T1SkippedLine(longSide, fill, p.FinalLevel, tick, qty));
				}
			}
			if (Effective.TrailStart == ETrailStart.Immediately && Effective.TrailMode != ETrailMode.None) p.TrailOn = true;
			WarnOverBudget(p, bpv);
		}

		/// <summary>Wrapper plan keys. Valid ⇒ source plan. Otherwise source fill, and the Info line once per run.</summary>
		public bool NotePlan(bool longSide, bool hasEntry, bool hasStop, double entry, double stop, int writtenBar, int fillBar, out double planEntry, out double planStop)
		{
			if (_ExitEngine.PlanKeysValid(longSide, hasEntry, hasStop, entry, stop, writtenBar, fillBar))
			{
				planEntry = entry; planStop = stop; PlanSource = "plan";
				return true;
			}
			planEntry = double.NaN; planStop = double.NaN; PlanSource = "fill";
			if (!PlanFallbackLogged)
			{
				PlanFallbackLogged = true;
				Log.Add(_ExitEngine.PlanFillInfo);
			}
			return false;
		}

		public string BudgetKey(ExitPosition p)
		{
			return Config.Id + "|" + p.FillTime.ToString("o", CultureInfo.InvariantCulture) + "|" + (p.EntryOrder ?? "");
		}

		public bool WarnOverBudget(ExitPosition p, double bpv)
		{
			double risk = Math.Abs(p.Fill - p.InitialStop) * bpv * Math.Abs(p.Qty);
			if (!(risk > 0.01 * p.EquityAtEntry)) return false;
			if (!_budgetKeys.Add(BudgetKey(p))) return false;
			p.RiskFlag = "OVER-BUDGET";
			string line = "GX RISK-OVER-BUDGET " + Config.Id + " side=" + (p.Long ? "long" : "short") + " qty=" + p.Qty.ToString(CultureInfo.InvariantCulture)
				+ " fill=" + Px(p.Fill) + " stop=" + Px(p.InitialStop) + " risk=$" + Money(risk)
				+ " budget=$" + Money(0.01 * p.EquityAtEntry) + " (1% of equity $" + Money(p.EquityAtEntry) + ") - position kept and managed normally";
			Log.Add((Config.InPortfolio ? "PORT Warning: " : "EXIT Warning: ") + line);
			return true;
		}

		public string T1SkippedLine(bool longSide, double fill, double t1, double tick, int qty)
		{
			double past = tick > 0 ? Math.Abs(fill - t1) / tick : 0;
			return Config.Id + " Info: T1-SKIPPED side(" + (longSide ? "+1" : "-1") + ") fill(" + Px(fill) + ") t1(" + Px(t1) + ") past(" + past.ToString("0", CultureInfo.InvariantCulture) + ") qty(" + qty.ToString(CultureInfo.InvariantCulture) + ") action(trail-all)";
		}

		/// <summary>Apply a caller-supplied T1 price. This is the §9 one-argument check.</summary>
		public bool ApplySuppliedT1(ExitPosition p, double t1Level, double tick)
		{
			p.T1Level = t1Level;
			if (!SkipT1(p.Long, p.Fill, t1Level)) return false;
			p.T1Skipped = true; p.T1Qty = 0; p.TrailOn = true;
			Log.Add(T1SkippedLine(p.Long, p.Fill, t1Level, tick, p.Qty));
			return true;
		}

		public static string Precedence(bool forceClose, bool stop, bool target, bool news, bool session, bool roll, bool invalidate, bool time, bool control, string targetReason)
		{
			if (forceClose) return "FLAT-BY-MM";
			if (stop) return "STOP";
			if (target) return string.IsNullOrEmpty(targetReason) ? "T1" : targetReason;
			if (news) return "NEWS";
			if (session) return "FLATBY";
			if (roll) return "ROLL";
			if (invalidate) return "INVALIDATE";
			if (time) return "TIME";
			if (control) return "CONTROL";
			return null;
		}

		public static int ControlBars(ExitConfig c, ExitMarket mkt, out string mapped, out bool warn)
		{
			warn = false;
			mapped = "M1";
			if (mkt.BarKind == EGxBarKind.Second || mkt.BarKind == EGxBarKind.Tick || mkt.BarKind == EGxBarKind.Range)
			{
				warn = true; mapped = "M1"; return c.ControlExitBarsM1;
			}
			if (mkt.BarKind == EGxBarKind.Week || mkt.BarKind == EGxBarKind.Month) { mapped = "D1"; return c.ControlExitBarsD1; }
			if (mkt.BarKind == EGxBarKind.Day || mkt.DailyOrLonger) { mapped = "D1"; return c.ControlExitBarsD1; }
			int s = mkt.BarMinutes;
			if (s < 5) { mapped = "M1"; return c.ControlExitBarsM1; }
			if (s < 15) { mapped = "M5"; return c.ControlExitBarsM5; }
			if (s < 60) { mapped = "M15"; return c.ControlExitBarsM15; }
			if (s < 1440) { mapped = "H1"; return c.ControlExitBarsH1; }
			mapped = "D1"; return c.ControlExitBarsD1;
		}

		public static int RandomHold(int seed, int n, int tradeIndex)
		{
			if (n <= 1) return n <= 0 ? 0 : 1;
			uint s = unchecked((uint)seed);
			for (int i = 0; i <= tradeIndex; i++) s = unchecked(s * 1664525u + 1013904223u);
			return (int)(s % (uint)n) + 1;
		}

		public static int Hhmm(DateTime t) { return t.Hour * 100 + t.Minute; }

		/// <summary>
		/// Chart bar time into the instrument exchange zone. Same rule as _CustomSignal.ToZone and InstrumentSessions:
		/// identity when the zones match, a spring-forward gap moves forward one hour, then TimeZoneInfo.ConvertTime.
		/// </summary>
		public static DateTime ToExchangeClock(DateTime barTime, TimeZoneInfo barZone, TimeZoneInfo exchangeZone)
		{
			if (barZone == null || exchangeZone == null) return barTime;
			if (barTime.Kind == DateTimeKind.Utc) return TimeZoneInfo.ConvertTimeFromUtc(barTime, exchangeZone);
			DateTime t = DateTime.SpecifyKind(barTime, DateTimeKind.Unspecified);
			if (barZone.Id == exchangeZone.Id) return t;
			if (barZone.IsInvalidTime(t)) t = t.AddHours(1);
			return TimeZoneInfo.ConvertTime(t, barZone, exchangeZone);
		}

		/// <summary>An ET clock time on an ET date, expressed as HHMM in the exchange zone. Used for an early-close cutoff stored as ET.</summary>
		public static int ExchangeHhmm(DateTime etDate, int etHhmm, TimeZoneInfo eastern, TimeZoneInfo exchangeZone)
		{
			DateTime wall = CutoffOn(etDate, etHhmm);
			if (wall == DateTime.MaxValue || eastern == null || exchangeZone == null) return etHhmm;
			DateTime x = ToExchangeClock(wall, eastern, exchangeZone);
			return x.Hour * 100 + x.Minute;
		}

		/// <summary>Short journal label for an exchange zone: CT, ET, or the zone id.</summary>
		public static string ZoneLabel(TimeZoneInfo z)
		{
			if (z == null) return "exchange time";
			string id = z.Id ?? "";
			if (id == "Central Standard Time" || id == "America/Chicago") return "CT";
			if (id == "Eastern Standard Time" || id == "America/New_York") return "ET";
			return id;
		}

		public static bool TryClock(int hhmm, out int hour, out int minute)
		{
			hour = hhmm / 100;
			minute = hhmm % 100;
			if (hhmm < 0 || hour > 23 || minute > 59) { hour = 0; minute = 0; return false; }
			return true;
		}

		/// <summary>The first FlatByHHMM strictly after the entry. An entry at the cutoff itself waits until the next one.</summary>
		public static DateTime FlatByDeadline(DateTime entry, int flatByHHMM)
		{
			int hour, minute;
			if (entry == DateTime.MinValue || !TryClock(flatByHHMM, out hour, out minute)) return DateTime.MaxValue;
			var same = new DateTime(entry.Year, entry.Month, entry.Day, hour, minute, 0);
			if (same > entry) return same;
			return same.AddDays(1);
		}

		/// <summary>Coder 2026-11-22 (Analyst Set3: GX-00 fills stamped exactly 14:55:00 CT, and 12:10 CT on an early close): an entry
		/// order sent at a bar's close fills on the NEXT bar, which MultiCharts stamps with that bar's close time. So an entry is
		/// blocked when the next bar (barClose + barInterval) is at or after the cutoff, not only when this bar is. barInterval is the
		/// chart bar size (zero for non-time bars, which falls back to barClose >= cutoff).</summary>
		public static bool EntryBlocked(DateTime barClose, TimeSpan barInterval, DateTime cutoff)
		{
			if (barInterval < TimeSpan.Zero || barInterval > TimeSpan.FromDays(1)) barInterval = TimeSpan.Zero;
			return barClose + barInterval >= cutoff;
		}

		public static DateTime CutoffOn(DateTime day, int hhmm)
		{
			int hour, minute;
			if (!TryClock(hhmm, out hour, out minute)) return DateTime.MaxValue;
			return new DateTime(day.Year, day.Month, day.Day, hour, minute, 0);
		}

		/// <summary>One exchange-zone trading date from the market's holiday calendar. Closed = no session that date. EndHhmm is the
		/// early session end (the earlier of the holiday halt and the early RTH close) in the exchange zone, or -1 on a regular day.
		/// Reason names the day for the journal, e.g. "Good Friday (abbreviated), session ends 08:15 CT".</summary>
		public struct FlatDay
		{
			public bool Closed;
			public int EndHhmm;
			public string Reason;
			public static FlatDay Regular { get { return new FlatDay { EndHhmm = -1 }; } }
		}

		public struct FlatCutoff
		{
			public DateTime At;
			/// <summary>Null on a regular cutoff. Otherwise the FlatDay.Reason of the early day that moved it.</summary>
			public string EarlyReason;
		}

		/// <summary>The flat-by cutoff on one trading date: the earlier of flatByHHMM and that date's early end minus 5 minutes.
		/// An explicit FlatByHHMM override is the flatByHHMM here, so the earlier of the override and the early close wins.</summary>
		public static FlatCutoff CutoffFor(DateTime day, int flatByHHMM, FlatDay info)
		{
			var c = new FlatCutoff { At = CutoffOn(day, flatByHHMM) };
			if (info.EndHhmm < 0) return c;
			int early = FlatByFromSessionEnd(info.EndHhmm);
			int hour, minute;
			if (!TryClock(early, out hour, out minute)) return c;
			DateTime at = CutoffOn(day, early);
			if (at < c.At) { c.At = at; c.EarlyReason = string.IsNullOrEmpty(info.Reason) ? "early close" : info.Reason; }
			return c;
		}

		/// <summary>Date-aware FlatByDeadline (owner 2026-11-22: "Yes, fix GX for early closes"). The first cutoff strictly after the
		/// entry, walking exchange-zone dates from the entry date: Saturdays, Sundays and calendar-closed dates have no cutoff, and each
		/// open date's cutoff is CutoffFor. An entry at or after a date's cutoff waits for the next open date's cutoff (the 2026-11-12
		/// rule). The exit then fires on the first bar at or after that time, which on a short session can be the next session's first
		/// bar. A null calendar is the old one-clock FlatByDeadline.</summary>
		public static FlatCutoff FlatByCutoff(DateTime entry, int flatByHHMM, Func<DateTime, FlatDay> calendar)
		{
			var none = new FlatCutoff { At = DateTime.MaxValue };
			int hour, minute;
			if (entry == DateTime.MinValue || !TryClock(flatByHHMM, out hour, out minute)) return none;
			if (calendar == null) return new FlatCutoff { At = FlatByDeadline(entry, flatByHHMM) };
			for (int i = 0; i < 15; i++)
			{
				DateTime day = entry.Date.AddDays(i);
				if (day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday) continue;
				FlatDay info = calendar(day);
				if (info.Closed) continue;
				FlatCutoff c = CutoffFor(day, flatByHHMM, info);
				if (c.At > entry) return c;
			}
			return new FlatCutoff { At = FlatByDeadline(entry, flatByHHMM) };
		}

		/// <summary>T-SR1 SR-9: the reason text _CustomSignal.flatByDue returns, matching EXIT CLOSE's flat-by wording.
		/// Regular cutoff: "FLATBY". Early close / holiday halt: "flat-by early close: " plus the same EarlyReason EXIT CLOSE appends as FlatNote.</summary>
		public static string FlatByDueReason(FlatCutoff c)
		{
			if (!string.IsNullOrEmpty(c.EarlyReason)) return "flat-by early close: " + c.EarlyReason;
			return "FLATBY";
		}

		/// <summary>Five minutes before a regular-session end. The carry-over rule stays in FlatByDeadline.</summary>
		public static int FlatByFromSessionEnd(int endHhmm) { return MinusMinutes(endHhmm, 5); }

		public struct FlatByChoice
		{
			public bool Resolved;
			public int Hhmm;
			public string Source;
		}

		/// <summary>Rate-limit for the GX FLATBY resolved(...) Info line. Emit on the first resolution of a
		/// strategy instance, and again only when the resolved clock, zone or source changes (for example a
		/// date-aware cutoff change). gxConfigure resets the resolved clock so a new entry can re-resolve, but
		/// this state is not cleared then, so an unchanged line is not repeated.</summary>
		public struct FlatByResolvedLog
		{
			public bool Logged;
			public int Hhmm;
			public string Tz;
			public string Source;

			public bool ShouldLog(int hhmm, string tz, string source)
			{
				if (Logged
					&& Hhmm == hhmm
					&& string.Equals(Tz, tz, StringComparison.Ordinal)
					&& string.Equals(Source, source, StringComparison.Ordinal))
					return false;
				Logged = true;
				Hhmm = hhmm;
				Tz = tz;
				Source = source;
				return true;
			}
		}

		/// <summary>dataReady is false in Create, StartCalc and any call before the first bar has sessions.
		/// That call stays unresolved and does not fall back to 15:55. kind is rth or sessions once a regular end is known (SR-7: the CL / GC / ZN / 6E pit hours are M-INSTR RthRows now, so they come as rth).</summary>
		public static FlatByChoice ChooseFlatBy(int requested, bool dataReady, string kind, int endHhmm)
		{
			var c = new FlatByChoice();
			if (!dataReady)
			{
				c.Resolved = false;
				c.Hhmm = requested;
				c.Source = "pending";
				return c;
			}
			c.Resolved = true;
			if (requested >= 0 && requested <= 2359)
			{
				c.Hhmm = requested;
				c.Source = "explicit";
				return c;
			}
			int hour, minute;
			if ((kind == "rth" || kind == "sessions") && TryClock(endHhmm, out hour, out minute))
			{
				c.Hhmm = FlatByFromSessionEnd(endHhmm);
				c.Source = kind;
				return c;
			}
			c.Hhmm = 1555;
			c.Source = "fallback";
			return c;
		}

		public static int MinusMinutes(int hhmm, int minutes)
		{
			int total = (hhmm / 100) * 60 + (hhmm % 100) - minutes;
			if (total < 0) total = 0;
			return (total / 60) * 100 + (total % 60);
		}

		public static bool NewsWindow(double minutesTo, int newsMinutes, int barMinutes)
		{
			if (newsMinutes <= 0 || double.IsNaN(minutesTo)) return false;
			return minutesTo > 0 && minutesTo < newsMinutes + barMinutes;
		}

		/// <summary>True when the NEXT time bar (the bar this bar's exit order fills on) closes strictly after the cutoff, so this is the last bar
		/// that can flatten before it. Only for intraday time bars (0 &lt; BarMinutes &lt; 1440).</summary>
		public static bool NextBarEndsAfter(ExitBar bar, DateTime cutoff)
		{
			if (bar.BarMinutes <= 0 || bar.BarMinutes >= 1440 || cutoff == DateTime.MaxValue) return false;
			return bar.TimeEt.AddMinutes(bar.BarMinutes) > cutoff;
		}

		public bool SessionFlatten(ExitPosition p, ExitBar bar)
		{
			if (Config.SessionExit != ESessionExit.FlatBy) return false;
			if (bar.HolidayClosed) return false;
			if (MappedTf == "D1") return false;
			if (p == null || p.FillTime == DateTime.MinValue) return false;
			// Owner 2026-11-12 15:28 ET, clock amended 2026-11-15: FillTime and TimeEt are already in the
			// instrument's exchange zone. FlatByHHMM and RthCloseHHMM are clocks in that same zone.
			// Owner 2026-11-22: the cutoff is per trading date (FlatCalendar): the earliest of the regular flat-by, that date's
			// holiday halt and its early close, each minus 5 minutes.
			FlatCutoff cut = FlatByCutoff(p.FillTime, Config.FlatByHHMM, FlatCalendar);
			DateTime deadline = cut.At;
			string why = cut.EarlyReason;
			if (bar.EarlyClose && bar.RthCloseHHMM > 0)
			{
				DateTime earlyAt = CutoffOn(bar.TimeEt.Date, MinusMinutes(bar.RthCloseHHMM, 5));
				if (earlyAt > p.FillTime && earlyAt < deadline) { deadline = earlyAt; why = "early close"; }
			}
			// D-10 follow-up (Analyst native check, 10-min POC pullback): the exit order is sent at this bar's close and fills on the next bar's
			// open, so the exit must go on the last bar that closes at or before the cutoff. Waiting for the first bar that closes at or after it
			// sent the order one bar late whenever the cutoff fell inside a bar (14:55 on 10-min bars: 14:50 holds, 15:00 is the last bar of the
			// session and fills after the close). Bars that end exactly on the cutoff (5-min at 14:55) behave as before. Intraday time bars only:
			// BarMinutes is 0 for non-time bars (no look-ahead) and a daily or longer bar never gets here (MappedTf D1).
			bool hit = bar.TimeEt >= deadline || NextBarEndsAfter(bar, deadline);
			p.FlatNote = hit ? why : null;
			return hit;
		}

		/// <summary>The exchange-zone holiday calendar for date-aware flat-by. Null keeps one FlatByHHMM for every date. The host sets
		/// it from the instrument profile (InstrumentFlatCalendar). Off-MC tests set it directly.</summary>
		public Func<DateTime, FlatDay> FlatCalendar;

		/// <summary>Exchange time to its trading date. Null is the calendar date. The host sets the CME Globex rule (RolloverTradingDate at
		/// 17:00 CT) for CME calendars, so an evening bar belongs to the next trading date.</summary>
		public Func<DateTime, DateTime> TradingDate;

		/// <summary>The trading date of exchange time t when a new session opens at rolloverHhmm (exchange clock): at or after it the
		/// time belongs to the next date. Saturday and Sunday roll to Monday (the Sunday-evening Globex open). rolloverHhmm &lt; 0 = none.</summary>
		public static DateTime RolloverTradingDate(DateTime t, int rolloverHhmm)
		{
			DateTime d = t.Date;
			if (rolloverHhmm >= 0 && Hhmm(t) >= rolloverHhmm) d = d.AddDays(1);
			while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1);
			return d;
		}

		public struct HoldCutoff
		{
			public DateTime At;
			/// <summary>The entry session's trading date and the Nth trading date after it, whose cutoff is At.</summary>
			public DateTime EntrySession, Session;
			public string EarlyReason;
		}

		/// <summary>Owner 2026-11-22 11:53 CT, about MaxHoldDays: "I mean hold till next session close". MaxHoldDays N counts trading
		/// sessions: the exit is due at the flat-by cutoff (CutoffFor: session end minus 5, early-close and halt aware) of the Nth open
		/// trading date after the entry session. The entry session is tradingDate(entry) (an evening Globex entry belongs to the next
		/// date, so N = 1 is the date after that). Weekends and calendar-closed dates are not sessions.</summary>
		public static HoldCutoff HoldDeadline(DateTime entry, int sessions, int flatByHHMM, Func<DateTime, FlatDay> calendar, Func<DateTime, DateTime> tradingDate)
		{
			var r = new HoldCutoff { At = DateTime.MaxValue };
			int hour, minute;
			if (entry == DateTime.MinValue || sessions < 1 || !TryClock(flatByHHMM, out hour, out minute)) return r;
			DateTime start = tradingDate != null ? tradingDate(entry).Date : entry.Date;
			r.EntrySession = start;
			int count = 0;
			for (int i = 1; i <= sessions * 3 + 15; i++)
			{
				DateTime d = start.AddDays(i);
				if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
				FlatDay info = calendar != null ? calendar(d) : FlatDay.Regular;
				if (info.Closed) continue;
				if (++count < sessions) continue;
				FlatCutoff c = CutoffFor(d, flatByHHMM, info);
				r.At = c.At; r.Session = d; r.EarlyReason = c.EarlyReason;
				return r;
			}
			return r;
		}

		public bool TimeHit(ExitPosition p, DateTime barEt)
		{
			if (Config.TimeStopBars > 0 && p.ClosedBars >= Config.TimeStopBars) return true;
			if (Config.TimeStopMinutes > 0 && p.FillTime != DateTime.MinValue)
			{
				double mins = (barEt - p.FillTime).TotalMinutes;
				if (mins >= Config.TimeStopMinutes) return true;
			}
			if (Config.MaxHoldDays > 0 && p.FillTime != DateTime.MinValue)
			{
				int n = Config.MaxHoldDays;
				string unit = n == 1 ? " session" : " sessions";
				if (MappedTf == "D1")
				{
					// Daily or longer: N bars of the chart, the fill bar counted (the same count as TimeStopBars).
					if (p.ClosedBars < n) return false;
					p.HoldNote = n.ToString(CultureInfo.InvariantCulture) + (n == 1 ? " bar" : " bars");
					return true;
				}
				int hour, minute;
				if (!TryClock(Config.FlatByHHMM, out hour, out minute))
					return (barEt.Date - p.FillTime.Date).TotalDays >= n;   // no resolved cutoff yet: the old calendar-day count
				HoldCutoff h = HoldDeadline(p.FillTime, n, Config.FlatByHHMM, FlatCalendar, TradingDate);
				if (barEt < h.At) return false;
				p.HoldNote = n.ToString(CultureInfo.InvariantCulture) + unit + " after " + h.EntrySession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
					+ ", cutoff " + h.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
					+ (h.EarlyReason != null ? " (" + h.EarlyReason + ")" : "");
				return true;
			}
			return false;
		}

		public bool ControlHit(ExitPosition p)
		{
			if (Config.ExitControl == EExitControl.None || p.ControlN <= 0) return false;
			int n = Config.ExitControl == EExitControl.RandomBars ? p.RandomHold : p.ControlN;
			return n > 0 && p.ClosedBars >= n;
		}

		public static double Tighten(bool longSide, double oldStop, double candidate, double close, double tick, out bool through)
		{
			through = false;
			if (longSide)
			{
				if (candidate >= close) { through = true; return oldStop; }
				double capped = Math.Min(candidate, close - tick);
				return Math.Max(oldStop, capped);
			}
			if (candidate <= close) { through = true; return oldStop; }
			double cappedS = Math.Max(candidate, close + tick);
			return Math.Min(oldStop, cappedS);
		}

		/// <summary>The BE level (fill +/- offset ticks) rounded with the Stop role (rev 1.4 §4.14.5): at offset 0 an off-grid fill rounds away from the entry.</summary>
		public static double BreakEvenStop(bool longSide, double entry, int offsetTicks, double tick)
		{
			return TickGrid.Round(EPriceRole.Stop, longSide, longSide ? entry + offsetTicks * tick : entry - offsetTicks * tick, tick);
		}

		/// <summary>The trail candidate of the mode, rounded with the Stop role before Tighten (rev 1.4 §4.14.5).</summary>
		public double TrailCandidate(ExitPosition p, ExitBar bar)
		{
			double raw = RawTrailCandidate(p, bar);
			return double.IsInfinity(raw) ? raw : TickGrid.Round(EPriceRole.Stop, p.Long, raw, bar.Tick);   // -/+ infinity = no level yet (host trail levels): kept, Tighten ignores it
		}

		double RawTrailCandidate(ExitPosition p, ExitBar bar)
		{
			double tick = bar.Tick;
			if (Effective.TrailMode == ETrailMode.Chandelier)
				return p.Long ? p.Extreme - Config.TrailAtrMult * bar.AtrTrail : p.Extreme + Config.TrailAtrMult * bar.AtrTrail;
			if (Effective.TrailMode == ETrailMode.Atr)
				return p.Long ? bar.Close - Config.TrailAtrMult * bar.AtrTrail : bar.Close + Config.TrailAtrMult * bar.AtrTrail;
			if (Effective.TrailMode == ETrailMode.BarExtreme)
				return p.Long ? bar.TrailLow - tick : bar.TrailHigh + tick;
			if (Effective.TrailMode == ETrailMode.Ema)
				return p.Long ? bar.Ema - tick : bar.Ema + tick;
			if (Effective.TrailMode == ETrailMode.RollLevel)
			{
				if (bar.HavePriorDay) return p.Long ? bar.PriorDayLow - tick : bar.PriorDayHigh + tick;
				return p.Long ? bar.EntryBarLow - tick : bar.EntryBarHigh + tick;
			}
			return p.Stop;
		}

		public double OpenPnl(ExitPosition p, double mark, double bpv)
		{
			double pnl = 0;
			for (int i = 0; i < p.Lots.Count; i++)
			{
				ExitLot lot = p.Lots[i];
				pnl += (p.Long ? mark - lot.Fill : lot.Fill - mark) * bpv * lot.Qty;
			}
			return pnl;
		}

		public void MarkMae(ExitPosition p, double adverse, double bpv, bool capAtExit, double exitPrice)
		{
			double mark = capAtExit ? exitPrice : adverse;
			double trade = p.RealizedDollars + OpenPnl(p, mark, bpv);
			double adverseDl = trade < 0 ? -trade : 0;
			if (adverseDl > p.MaeTradeDollars) p.MaeTradeDollars = adverseDl;
			double openOnly = OpenPnl(p, mark, bpv);
			double openAdv = openOnly < 0 ? -openOnly : 0;
			if (openAdv > p.MaeOpenDollars) p.MaeOpenDollars = openAdv;
		}

		int TakeContracts(ExitPosition p, int qtyOut, double price, double bpv)
		{
			if (qtyOut > p.OpenQty) qtyOut = p.OpenQty;
			if (qtyOut < 1) return 0;
			int left = qtyOut;
			for (int i = 0; i < p.Lots.Count && left > 0; i++)
			{
				ExitLot lot = p.Lots[i];
				int take = lot.Qty < left ? lot.Qty : left;
				double pnl = (p.Long ? price - lot.Fill : lot.Fill - price) * bpv * take;
				p.RealizedDollars += pnl;
				p.SegmentRealized += pnl;
				lot.Qty -= take;
				p.Lots[i] = lot;
				left -= take;
			}
			for (int i = p.Lots.Count - 1; i >= 0; i--) if (p.Lots[i].Qty <= 0) p.Lots.RemoveAt(i);
			int taken = qtyOut - left;
			p.OpenQty -= taken;
			return taken;
		}

		public void ScaleOut(ExitPosition p, int qtyOut, double price, double bpv)
		{
			TakeContracts(p, qtyOut, price, bpv);
			p.T1Filled = true;
			if (p.OpenQty <= 0) p.Open = false;
		}

		/// <summary>
		/// MC still holds contracts after the engine marked the book closed, or it holds fewer than the book recorded.
		/// Reopen on that size. A partial stop fill is not a T1 and does not close the trade.
		/// </summary>
		public void ReopenRemainder(ExitPosition p, int mcLots, double price, double bpv)
		{
			if (p == null || mcLots < 1) return;
			p.Open = true;
			if (p.OpenQty < 1)
			{
				p.OpenQty = mcLots;
				if (p.Qty < mcLots) p.Qty = mcLots;
				if (p.Lots.Count == 0) p.Lots.Add(new ExitLot { Fill = p.Fill, Qty = mcLots });
				return;
			}
			if (mcLots > p.OpenQty)
			{
				CoverContracts(p, mcLots, bpv);
				p.Open = true;
				return;
			}
			if (mcLots < p.OpenQty) TakeContracts(p, p.OpenQty - mcLots, price, bpv);
			p.Open = true;
		}

		/// <summary>MC is holding more contracts than the engine recorded. The stop and a not-yet-filled T1 follow the actual size.</summary>
		public void CoverContracts(ExitPosition p, int mcLots, double bpv)
		{
			if (p == null || mcLots <= p.OpenQty) return;
			int add = mcLots - p.OpenQty;
			p.Lots.Add(new ExitLot { Fill = p.Fill, Qty = add });
			p.OpenQty = mcLots;
			p.Qty = mcLots;
			p.SegmentQty = mcLots;
			if (p.InitialRPrice > 0 && bpv > 0) p.InitialRDollars = p.InitialRPrice * bpv * mcLots;
			if (!p.T1Filled && !p.T1Skipped)
				p.T1Qty = T1Qty(mcLots, Config.T1ScalePct, Effective.SingleLotMode, Effective.TargetMode);
		}

		/// <summary>MC's open quantity fell while a T1 limit was working. Scale out that many and let breakeven run on the next Manage.</summary>
		public int ConfirmReduced(ExitPosition p, int mcLots, double bpv)
		{
			if (p == null || !p.Open || p.T1Filled || p.T1Qty < 1 || mcLots < 0 || mcLots >= p.OpenQty) return 0;
			int drop = p.OpenQty - mcLots;
			int take = drop < p.T1Qty ? drop : p.T1Qty;
			if (take < 1) return 0;
			ScaleOut(p, take, p.T1Level, bpv);
			return take;
		}

		public double R(ExitPosition p, double mark, double bpv)
		{
			double seg = p.SegmentRealized + OpenPnl(p, mark, bpv);
			double cur = p.SegmentOneR > 0 ? seg / p.SegmentOneR : 0;
			return p.ClosedSegmentR + cur;
		}

		public double ROrig(ExitPosition p, double totalPnl)
		{
			return p.InitialRDollars > 0 ? totalPnl / p.InitialRDollars : double.NaN;
		}

		public double CurrentSegmentOneR(ExitPosition p) { return p.SegmentOneR; }

		public double OnAdd(ExitPosition p, double addPrice, int addQty, double addExtreme, double close, double bpv, double tick)
		{
			double open = OpenPnl(p, close, bpv);
			double seg = p.SegmentRealized + open;
			if (p.SegmentOneR > 0) p.ClosedSegmentR += seg / p.SegmentOneR;
			p.SegmentRealized = 0;
			p.AddCount++;
			p.Lots.Add(new ExitLot { Fill = addPrice, Qty = addQty });
			p.OpenQty += addQty;
			p.SegmentQty = p.OpenQty;
			if (Config.AddStopMode == EAddStopMode.RaiseToAddLow)
			{
				double candidate = TickGrid.Round(EPriceRole.Stop, p.Long, p.Long ? addExtreme - tick : addExtreme + tick, tick);   // rev 1.4 §4.14.5
				bool through;
				p.Stop = Tighten(p.Long, p.Stop, candidate, close, tick, out through);
			}
			p.SegmentOneR = Math.Abs(close - p.Stop) * bpv * p.SegmentQty;
			if (p.SegmentOneR > p.PeakRiskDollars) p.PeakRiskDollars = p.SegmentOneR;
			return p.Stop;
		}

		bool Reached(ExitPosition p, double level, double close)
		{
			if (double.IsNaN(level)) return false;
			return p.Long ? close >= level : close <= level;
		}

		public ExitDecision Manage(ExitPosition p, ExitBar bar)
		{
			var d = new ExitDecision();
			d.Stop = p.Stop;
			if (!p.Open) return d;
			p.ClosedBars++;
			if (p.Long) { if (!p.ExtremeSet || bar.High > p.Extreme) p.Extreme = bar.High; }
			else if (!p.ExtremeSet || bar.Low < p.Extreme) p.Extreme = bar.Low;
			p.ExtremeSet = true;
			double adverse = p.Long ? bar.Low : bar.High;
			if (bar.IsExitBar) MarkMae(p, adverse, bar.Bpv, true, bar.ExitPrice);
			else MarkMae(p, adverse, bar.Bpv, false, 0);

			bool stop = p.GapThroughStop || p.TrailThroughNext || (p.Long ? bar.Low <= p.Stop : bar.High >= p.Stop);
			string stopReason = (p.TrailThroughNext && !p.GapThroughStop && !(p.Long ? bar.Low <= p.Stop : bar.High >= p.Stop)) ? "TRAIL-THROUGH" : "STOP";
			if (p.TrailThroughNext && !(p.Long ? bar.Low <= p.Stop : bar.High >= p.Stop) && !p.GapThroughStop) stopReason = "TRAIL-THROUGH";
			bool t1Hit = T1On && !p.T1Skipped && p.T1Qty > 0 && !p.T1Filled && (p.Long ? bar.High >= p.T1Level : bar.Low <= p.T1Level);
			bool finalHit = FinalOn && !p.FinalSkipped && !double.IsNaN(p.FinalLevel) && (p.Long ? bar.High >= p.FinalLevel : bar.Low <= p.FinalLevel);
			bool target = t1Hit || finalHit;
			string targetReason = t1Hit ? "T1" : "TARGET";
			bool news = NewsWindow(bar.MinutesToNews, Config.NewsExitMinutes, bar.BarMinutes);
			bool session = SessionFlatten(p, bar);
			bool roll = Effective.RollExit == ERollExit.FlattenBeforeSplice && bar.RollFlattenBar;
			bool invalidate = Config.Embedded && bar.Invalidate;
			bool time = TimeHit(p, bar.TimeEt);
			bool control = ControlHit(p);
			string reason = Precedence(bar.ForceClose, stop, target, news, session, roll, invalidate, time, control, targetReason);
			if (reason == "STOP" && stopReason == "TRAIL-THROUGH") reason = "TRAIL-THROUGH";
			int partialT1 = 0;
			if (reason == "T1" && bar.DeferPartial && p.T1Qty > 0)
				reason = null;
			else if (reason == "T1" && p.T1Qty > 0 && p.T1Qty < p.OpenQty)
			{
				partialT1 = p.T1Qty;
				ScaleOut(p, partialT1, p.T1Level, bar.Bpv);
				reason = null;
			}
			if (reason != null)
			{
				d.Reason = reason;
				d.Stop = p.Stop;
				p.Open = false;
				return d;
			}
			if (!BeDisabled && !p.BeDone)
			{
				bool fire = false;
				if (Effective.BreakEven == EBreakEven.AfterT1 && ScaleOutHasT1()) fire = p.T1Filled || p.T1Skipped;
				else if (BeUsesTrigger)
				{
					string err;
					double lvl = PlanTrigger(p.Long, Effective.BreakEvenUnit, Config.BreakEvenValue, p.Fill, p.InitialRPrice, bar.Tick, bar.Bpv, out err);
					fire = Reached(p, lvl, bar.Close);
				}
				if (fire)
				{
					double be = BreakEvenStop(p.Long, p.Fill, Config.BreakEvenOffsetTicks, bar.Tick);
					double next = p.Long ? Math.Max(p.Stop, be) : Math.Min(p.Stop, be);
					if (next != p.Stop) { p.Stop = next; d.StopChanged = true; }
					p.BeDone = true;
				}
			}
			bool startTrail = p.TrailOn;
			if (!startTrail && Effective.TrailMode != ETrailMode.None && !TrailTriggerDisabled)
			{
				if (Effective.TrailStart == ETrailStart.AfterT1 && ScaleOutHasT1()) startTrail = p.T1Filled || p.T1Skipped;
				else if (Effective.TrailStart == ETrailStart.Immediately) startTrail = true;
				else if (TrailUsesTrigger)
				{
					string err;
					double lvl = PlanTrigger(p.Long, Effective.TrailStartUnit, Config.TrailStartValue, p.Fill, p.InitialRPrice, bar.Tick, bar.Bpv, out err);
					startTrail = Reached(p, lvl, bar.Close);
				}
			}
			if (startTrail && Effective.TrailMode != ETrailMode.None)
			{
				p.TrailOn = true;
				double candidate = TrailCandidate(p, bar);
				bool through;
				double next = Tighten(p.Long, p.Stop, candidate, bar.Close, bar.Tick, out through);
				if (through)
				{
					p.TrailThroughNext = true;
					d.TrailThrough = true;
				}
				else if (next != p.Stop)
				{
					p.Stop = next;
					d.StopChanged = true;
				}
			}
			d.Stop = p.Stop;
			d.PartialQty = partialT1;
			if (partialT1 > 0) { d.SendT1 = true; d.T1Qty = partialT1; }
			else
			{
				d.SendT1 = T1On && !p.T1Skipped && !p.T1Filled && p.T1Qty > 0;
				d.T1Qty = d.SendT1 ? p.T1Qty : 0;
			}
			return d;
		}

		public static string Money(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
		public static string Pct3(double v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }
		public static string Ratio2(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
		public static string Px(double v) { return v.ToString("0.########", CultureInfo.InvariantCulture); }
		public static string Num(double v) { return v.ToString("0.########", CultureInfo.InvariantCulture); }

		public static double PlannedRiskPct(double plannedDollars, double equity)
		{
			if (!(equity > 0) || !(plannedDollars > 0)) return double.NaN;
			return plannedDollars / equity * 100.0;
		}

		public string CloseLine(ExitPosition p, string reason, double mark, double bpv, double totalPnl, string maeScope)
		{
			double planned = p.InitialRDollars;
			double plannedPct = PlannedRiskPct(planned, p.EquityAtEntry);
			double peakPct = PlannedRiskPct(p.PeakRiskDollars, p.EquityAtEntry);
			bool equityOk = p.EquityAtEntry > 0;
			double actualPct = equityOk ? p.MaeTradeDollars / p.EquityAtEntry * 100.0 : double.NaN;
			double ratio = planned > 0 ? p.MaeTradeDollars / planned : double.NaN;
			double realPct = equityOk ? totalPnl / p.EquityAtEntry * 100.0 : double.NaN;
			string flag = p.RiskFlag ?? "";
			if (!(planned > 0)) flag = flag.Length == 0 ? "NO-PLANNED-RISK" : flag + (flag.Contains("NO-PLANNED-RISK") ? "" : " NO-PLANNED-RISK");
			string pp = double.IsNaN(plannedPct) ? "" : Pct3(plannedPct);
			string pk = double.IsNaN(peakPct) ? "" : Pct3(peakPct);
			string ap = !equityOk || double.IsNaN(actualPct) ? "" : Pct3(actualPct);
			string ra = double.IsNaN(ratio) ? "" : Ratio2(ratio);
			string rp = !equityOk || double.IsNaN(realPct) ? "" : Pct3(realPct);
			double r = R(p, mark, bpv);
			double ro = ROrig(p, totalPnl);
			string prefix = "EXIT CLOSE ";
			return prefix + Config.Id + " side=" + (p.Long ? "long" : "short") + " qty=" + p.Qty.ToString(CultureInfo.InvariantCulture) + "+" + p.AddCount.ToString(CultureInfo.InvariantCulture)
				+ " reason=" + reason + " R=" + Ratio2(r) + " Rorig=" + (double.IsNaN(ro) ? "" : Ratio2(ro))
				+ " plannedRiskPct=" + pp + " plannedRiskPctPeak=" + pk + " actualRiskPct=" + ap + " actualToPlanned=" + ra
				+ " realizedPnlPct=" + rp + " mae=$" + Money(p.MaeTradeDollars) + " maeScope=" + maeScope
				+ " equity=$" + Money(p.EquityAtEntry) + (flag.Length > 0 ? " riskFlag=" + flag : "")
				+ (reason == "FLATBY" && !string.IsNullOrEmpty(p.FlatNote) ? " - flat-by early close: " + p.FlatNote : "")
				+ (reason == "TIME" && !string.IsNullOrEmpty(p.HoldNote) ? " - max hold: " + p.HoldNote : "");
		}

		/// <summary>A scale-out that leaves a runner. EXIT CLOSE is only for the bar the position goes flat.</summary>
		public string PartialLine(ExitPosition p, int closed, int remaining)
		{
			string prefix = "EXIT PARTIAL ";
			return prefix + Config.Id + " side=" + (p.Long ? "long" : "short")
				+ " closed=" + closed.ToString(CultureInfo.InvariantCulture)
				+ " remaining=" + remaining.ToString(CultureInfo.InvariantCulture)
				+ " reason=T1";
		}
	}

	public struct ExitEffective
	{
		public EInitialStop InitialStop;
		public ETriggerUnit T1Unit;
		public ETriggerUnit FinalTargetUnit;
		public EBreakEven BreakEven;
		public ETriggerUnit BreakEvenUnit;
		public ETrailMode TrailMode;
		public ETrailStart TrailStart;
		public ETriggerUnit TrailStartUnit;
		public ETargetMode TargetMode;
		public ESingleLotMode SingleLotMode;
		public ESessionExit SessionExit;
		public ERollExit RollExit;
		public EExitControl ExitControl;
		public EAddStopMode AddStopMode;

		public static ExitEffective Resolve(ExitConfig c, List<string> log)
		{
			var e = new ExitEffective();
			e.InitialStop = Idx(c.InitialStopIdx, c.InitialStop, InitialStops, "InitialStop", log, c.Id);
			e.T1Unit = Idx(c.T1UnitIdx, c.T1Unit, Units, "T1Unit", log, c.Id);
			e.FinalTargetUnit = Idx(c.FinalTargetUnitIdx, c.FinalTargetUnit, Units, "FinalTargetUnit", log, c.Id);
			e.BreakEven = Idx(c.BreakEvenIdx, c.BreakEven, BreakEvens, "BreakEven", log, c.Id);
			e.BreakEvenUnit = Idx(c.BreakEvenUnitIdx, c.BreakEvenUnit, Units, "BreakEvenUnit", log, c.Id);
			e.TrailMode = Idx(c.TrailModeIdx, c.TrailMode, Trails, "TrailMode", log, c.Id);
			e.TrailStart = Idx(c.TrailStartIdx, c.TrailStart, TrailStarts, "TrailStart", log, c.Id);
			e.TrailStartUnit = Idx(c.TrailStartUnitIdx, c.TrailStartUnit, Units, "TrailStartUnit", log, c.Id);
			e.TargetMode = c.TargetMode; e.SingleLotMode = c.SingleLotMode; e.SessionExit = c.SessionExit;
			e.RollExit = c.RollExit; e.ExitControl = c.ExitControl; e.AddStopMode = c.AddStopMode;
			return e;
		}

		public static readonly EInitialStop[] InitialStops = { EInitialStop.EntryProvided, EInitialStop.AtrMultiple, EInitialStop.FixedTicks, EInitialStop.SignalBarExtreme, EInitialStop.SwingExtreme, EInitialStop.Percent };
		public static readonly ETriggerUnit[] Units = { ETriggerUnit.RMultiple, ETriggerUnit.PercentOfEntry, ETriggerUnit.Ticks, ETriggerUnit.Points, ETriggerUnit.CurrencyPerContract };
		public static readonly EBreakEven[] BreakEvens = { EBreakEven.AfterT1, EBreakEven.AtTrigger, EBreakEven.Off };
		public static readonly ETrailMode[] Trails = { ETrailMode.Chandelier, ETrailMode.Atr, ETrailMode.BarExtreme, ETrailMode.Ema, ETrailMode.RollLevel, ETrailMode.None };
		public static readonly ETrailStart[] TrailStarts = { ETrailStart.AfterT1, ETrailStart.AtTrigger, ETrailStart.Immediately };

		public static T Idx<T>(int idx, T enumValue, T[] order, string name, List<string> log, string id)
		{
			int n = order.Length;
			if (idx == -1) return enumValue;
			if (idx >= 0 && idx < n) return order[idx];
			if (log != null) log.Add(id + " Error: GX IDX-RANGE " + name + "Idx(" + idx.ToString(CultureInfo.InvariantCulture) + ") valid(-1.." + (n - 1).ToString(CultureInfo.InvariantCulture) + ") using " + name + "(" + enumValue + ")");
			return enumValue;
		}

		public static string Hash(ExitEffective e, ExitConfig c)
		{
			var sb = new StringBuilder();
			sb.Append(e.InitialStop).Append('|').Append(c.StopAtrMult.ToString("R", CultureInfo.InvariantCulture)).Append('|').Append(c.StopAtrLength).Append('|').Append(c.StopTicks).Append('|').Append(c.StopSwingBars).Append('|').Append(c.StopPct.ToString("R", CultureInfo.InvariantCulture)).Append('|');
			sb.Append(e.TargetMode).Append('|').Append(e.T1Unit).Append('|').Append(c.T1Value.ToString("R", CultureInfo.InvariantCulture)).Append('|').Append(c.T1ScalePct.ToString("R", CultureInfo.InvariantCulture)).Append('|');
			sb.Append(e.FinalTargetUnit).Append('|').Append(c.FinalTargetValue.ToString("R", CultureInfo.InvariantCulture)).Append('|').Append(e.SingleLotMode).Append('|');
			sb.Append(e.BreakEven).Append('|').Append(e.BreakEvenUnit).Append('|').Append(c.BreakEvenValue.ToString("R", CultureInfo.InvariantCulture)).Append('|').Append(c.BreakEvenOffsetTicks).Append('|');
			sb.Append(e.TrailMode).Append('|').Append(e.TrailStart).Append('|').Append(e.TrailStartUnit).Append('|').Append(c.TrailStartValue.ToString("R", CultureInfo.InvariantCulture)).Append('|');
			sb.Append(c.TrailAtrMult.ToString("R", CultureInfo.InvariantCulture)).Append('|').Append(c.TrailAtrLength).Append('|').Append(c.TrailBars).Append('|').Append(c.TrailEmaLength).Append('|');
			sb.Append(e.SessionExit).Append('|').Append(c.FlatByHHMM).Append('|').Append(c.MaxHoldDays).Append('|').Append(e.RollExit).Append('|').Append(e.ExitControl).Append('|');
			sb.Append(c.ControlExitBarsM1).Append('|').Append(c.ControlExitBarsM5).Append('|').Append(c.ControlExitBarsM15).Append('|').Append(c.ControlExitBarsH1).Append('|').Append(c.ControlExitBarsD1).Append('|');
			sb.Append(c.TimeStopBars).Append('|').Append(c.TimeStopMinutes).Append('|').Append(c.NewsExitMinutes).Append('|').Append(e.AddStopMode).Append('|').Append(c.FillBarDisasterStop ? 1 : 0);
			if (c.T1Mode != ET1Mode.Trigger) sb.Append("|T1Mode=").Append(c.T1Mode);   // T-SR1: appended only when set, so every existing pkg hash is unchanged
			ulong h = 14695981039346656037UL;
			unchecked { foreach (byte b in Encoding.UTF8.GetBytes(sb.ToString())) { h ^= b; h *= 1099511628211UL; } }
			return h.ToString("x16", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>Static entry points hosts call. The state machine is <see cref="ExitSession"/>.</summary>
	public static class _ExitEngine
	{
		public const string PlanFillInfo = "EXIT Info: GX T1-PLAN source(fill) - entry did not publish pm.gxPlanEntry/pm.gxPlanStop";

		/// <summary>T-SR1 SR-10 (moved unchanged from the sandbox MidT1Points, owner 2026-11-22 16:39 CT for A2-28): T1 distance in points
		/// from the entry, the midpoint of entry and target rounded to the tick, kept at least one tick beyond the entry and one tick
		/// short of the target (the correct side). NaN when the target is less than two ticks away.</summary>
		public static double MidT1Points(bool longSide, double entry, double target, double tick)
		{
			if (!(tick > 0) || double.IsNaN(entry) || double.IsNaN(target)) return double.NaN;
			long ticks = (long)Math.Round((longSide ? target - entry : entry - target) / tick);
			if (ticks < 2) return double.NaN;
			long half = (long)Math.Round(ticks / 2.0, MidpointRounding.AwayFromZero);
			if (half < 1) half = 1;
			if (half > ticks - 1) half = ticks - 1;
			return half * tick;
		}

		public static bool PlanKeysValid(bool longSide, bool hasEntry, bool hasStop, double entry, double stop, int writtenBar, int fillBar)
		{
			if (!hasEntry || !hasStop) return false;
			if (double.IsNaN(entry) || double.IsInfinity(entry) || double.IsNaN(stop) || double.IsInfinity(stop)) return false;
			if (longSide ? !(stop < entry) : !(stop > entry)) return false;
			if (writtenBar > fillBar) return false;
			return true;
		}

		/// <summary>Same widened stop ExitSession.InitialStop returns after Start has resolved the mode.</summary>
		public static double InitialStop(EInitialStop mode, bool longSide, double entry, ExitMarket mkt, ExitConfig c, bool entryProvidedOk)
		{
			if (ExitSession.InvalidReason(mode, c, entryProvidedOk) != null) mode = EInitialStop.AtrMultiple;
			return ExitSession.GridStop(mode, longSide, entry, mkt, c);
		}
	}
}

#if !GX_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;
	/// <summary>
	/// GX-3 wrapper (specs/generic-exit-manager-spec.md rev 1.1). Exit only: it never opens or reverses a position.
	/// PortfolioPublish is false so it does not reset the entry's pm.* keys. The engine is PowerLanguage.Function._ExitEngine in this file.
	/// </summary>
	[IOGMode(IOGMode.Disabled)]
	public class _GenericExit : _CustomSignal
	{
		// ## 17. Parameters. One [Input] each. No description argument. Defaults are assigned in the constructor.
		// Purpose: which initial stop. Default: AtrMultiple. Units: EInitialStop. Range: the six members. Effect: sets the stop distance or level. Interactions: InitialStopIdx overrides when 0..5. Fixed or research-tuned: research-tuned
		[Input] public EInitialStop InitialStop { get; set; }
		// Purpose: ATR multiple for AtrMultiple. Default: 1.5. Units: ATR. Range: > 0. Effect: wider multiple, wider stop. Interactions: StopAtrLength. Fixed or research-tuned: research-tuned
		[Input] public double StopAtrMult { get; set; }
		// Purpose: ATR length for the initial stop. Default: 14. Units: bars. Range: >= 1. Effect: longer length smooths the stop. Interactions: StopAtrMult. Fixed or research-tuned: research-tuned
		[Input] public int StopAtrLength { get; set; }
		// Purpose: tick distance for FixedTicks. Default: 0 (invalid until set). Units: ticks. Range: > 0 when that mode is on. Effect: fixed distance. Interactions: InitialStop. Fixed or research-tuned: research-tuned
		[Input] public int StopTicks { get; set; }
		// Purpose: swing lookback. Default: 5. Units: bars. Range: > 0 when SwingExtreme is on. Effect: further extreme, wider stop. Interactions: InitialStop. Fixed or research-tuned: research-tuned
		[Input] public int StopSwingBars { get; set; }
		// Purpose: percent stop. Default: 0 (invalid until set). Units: fraction of price, 0 to 1 (0.02 = 2%; 1 = 100%). Range: > 0 when Percent is on. Effect: larger percent, wider stop. Interactions: InitialStop. Fixed or research-tuned: research-tuned
		[Input] public double StopPct { get; set; }
		// Purpose: built-in disaster stop while flat. Default: true. Units: bool. Range: true or false. Effect: false leaves the fill bar unprotected. Interactions: none. Fixed or research-tuned: fixed
		[Input] public bool FillBarDisasterStop { get; set; }
		// Purpose: how targets are used. Default: ScaleOutThenRunner. Units: ETargetMode. Range: the three members. Effect: changes whether T1 exists. Interactions: T1ScalePct. Fixed or research-tuned: fixed
		[Input] public ETargetMode TargetMode { get; set; }
		// Purpose: unit of the first target. Default: RMultiple. Units: ETriggerUnit. Range: the five members. Effect: how T1Value is measured. Interactions: T1UnitIdx. Fixed or research-tuned: research-tuned
		[Input] public ETriggerUnit T1Unit { get; set; }
		// Purpose: first-target distance. Default: 1.0. Units: T1Unit. Range: > 0 when T1 is on. Effect: further target, less often filled. Interactions: T1Unit. Fixed or research-tuned: research-tuned
		[Input] public double T1Value { get; set; }
		// Purpose: fraction of the initial position closed at T1. Default: 0.5. Units: fraction, 0 to 1 (1 = 100%). Range: 0..1. Effect: 0 skips T1, 1 closes the whole position. Interactions: SingleLotMode. Fixed or research-tuned: research-tuned
		[Input] public double T1ScalePct { get; set; }
		// Purpose: unit of the final target. Default: RMultiple. Units: ETriggerUnit. Range: the five members. Effect: how FinalTargetValue is measured. Interactions: FinalTargetUnitIdx. Fixed or research-tuned: research-tuned
		[Input] public ETriggerUnit FinalTargetUnit { get; set; }
		// Purpose: final-target distance. Default: 0 (off). Units: FinalTargetUnit. Range: 0 off, > 0 on. Effect: a positive value adds a runner limit. Interactions: FinalTargetUnit. Fixed or research-tuned: research-tuned
		[Input] public double FinalTargetValue { get; set; }
		// Purpose: what a one-lot position does at T1. Default: ExitAtT1. Units: ESingleLotMode. Range: the two members. Effect: RunnerOnly keeps the single lot. Interactions: T1ScalePct. Fixed or research-tuned: fixed
		[Input] public ESingleLotMode SingleLotMode { get; set; }
		// Purpose: when the stop moves to break-even. Default: AfterT1. Units: EBreakEven. Range: the three members. Effect: Off never moves. Interactions: BreakEvenIdx. Fixed or research-tuned: research-tuned
		[Input] public EBreakEven BreakEven { get; set; }
		// Purpose: unit of the break-even trigger. Default: RMultiple. Units: ETriggerUnit. Range: the five members. Effect: used by AtTrigger. Interactions: BreakEvenValue. Fixed or research-tuned: research-tuned
		[Input] public ETriggerUnit BreakEvenUnit { get; set; }
		// Purpose: break-even trigger distance. Default: 1.0. Units: BreakEvenUnit. Range: > 0 when AtTrigger is on. Effect: further trigger, later move. Interactions: BreakEven. Fixed or research-tuned: research-tuned
		[Input] public double BreakEvenValue { get; set; }
		// Purpose: ticks beyond entry for the break-even stop. Default: 1. Units: ticks. Range: >= 0. Effect: 0 sits on the entry. Interactions: BreakEven. Fixed or research-tuned: research-tuned
		[Input] public int BreakEvenOffsetTicks { get; set; }
		// Purpose: runner trail. Default: Chandelier. Units: ETrailMode. Range: the six members. Effect: None does not trail. Interactions: TrailModeIdx. Fixed or research-tuned: research-tuned
		[Input] public ETrailMode TrailMode { get; set; }
		// Purpose: when the trail starts. Default: AfterT1. Units: ETrailStart. Range: the three members. Effect: Immediately trails from the fill. Interactions: TrailStartIdx. Fixed or research-tuned: research-tuned
		[Input] public ETrailStart TrailStart { get; set; }
		// Purpose: unit of the trail-start trigger. Default: RMultiple. Units: ETriggerUnit. Range: the five members. Effect: used by AtTrigger. Interactions: TrailStartValue. Fixed or research-tuned: research-tuned
		[Input] public ETriggerUnit TrailStartUnit { get; set; }
		// Purpose: trail-start distance. Default: 1.0. Units: TrailStartUnit. Range: > 0 when AtTrigger is on. Effect: further trigger, later trail. Interactions: TrailStart. Fixed or research-tuned: research-tuned
		[Input] public double TrailStartValue { get; set; }
		// Purpose: trail ATR multiple. Default: 3.0. Units: ATR. Range: > 0. Effect: wider trail. Interactions: TrailAtrLength. Fixed or research-tuned: research-tuned
		[Input] public double TrailAtrMult { get; set; }
		// Purpose: trail ATR length. Default: 22. Units: bars. Range: >= 1. Effect: longer length smooths the trail. Interactions: TrailAtrMult. Fixed or research-tuned: research-tuned
		[Input] public int TrailAtrLength { get; set; }
		// Purpose: bars in the bar-extreme trail. Default: 2. Units: bars. Range: >= 1. Effect: more bars, wider extreme. Interactions: TrailMode. Fixed or research-tuned: research-tuned
		[Input] public int TrailBars { get; set; }
		// Purpose: EMA length for the EMA trail. Default: 20. Units: bars. Range: >= 1. Effect: longer EMA, slower trail. Interactions: TrailMode. Fixed or research-tuned: research-tuned
		[Input] public int TrailEmaLength { get; set; }
		// Purpose: time stop in closed bars. Default: 0 (off). Units: bars. Range: >= 0. Effect: exit after this many bars. Interactions: TimeStopMinutes. Fixed or research-tuned: research-tuned
		[Input] public int TimeStopBars { get; set; }
		// Purpose: time stop in minutes. Default: 0 (off). Units: minutes. Range: >= 0. Effect: exit after this many minutes. Interactions: TimeStopBars. Fixed or research-tuned: research-tuned
		[Input] public int TimeStopMinutes { get; set; }
		// Purpose: session flatten. Default: FlatBy. Units: ESessionExit. Range: the two members. Effect: HoldOvernight keeps the stop. Interactions: FlatByHHMM. Fixed or research-tuned: fixed
		[Input] public ESessionExit SessionExit { get; set; }
		// Purpose: explicit flat-by clock in the instrument's exchange time zone. Default: -1 (regular session end minus 5 minutes). Units: HHMM. Range: -1 or 0..2359. Effect: a set clock overrides the session. Interactions: SessionExit. Fixed or research-tuned: research-tuned
		[Input] public int FlatByHHMM { get; set; }
		// Purpose: maximum calendar days in a trade. Default: 0 (off). Units: days. Range: >= 0. Effect: exit on that day count. Interactions: SessionExit. Fixed or research-tuned: research-tuned
		[Input] public int MaxHoldDays { get; set; }
		// Purpose: news flatten window. Default: 0 (off). Units: minutes. Range: 0..120. Effect: flatten inside the window. Interactions: none. Fixed or research-tuned: research-tuned
		[Input] public int NewsExitMinutes { get; set; }
		// Purpose: roll flatten. Default: FlattenBeforeSplice. Units: ERollExit. Range: the two members. Effect: Ignore holds through the splice. Interactions: SessionExit. Fixed or research-tuned: fixed
		[Input] public ERollExit RollExit { get; set; }
		// Purpose: stop move on an add. Default: RaiseToAddLow. Units: EAddStopMode. Range: the two members. Effect: KeepCurrent leaves the stop. Interactions: none. Fixed or research-tuned: fixed
		[Input] public EAddStopMode AddStopMode { get; set; }
		// Purpose: control exit for entry tests. Default: None. Units: EExitControl. Range: the three members. Effect: FixedBars or RandomBars exits after N bars. Interactions: the five ControlExitBars inputs. Fixed or research-tuned: fixed
		[Input] public EExitControl ExitControl { get; set; }
		// Purpose: control-bar count on a 1-minute chart. Default: 30. Units: bars. Range: 0 off, else >= 1. Effect: holding time of the control arm. Interactions: ExitControl. Fixed or research-tuned: research-tuned
		[Input] public int ControlExitBarsM1 { get; set; }
		// Purpose: control-bar count on a 5-minute chart. Default: 12. Units: bars. Range: 0 off, else >= 1. Effect: holding time of the control arm. Interactions: ExitControl. Fixed or research-tuned: research-tuned
		[Input] public int ControlExitBarsM5 { get; set; }
		// Purpose: control-bar count on a 15-minute chart. Default: 8. Units: bars. Range: 0 off, else >= 1. Effect: holding time of the control arm. Interactions: ExitControl. Fixed or research-tuned: research-tuned
		[Input] public int ControlExitBarsM15 { get; set; }
		// Purpose: control-bar count on a 60-minute chart. Default: 6. Units: bars. Range: 0 off, else >= 1. Effect: holding time of the control arm. Interactions: ExitControl. Fixed or research-tuned: research-tuned
		[Input] public int ControlExitBarsH1 { get; set; }
		// Purpose: control-bar count on a daily chart. Default: 5. Units: bars. Range: 0 off, else >= 1. Effect: holding time of the control arm. Interactions: ExitControl. Fixed or research-tuned: research-tuned
		[Input] public int ControlExitBarsD1 { get; set; }
		// Purpose: optimiser index for InitialStop. Default: -1 (use the enum). Units: index. Range: -1..5. Effect: 0..5 selects the member. Interactions: InitialStop. Fixed or research-tuned: research-tuned
		[Input] public int InitialStopIdx { get; set; }
		// Purpose: optimiser index for T1Unit. Default: -1. Units: index. Range: -1..4. Effect: 0..4 selects the member. Interactions: T1Unit. Fixed or research-tuned: research-tuned
		[Input] public int T1UnitIdx { get; set; }
		// Purpose: optimiser index for FinalTargetUnit. Default: -1. Units: index. Range: -1..4. Effect: 0..4 selects the member. Interactions: FinalTargetUnit. Fixed or research-tuned: research-tuned
		[Input] public int FinalTargetUnitIdx { get; set; }
		// Purpose: optimiser index for BreakEven. Default: -1. Units: index. Range: -1..2. Effect: 0..2 selects the member. Interactions: BreakEven. Fixed or research-tuned: research-tuned
		[Input] public int BreakEvenIdx { get; set; }
		// Purpose: optimiser index for BreakEvenUnit. Default: -1. Units: index. Range: -1..4. Effect: 0..4 selects the member. Interactions: BreakEvenUnit. Fixed or research-tuned: research-tuned
		[Input] public int BreakEvenUnitIdx { get; set; }
		// Purpose: optimiser index for TrailMode. Default: -1. Units: index. Range: -1..5. Effect: 0..5 selects the member. Interactions: TrailMode. Fixed or research-tuned: research-tuned
		[Input] public int TrailModeIdx { get; set; }
		// Purpose: optimiser index for TrailStart. Default: -1. Units: index. Range: -1..2. Effect: 0..2 selects the member. Interactions: TrailStart. Fixed or research-tuned: research-tuned
		[Input] public int TrailStartIdx { get; set; }
		// Purpose: optimiser index for TrailStartUnit. Default: -1. Units: index. Range: -1..4. Effect: 0..4 selects the member. Interactions: TrailStartUnit. Fixed or research-tuned: research-tuned
		[Input] public int TrailStartUnitIdx { get; set; }

		private ExitSession m_wrap;
		private readonly WrapperRun m_life = new WrapperRun();
		private ExitPosition m_wrapPos;
		private ExitMarket m_mkt;
		private bool m_inert, m_started, m_wroteR, m_haveNet, m_wasFlat, m_havePx, m_swapLogged;
		private double m_loggedStop = double.NaN;
		private string m_exitReason = "";
		private double m_prevNet, m_disasterPx, m_disasterDl, m_prevClose, m_atrS, m_atrT, m_seedS, m_seedT, m_ema;
		private int m_nS, m_nT;
		private bool m_haveEma;

		public _GenericExit(object _ctx) : base(_ctx)
		{
			InitialStop = EInitialStop.AtrMultiple; StopAtrMult = 1.5; StopAtrLength = 14; StopTicks = 0; StopSwingBars = 5; StopPct = 0; FillBarDisasterStop = true;
			TargetMode = ETargetMode.ScaleOutThenRunner; T1Unit = ETriggerUnit.RMultiple; T1Value = 1.0; T1ScalePct = 0.5;
			FinalTargetUnit = ETriggerUnit.RMultiple; FinalTargetValue = 0; SingleLotMode = ESingleLotMode.ExitAtT1;
			BreakEven = EBreakEven.AfterT1; BreakEvenUnit = ETriggerUnit.RMultiple; BreakEvenValue = 1.0; BreakEvenOffsetTicks = 1;
			TrailMode = ETrailMode.Chandelier; TrailStart = ETrailStart.AfterT1; TrailStartUnit = ETriggerUnit.RMultiple; TrailStartValue = 1.0;
			TrailAtrMult = 3.0; TrailAtrLength = 22; TrailBars = 2; TrailEmaLength = 20;
			TimeStopBars = 0; TimeStopMinutes = 0; SessionExit = ESessionExit.FlatBy; FlatByHHMM = -1; MaxHoldDays = 0; NewsExitMinutes = 0;
			RollExit = ERollExit.FlattenBeforeSplice; AddStopMode = EAddStopMode.RaiseToAddLow; ExitControl = EExitControl.None;
			ControlExitBarsM1 = 30; ControlExitBarsM5 = 12; ControlExitBarsM15 = 8; ControlExitBarsH1 = 6; ControlExitBarsD1 = 5;
			InitialStopIdx = -1; T1UnitIdx = -1; FinalTargetUnitIdx = -1; BreakEvenIdx = -1; BreakEvenUnitIdx = -1; TrailModeIdx = -1; TrailStartIdx = -1; TrailStartUnitIdx = -1;
		}

		protected override bool PortfolioPublish { get { return false; } }

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "GX";
			createGxOrders();
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			m_inert = false; m_started = false; m_wroteR = false; m_haveNet = false; m_wasFlat = false; m_havePx = false; m_haveEma = false;
			m_nS = m_nT = 0; m_atrS = m_atrT = m_seedS = m_seedT = 0; m_disasterPx = m_disasterDl = 0;
			m_wrapPos = null; m_exitReason = ""; m_mkt = new ExitMarket(); m_prevNet = 0; m_prevClose = 0; m_ema = 0; m_loggedStop = double.NaN; m_swapLogged = false;
			if (Environment.ApplicationCode == EApplicationCode.Portfolio)
			{
				bool follows = false;
				try { follows = MyPortfolioData.ContainsKey(_PortKeys.Ver); } catch (Exception) { follows = false; }
				if (!follows) m_inert = true;
			}
			m_wrap = new ExitSession();
			CopyConfig(m_wrap.Config);
			m_wrap.Config.Embedded = false;
			m_wrap.Config.Id = "GX";
			m_wrap.Config.InPortfolio = Environment.ApplicationCode == EApplicationCode.Portfolio;
			m_life.InTrade = false; m_life.Opens = 0; m_life.Journals = 0;
		}

		private void gxNoteOrder()
		{
			if (Environment.ApplicationCode != EApplicationCode.Portfolio) return;
			bool follows = false;
			try
			{
				if (MyPortfolioData.ContainsKey(_PortKeys.Ver) && MyPortfolioData.ContainsKey(_PortKeys.Stamp))
				{
					object stamp = MyPortfolioData[_PortKeys.Stamp];
					follows = stamp is DateTime && (DateTime)stamp == Bars.Time[0];
				}
			}
			catch (Exception) { follows = false; }
			if (follows) { m_inert = false; return; }
			m_inert = true;
			if (m_swapLogged) return;
			m_swapLogged = true;
			string line = "EXIT Error: _GenericExit must follow the entry signal in the Portfolio Trader signal list";
			trace(ETraceLevel.Error, line);
			try { Output.WriteLine(line); } catch (Exception) { }
		}

		protected override void CalcBar()
		{
			gxNoteOrder();
			if (m_wrap != null) gxAttachSession(m_wrap, m_wrapPos);
			base.CalcBar();
			if (m_wrap != null) { gxResolveFlatBy(m_wrap.Config, FlatByHHMM); gxAttachFlatCalendar(m_wrap); }
			if (m_inert || m_wrap == null) return;
			if (!m_started && Bars.Status == EBarState.Close)
			{
				m_mkt = Market();
				m_wrap.Start(m_mkt);
				m_started = true;
				Emit(m_wrap.Log);
			}
			if (!m_started) return;
			int pos = StrategyInfo.MarketPosition;
			if (Bars.Status == EBarState.Close) UpdateSeries();
			bool wasIn = m_life.InTrade;
			WrapperRun.Plan plan = m_life.OnBar(pos, pos == 0 && FillBarDisasterStop && m_disasterDl > 0);
			if (pos == 0)
			{
				if (wasIn) LogFilledExit();
				if (wasIn) m_wroteR = false;
				m_loggedStop = double.NaN;
				if (m_wrapPos != null) m_wrapPos.Open = false;
				if (plan.Disaster)
				{
					CurSpecOrdersMode = ESpecOrdersMode.PerContract;
					GenerateStopLoss(m_disasterDl);
				}
				NoteFlatStop();
				m_wasFlat = true;
				return;
			}
			m_wasFlat = false;
			if (plan.OpenTrade) OpenTrade(pos > 0);
			ManageTrade(pos > 0, plan);
		}

		private void LogFilledExit()
		{
			if (m_wrap == null || m_wrapPos == null) return;
			string name = "";
			double px = 0;
			try { px = Bars.Close[0]; } catch (Exception) { }
			try
			{
				IMarketPosition p = null;
				if (CurrentPosition != null && CurrentPosition.ClosedTrades != null && CurrentPosition.ClosedTrades.Count > 0
					&& (CurrentPosition.OpenTrades == null || CurrentPosition.OpenTrades.Count == 0))
					p = CurrentPosition;
				else if (Positions != null && Positions.Count > 1) p = Positions[1];
				if (p != null && p.ClosedTrades != null && p.ClosedTrades.Count > 0)
				{
					ITrade t = p.ClosedTrades[p.ClosedTrades.Count - 1];
					if (t != null && t.ExitOrder != null) { name = t.ExitOrder.Name ?? ""; px = t.ExitOrder.Price; }
				}
			}
			catch (Exception) { }
			string reason = ExitSession.UnloggedFillReason(m_exitReason, name);
			if (reason == null || !traceOn(ETraceLevel.Journal)) return;
			double bpv = m_mkt.Bpv > 0 ? m_mkt.Bpv : 0;
			trace(ETraceLevel.Journal, m_wrap.CloseLine(m_wrapPos, reason, px, bpv, 0, "bar"));
			m_exitReason = reason;
			gxNoteExit(reason);
		}

		private void CopyConfig(ExitConfig c)
		{
			c.InitialStop = InitialStop; c.StopAtrMult = StopAtrMult; c.StopAtrLength = StopAtrLength; c.StopTicks = StopTicks; c.StopSwingBars = StopSwingBars; c.StopPct = StopPct; c.FillBarDisasterStop = FillBarDisasterStop;
			c.TargetMode = TargetMode; c.T1Unit = T1Unit; c.T1Value = T1Value; c.T1ScalePct = T1ScalePct; c.FinalTargetUnit = FinalTargetUnit; c.FinalTargetValue = FinalTargetValue; c.SingleLotMode = SingleLotMode;
			c.BreakEven = BreakEven; c.BreakEvenUnit = BreakEvenUnit; c.BreakEvenValue = BreakEvenValue; c.BreakEvenOffsetTicks = BreakEvenOffsetTicks;
			c.TrailMode = TrailMode; c.TrailStart = TrailStart; c.TrailStartUnit = TrailStartUnit; c.TrailStartValue = TrailStartValue; c.TrailAtrMult = TrailAtrMult; c.TrailAtrLength = TrailAtrLength; c.TrailBars = TrailBars; c.TrailEmaLength = TrailEmaLength;
			c.TimeStopBars = TimeStopBars; c.TimeStopMinutes = TimeStopMinutes; c.SessionExit = SessionExit; c.FlatByHHMM = FlatByHHMM; c.MaxHoldDays = MaxHoldDays; c.NewsExitMinutes = NewsExitMinutes;
			c.RollExit = RollExit; c.AddStopMode = AddStopMode; c.ExitControl = ExitControl;
			c.ControlExitBarsM1 = ControlExitBarsM1; c.ControlExitBarsM5 = ControlExitBarsM5; c.ControlExitBarsM15 = ControlExitBarsM15; c.ControlExitBarsH1 = ControlExitBarsH1; c.ControlExitBarsD1 = ControlExitBarsD1;
			c.InitialStopIdx = InitialStopIdx; c.T1UnitIdx = T1UnitIdx; c.FinalTargetUnitIdx = FinalTargetUnitIdx; c.BreakEvenIdx = BreakEvenIdx; c.BreakEvenUnitIdx = BreakEvenUnitIdx; c.TrailModeIdx = TrailModeIdx; c.TrailStartIdx = TrailStartIdx; c.TrailStartUnitIdx = TrailStartUnitIdx;
		}

		private ExitMarket Market()
		{
			var m = new ExitMarket();
			m.Tick = orderTick();   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale for order prices
			try { m.Bpv = Bars.Info.BigPointValue; } catch (Exception) { m.Bpv = 1; }
			m.FloorTicks = FloorTicks();
			m.AtrStop = m_atrS; m.AtrTrail = m_atrT; m.Ema = m_ema;
			m.SignalLow = Bars.Low[0]; m.SignalHigh = Bars.High[0]; m.SwingLow = Bars.Low[0]; m.SwingHigh = Bars.High[0];
			Resolution r = Bars.Info.Resolution;
			int size = (int)r.Size;
			m.BarKind = EGxBarKind.Minute; m.BarMinutes = size; m.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " min";
			switch (r.Type)
			{
				case EResolution.Second: m.BarKind = EGxBarKind.Second; m.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " sec"; break;
				case EResolution.Minute: m.BarKind = EGxBarKind.Minute; m.BarMinutes = size; m.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " min"; break;
				case EResolution.Hour: m.BarKind = EGxBarKind.Minute; m.BarMinutes = size * 60; m.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " hour"; break;
				case EResolution.Day: m.BarKind = EGxBarKind.Day; m.BarMinutes = 1440; m.DailyOrLonger = true; m.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " day"; break;
				case EResolution.Week: m.BarKind = EGxBarKind.Week; m.DailyOrLonger = true; m.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " week"; break;
				case EResolution.Month: case EResolution.Quarter: case EResolution.Year: m.BarKind = EGxBarKind.Month; m.DailyOrLonger = true; m.ResolutionLabel = "long " + size.ToString(CultureInfo.InvariantCulture); break;
				case EResolution.Tick: m.BarKind = EGxBarKind.Tick; m.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " tick"; break;
				default: m.BarKind = EGxBarKind.Range; m.ResolutionLabel = "non-time " + size.ToString(CultureInfo.InvariantCulture); break;
			}
			return m;
		}

		private void UpdateSeries()
		{
			double h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0];
			if (m_havePx)
			{
				double tr = Math.Max(h, m_prevClose) - Math.Min(l, m_prevClose);
				Wilder(tr, StopAtrLength, ref m_atrS, ref m_nS, ref m_seedS);
				Wilder(tr, TrailAtrLength, ref m_atrT, ref m_nT, ref m_seedT);
			}
			double k = 2.0 / (TrailEmaLength + 1.0);
			m_ema = m_haveEma ? c * k + m_ema * (1.0 - k) : c;
			m_haveEma = true; m_prevClose = c; m_havePx = true;
			m_mkt = Market();
			if (m_wrap != null)
			{
				m_disasterPx = m_wrap.DisasterDistance(c, m_mkt);
				m_disasterDl = m_disasterPx * (m_mkt.Bpv > 0 ? m_mkt.Bpv : 0);
			}
		}

		private static void Wilder(double tr, int len, ref double atr, ref int n, ref double seed)
		{
			if (len < 1) len = 1;
			if (n < len) { seed += tr; n++; if (n == len) atr = seed / len; return; }
			atr = (atr * (len - 1) + tr) / len;
		}

		private void NoteFlatStop()
		{
			double net = this.NetProfit;
			if (m_haveNet && m_wasFlat && FillBarDisasterStop && net != m_prevNet && m_wrap != null)
				m_wrap.NoteFillBarStop(true, true, m_prevNet, net, Bars.CurrentBar);
			m_prevNet = net; m_haveNet = true;
			if (m_wrap != null) Emit(m_wrap.Log);
		}

		private void OpenTrade(bool longSide)
		{
			if (m_wrapPos == null) m_wrapPos = new ExitPosition();
			m_mkt = Market();
			double fill = StrategyInfo.AvgEntryPrice;
			int lots = OpenLots();
			double pe, ps;
			bool planned = ReadPlan(longSide, out pe, out ps);
			if (!planned)
			{
				m_wrap.NotePlan(longSide, false, false, 0, 0, 0, 0, out pe, out ps);
				pe = fill;
				ps = m_wrap.InitialStop(longSide, fill, m_mkt);
			}
			else m_wrap.NotePlan(longSide, true, true, pe, ps, Bars.CurrentBar, Bars.CurrentBar, out pe, out ps);
			gxSetPlan(pe, ps, m_wrap.PlanSource);
			gxNoteExit("");
			m_exitReason = "";
			EInitialStop mode = m_wrap.Effective.InitialStop;
			bool level = mode == EInitialStop.SignalBarExtreme || mode == EInitialStop.SwingExtreme;
			double live = level || !(m_disasterPx > 0) ? m_wrap.InitialStop(longSide, fill, m_mkt) : ExitSession.HandoverStop(longSide, fill, m_disasterPx, m_mkt.Tick);
			double equity = this.InitialCapital + this.NetProfit;
			m_wrap.Open(m_wrapPos, longSide, pe, ps, fill, live, lots, m_mkt.Tick, m_mkt.Bpv, equity, "", gxExchangeTime(Bars.Time[0]), 0);
			double arm = Math.Abs(pe - ps) * m_mkt.Bpv * lots;
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "EXIT Info: R fill GX planned $" + arm.ToString("0.00", CultureInfo.InvariantCulture) + " actual $" + m_wrapPos.InitialRDollars.ToString("0.00", CultureInfo.InvariantCulture) + " qty=" + lots.ToString(CultureInfo.InvariantCulture));
			Emit(m_wrap.Log);
			PublishOpen(live);
		}

		private bool ReadPlan(bool longSide, out double entry, out double stop)
		{
			entry = stop = double.NaN;
			if (Environment.ApplicationCode != EApplicationCode.Portfolio) return false;
			try
			{
				if (!MyPortfolioData.ContainsKey(_PortKeys.GxPlanEntry) || !MyPortfolioData.ContainsKey(_PortKeys.GxPlanStop)) return false;
				object e = MyPortfolioData[_PortKeys.GxPlanEntry], s = MyPortfolioData[_PortKeys.GxPlanStop];
				if (!(e is double) || !(s is double)) return false;
				entry = (double)e; stop = (double)s;
				return _ExitEngine.PlanKeysValid(longSide, true, true, entry, stop, Bars.CurrentBar, Bars.CurrentBar);
			}
			catch (Exception) { return false; }
		}

		private void ManageTrade(bool longSide, WrapperRun.Plan plan)
		{
			int lots = OpenLots();
			if (plan.Reopen && m_wrapPos != null && !m_wrapPos.Open) m_wrapPos.Open = true;
			var bar = new ExitBar();
			bar.High = Bars.High[0]; bar.Low = Bars.Low[0]; bar.Close = Bars.Close[0];
			bar.Tick = m_mkt.Tick; bar.Bpv = m_mkt.Bpv; bar.AtrTrail = m_mkt.AtrTrail > 0 ? m_mkt.AtrTrail : m_atrT; bar.Ema = m_ema;
			bar.TimeEt = gxExchangeTime(Bars.Time[0]); bar.BarMinutes = m_mkt.BarMinutes; bar.MinutesToNews = double.NaN;
			ExitDecision d = m_wrap.Manage(m_wrapPos, bar);
			PublishOpen(m_wrapPos.Stop);
			string kind = WrapperRun.ExitToSend(plan, d.Reason, m_wrapPos != null && m_wrapPos.GapThroughStop, m_wrapPos, lots);
			if (d.Reason != null)
			{
				if (kind == "market" || kind == "stop" || kind == "t1" || kind == "target")
					gxSendExit(d.Reason, m_wrapPos.GapThroughStop, m_wrapPos, longSide, lots);
				bool changed = m_exitReason != (d.Reason ?? "");
				gxNoteExit(d.Reason);
				m_exitReason = d.Reason ?? "";
				if (changed && traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, m_wrap.CloseLine(m_wrapPos, d.Reason, bar.Close, bar.Bpv, 0, "bar"));
				return;
			}
			m_exitReason = "";
			gxNoteExit("");
			if (d.PartialQty > 0 && traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, m_wrap.PartialLine(m_wrapPos, d.PartialQty, m_wrapPos.OpenQty));
			WorkingExit work = ExitSession.OrdersAfter(d, m_wrapPos, lots);
			if (work.Stop && (plan.WorkingStop || d.StopChanged || d.PartialQty > 0)) SendStop(longSide, work.StopQty);
			if (!plan.RestingT1) return;
			if (work.T1)
			{
				if (longSide) m_gxLT1.Send(m_wrapPos.T1Level, work.T1Qty); else m_gxST1.Send(m_wrapPos.T1Level, work.T1Qty);
			}
			if (m_wrap.FinalOn && !m_wrapPos.FinalSkipped && !double.IsNaN(m_wrapPos.FinalLevel))
			{
				int qf = lots; if (qf > lots) qf = lots;
				if (longSide) m_gxLT.Send(m_wrapPos.FinalLevel, qf); else m_gxST.Send(m_wrapPos.FinalLevel, qf);
			}
		}

		private int OpenLots()
		{
			try { int n = this.CurrentPosition.OpenLots; if (n > 0) return n; } catch (Exception) { }
			return Math.Abs(StrategyInfo.MarketPosition);
		}

		/// <summary>T-C2 (#216, Ettienne 2026-12-15: Error plus exception everywhere; Ettienne 2026-12-20, all signals: optionalCostFloor(1), a symbol
		/// with no cost row logs one Warning and no cost floor applies): the M-INSTR cost floor through the shared optionalCostFloor(1);
		/// any other unknown floor logs the Error and throws unknown-field:cost (it returned 0 before T-C2, so GX ran with no floor).</summary>
		private int FloorTicks()
		{
			return optionalCostFloor(1);
		}

		private void SendStop(bool longSide, int qty)
		{
			if (qty < 1 || m_wrapPos == null) return;
			if (longSide) m_gxLS.Send(m_wrapPos.Stop, qty); else m_gxSS.Send(m_wrapPos.Stop, qty);
		}

		private void PublishOpen(double stop)
		{
			if (Environment.ApplicationCode != EApplicationCode.Portfolio || m_wrapPos == null) return;
			try
			{
				MyPortfolioData[_PortKeys.GxStop] = stop;
				MyPortfolioData[_PortKeys.GxOwner] = "GX";
				int held = StrategyInfo.MarketPosition;
				double bpv = m_mkt.Bpv > 0 ? m_mkt.Bpv : 0;
				double risk = _PortArm.RiskOpen(held, StrategyInfo.AvgEntryPrice, Bars.Close[0], stop, bpv);
				MyPortfolioData[_PortKeys.RiskOpen] = risk;
				if (m_loggedStop != stop && traceOn(ETraceLevel.Journal))
					trace(ETraceLevel.Journal, "EXIT Journal: GX STOP-MOVE GX " + ExitSession.Px(m_loggedStop) + " -> " + ExitSession.Px(stop) + " pm.riskOpen $" + risk.ToString("0.00", CultureInfo.InvariantCulture));
				m_loggedStop = stop;
				double r = m_wrapPos.InitialRDollars;
				MyPortfolioData[_PortKeys.OpenR] = r > 0 ? this.CurrentPosition.OpenProfit / r : double.NaN;
				if (!m_wroteR)
				{
					double per = m_wrapPos.Qty > 0 ? r / m_wrapPos.Qty : r;
					MyPortfolioData[_PortKeys.RDollar] = per;
					MyPortfolioData[_PortKeys.RDollarW] = per;
					m_wroteR = true;
				}
			}
			catch (Exception ex)
			{
				trace(ETraceLevel.Error, "EXIT Error: GX portfolio write failed - " + ex.Message);
			}
		}

		private void Emit(System.Collections.Generic.List<string> log)
		{
			if (log == null) return;
			for (int i = 0; i < log.Count; i++)
			{
				string line = log[i];
				ETraceLevel lv = ETraceLevel.Info;
				if (line.IndexOf(" Error:", StringComparison.Ordinal) >= 0) lv = ETraceLevel.Error;
				else if (line.IndexOf(" Warning:", StringComparison.Ordinal) >= 0) lv = ETraceLevel.Warning;
				if (traceOn(lv)) trace(lv, line);
			}
			log.Clear();
		}
	}
}
#endif
