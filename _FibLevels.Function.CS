using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// ============================================================================================
// G0-F (specs/g0-fib-mtf-spec.md rev 1.5.5, PR-F1): Fibonacci level family and multi-timeframe confluence core.
// MC-free and shared by both hosts (Gate0Engine for _TestGate0 in PR-F2, _CustomSignal in PR-F3). No host is changed here.
// Three regions, extracted by the off-MC test suites (spec §9.1):
//   fib-core:  ratios, doubling ranges over hosted _PriceActionEngine instances (used, not edited), levels, leg calibration,
//                  FibRthBucket (Gate 0 RTH-anchored 60m), FibAtr5 (strategy 5m Wilder ATR14), FibClusterer, FibConfig + Validate.
//                  Needs _PriceActionEngine (EPivotTieRule, _Pivot) and _Gate0 (Gate0Bucket, Gate0Atr, Gate0Data1, EGate0BarUnit).
//   fib-feed:  FibHtfFeed: skip / feed one / replay of closed HTF bars, the daily release rule and the deferred publish.
//                  Needs only _MtfMath (the M-MTF closed rule).
//   fib-instr: FibInstrumentRules: asset class -> tie rule, roll handling, refusal. Needs EAssetClass (_InstrumentProfile).
// Rules: percent inputs are fractions 0..1 (FibMinLegPctl); enums are typed, ToString() is used for log output only and never
// parsed; every level price is Math.Round(x / tick) * tick (midpoint to even), the expression Gate 0 uses (spec §1.2).
// ============================================================================================
namespace PowerLanguage.Function
{
	// <fib-core>
	/// <summary>§1.1 typed ratio set (bits). Retracements R*, extensions X*.</summary>
	[Flags]
	public enum EFibRatio
	{
		None = 0,
		R236 = 1 << 0, R382 = 1 << 1, R500 = 1 << 2, R618 = 1 << 3, R786 = 1 << 4, R886 = 1 << 5,
		X1272 = 1 << 6, X1618 = 1 << 7, X2000 = 1 << 8, X2618 = 1 << 9
	}
	public enum EFibRatioSet { Standard = 0, Core = 1, StandardExt = 2, Wide = 3, Custom = 4 }
	public enum EFibRatioKind { Retracement = 0, Extension = 1 }
	/// <summary>§5.1 witness groups. FibTf1..4 = timeframe slots (one group per timeframe, all doubling ranges).</summary>
	public enum EFibWitness { FibTf1 = 0, FibTf2 = 1, FibTf3 = 2, FibTf4 = 3, VolumeProfile = 4, Vwap = 5, PriorDay = 6, Dvp = 7 }
	/// <summary>§5.5 which clusters qualify.</summary>
	public enum EFibConfMode { MtfOnly = 0, FibPlusFamily = 1, Any = 2 }
	/// <summary>§5.5 Gate-0 disjoint confluence types (mode Any): CONF_MTF, CONF_FIBFAM, CONF_MTF_FAM.</summary>
	public enum EFibConfType { None = 0, Mtf = 1, FibFam = 2, MtfFam = 3 }
	/// <summary>§8 FIB EMPTY reason (Warmup also covers "no complete A/B pair yet").</summary>
	public enum EFibEmpty { None = 0, Warmup = 1, Lookback = 2, MinLeg = 3 }
	/// <summary>§5.2 not-ready reasons of the confluence tolerance.</summary>
	public enum EFibConfSkip { None = 0, Atr5NaN = 1, Atr5Zero = 2 }
	/// <summary>§10.2 slot resolution unit (host maps the typed EResolution; every other member is Other).</summary>
	public enum EFibTfUnit { Other = 0, Minute = 1, Hour = 2, Day = 3 }

	/// <summary>§1.1 / §1.2 ratio values, kinds, presets and the level formula. No string lookups.</summary>
	public static class FibRatios
	{
		/// <summary>Every defined ratio in bit order (the emission order of a level set).</summary>
		public static readonly EFibRatio[] All = { EFibRatio.R236, EFibRatio.R382, EFibRatio.R500, EFibRatio.R618, EFibRatio.R786, EFibRatio.R886,
			EFibRatio.X1272, EFibRatio.X1618, EFibRatio.X2000, EFibRatio.X2618 };
		/// <summary>Union of every defined flag.</summary>
		public const int DefinedMask = (1 << 10) - 1;

		public static double Value(EFibRatio r)
		{
			switch (r)
			{
				case EFibRatio.R236: return 0.236;
				case EFibRatio.R382: return 0.382;
				case EFibRatio.R500: return 0.5;
				case EFibRatio.R618: return 0.618;
				case EFibRatio.R786: return 0.786;
				case EFibRatio.R886: return 0.886;
				case EFibRatio.X1272: return 1.272;
				case EFibRatio.X1618: return 1.618;
				case EFibRatio.X2000: return 2.0;
				case EFibRatio.X2618: return 2.618;
				default: throw new ArgumentOutOfRangeException("r", "FIB: not a single defined EFibRatio flag: " + (int)r);
			}
		}

		public static EFibRatioKind Kind(EFibRatio r)
		{
			switch (r)
			{
				case EFibRatio.R236: case EFibRatio.R382: case EFibRatio.R500: case EFibRatio.R618: case EFibRatio.R786: case EFibRatio.R886:
					return EFibRatioKind.Retracement;
				case EFibRatio.X1272: case EFibRatio.X1618: case EFibRatio.X2000: case EFibRatio.X2618:
					return EFibRatioKind.Extension;
				default: throw new ArgumentOutOfRangeException("r", "FIB: not a single defined EFibRatio flag: " + (int)r);
			}
		}

		/// <summary>Preset mask; Custom returns customMask unchanged (FibConfig.Validate refuses 0 and undefined bits).</summary>
		public static int Mask(EFibRatioSet set, int customMask)
		{
			const int standard = (int)(EFibRatio.R236 | EFibRatio.R382 | EFibRatio.R500 | EFibRatio.R618 | EFibRatio.R786);
			const int standardExt = standard | (int)(EFibRatio.X1272 | EFibRatio.X1618);
			switch (set)
			{
				case EFibRatioSet.Standard: return standard;
				case EFibRatioSet.Core: return (int)(EFibRatio.R382 | EFibRatio.R500 | EFibRatio.R618);
				case EFibRatioSet.StandardExt: return standardExt;
				case EFibRatioSet.Wide: return standardExt | (int)(EFibRatio.R886 | EFibRatio.X2000 | EFibRatio.X2618);
				case EFibRatioSet.Custom: return customMask;
				default: throw new ArgumentOutOfRangeException("set", "FIB: undefined EFibRatioSet " + (int)set);
			}
		}

		public static bool IsDefined(EFibRatioSet s) { return s >= EFibRatioSet.Standard && s <= EFibRatioSet.Custom; }

		/// <summary>Output only (FIB CONFIG ratios=...): the enum names of the set bits joined by '|'.</summary>
		public static string MaskText(int mask)
		{
			var sb = new StringBuilder();
			foreach (var r in All) if ((mask & (int)r) != 0) { if (sb.Length > 0) sb.Append('|'); sb.Append(r.ToString()); }
			return sb.Length == 0 ? "None" : sb.ToString();
		}

		/// <summary>§1.2: B newer anchor, A older; D = B - A. Retracement L(f) = B - f·D; extension E(f) = A + f·D (P-1).</summary>
		public static double Level(EFibRatio r, double a, double b)
		{
			double f = Value(r), d = b - a;
			return Kind(r) == EFibRatioKind.Retracement ? b - f * d : a + f * d;
		}

		/// <summary>§1.2 rounding, identical in both hosts and in Gate0 registerLevels.</summary>
		public static double Round(double x, double tick) { return Math.Round(x / tick) * tick; }
	}

	/// <summary>One confirmed swing (anchor pair) of doubling range j on one timeframe slot (§2.2, §10.3 FibRange).</summary>
	public sealed class FibSwingInfo
	{
		public int slot;            // 0-based timeframe slot (= (int)EFibWitness.FibTfN)
		public int range;           // 1..FibRanges
		public int strength;        // s_j
		public long rangeId;        // new id whenever the set is (re)created; never reused
		public bool up;             // up-leg when B is a high
		public double aPrice, bPrice;
		public DateTime aTime, bTime;            // extreme times of A and B
		public int aBar, bBar;                   // extreme bar numbers (the slot's own bar numbers)
		public DateTime bConfirmTime; public int bConfirmBar;
		public DateTime createdTime;             // time of the τ-bar on which this set was created (§2.3)
		public double atr;                       // ATR_τ (hosted engine SMA14) when created
		public double legAtr;                    // |D| / ATR_τ
		public int lagBars { get { return bConfirmBar - bBar; } }
		public FibSwingInfo Copy() { return (FibSwingInfo)MemberwiseClone(); }
	}

	/// <summary>One emitted Fibonacci level (struct: no per-bar allocation).</summary>
	public struct FibLevel
	{
		public int slot, range, strength; public long rangeId;
		public EFibRatio ratio; public EFibRatioKind kind;
		public double price;                     // rounded to the tick
		public bool up;
		public DateTime createdTime, aTime, bTime, bConfirmTime;
	}

	/// <summary>Static engine constants the spec fixes (never inputs).</summary>
	public static class FibConst
	{
		public const int AtrLength = 14, VolumeLength = 14, History = 50;   // §2.1 hosted engine config
		public const int LegCalibMin = 20;                                  // §2.4: percentile term off until n >= 20
		public const int MaxSlots = 4;                                      // Gate 0 uses 4 (15m/30m/60m/daily); strategies 3
		public const int StrategySlots = 3;
		public const int FibGroupMask = (1 << 4) - 1;                       // FibTf1..4 bits over EFibWitness
		public const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
		public static string Num(double x) { return x.ToString("0.######", CultureInfo.InvariantCulture); }
		public static string Time(DateTime t) { return t.ToString(TimeFormat, CultureInfo.InvariantCulture); }
	}

	/// <summary>Per-core settings (set in code by the host: Gate 0 constants or the strategy's FibConfig).</summary>
	public sealed class FibCoreSettings
	{
		public string[] slotLabels = { "15m", "30m", "60m", "D" };   // one per slot; output only
		public int pivot = 20, ranges = 3, lookMult = 8;
		public double minLegAtr = 1.5, minLegPctl = 0;
		public int legCalibN = 50;
		public int ratioMask = FibRatios.Mask(EFibRatioSet.StandardExt, 0);
		public double tick;
		public EPivotTieRule tieRule = EPivotTieRule.Strict;
		public int SlotCount { get { return slotLabels == null ? 0 : slotLabels.Length; } }
		/// <summary>§2.1 Keller doubling: s_j = FibPivot · 2^(j-1), j = 1..ranges.</summary>
		public int Strength(int j) { return pivot << (j - 1); }
	}

	/// <summary>One doubling range j on one timeframe: hosts a _PriceActionEngine (DV-5.1 pattern), applies the DV-5.2 anchor with
	/// endBar = the latest closed τ-bar, the lookback, the minimum leg and the optional leg percentile (§2.1–§2.4).</summary>
	internal sealed class FibRange
	{
		private readonly FibCore m_core;
		private readonly _PriceActionEngine m_pa;
		public readonly int slot, range, strength;
		private readonly int m_look;
		private FibSwingInfo m_cur;                         // null = empty
		public EFibEmpty Empty { get; private set; }
		private bool m_pairHigh; private long m_pairB, m_pairA;
		// §2.4 leg history (|D| / ATR_τ), last legCalibN pairs, a pair recorded once when its B first becomes the anchor
		private readonly double[] m_hist; private int m_histN, m_histStart;
		private bool m_lastRecValid; private bool m_lastRecHigh; private long m_lastRecSeq;
		private bool m_warmupLogged, m_calibLogged;
		private readonly double[] m_sort;
		public readonly FibLevel[] levels; public int levelCount;

		public FibRange(FibCore core, int slot, int range, FibCoreSettings s)
		{
			m_core = core; this.slot = slot; this.range = range; strength = s.Strength(range); m_look = s.lookMult * strength;
			var cfg = new PriceActionConfig
			{
				enabled = true, dataStream = slot + 1, pivotMode = EPivotMode.Fractal, layers = 1, minBreakoutLayer = 0, strength = strength,
				tieRule = s.tieRule, atrLength = FibConst.AtrLength, volumeLength = FibConst.VolumeLength, candles = false, history = FibConst.History
			};
			m_pa = new _PriceActionEngine { config = cfg, label = "FIB" + s.slotLabels[slot] + "S" + strength.ToString(CultureInfo.InvariantCulture) };
			string err = m_pa.Configure();
			if (err != null) throw new InvalidOperationException("FIB: hosted engine config invalid for tf=" + s.slotLabels[slot] + " r=" + range + ": " + err);
			int n = Math.Max(1, s.legCalibN);
			m_hist = new double[n]; m_sort = new double[n];
			levels = new FibLevel[FibRatios.All.Length];
			Empty = EFibEmpty.Warmup;
		}

		public FibSwingInfo Current { get { return m_cur; } }
		public bool IsWarm { get { return m_pa.IsWarm; } }
		public double Atr { get { return m_pa.Atr; } }
		public _Pivot LastHigh { get { return m_pa.LastHigh(0); } }
		public _Pivot LastLow { get { return m_pa.LastLow(0); } }
		public int HistoryCount { get { return m_histN; } }
		/// <summary>First τ-bar (1-based count since start or roll) on which a pivot can confirm: max(14, 2s+1) (T-F02).</summary>
		public int WarmupBars { get { return Math.Max(Math.Max(FibConst.AtrLength, FibConst.VolumeLength), 2 * strength + 1); } }

		/// <summary>§2.5: engine OnRoll (warm-up restarts, splice TR skipped), range cleared, leg history restarted. True when a set was retired.</summary>
		public bool OnRoll(DateTime t)
		{
			m_pa.OnRoll(t);
			m_histN = 0; m_histStart = 0; m_lastRecValid = false;
			bool had = m_cur != null;
			m_cur = null; levelCount = 0; Empty = EFibEmpty.Warmup;
			return had;
		}

		/// <summary>Feeds one closed τ-bar; returns true when the set of this range changed (new set or emptied).</summary>
		public bool Add(int barNumber, DateTime time, double o, double h, double l, double c, double v)
		{
			var s = m_core.Settings;
			if (!m_warmupLogged) { m_warmupLogged = true; m_core.Info("FIB WARMUP tf=" + s.slotLabels[slot] + " r=" + range + " need=" + WarmupBars); }
			if (!m_pa.Add(barNumber, time, o, h, l, c, v)) return false;
			return evaluate(barNumber, time);
		}

		private void pickAnchor(out _Pivot b, out _Pivot a)
		{
			a = null; b = null;
			_Pivot hi = m_pa.LastHigh(0), lo = m_pa.LastLow(0);
			if (hi == null && lo == null) return;
			if (hi == null) b = lo;
			else if (lo == null) b = hi;
			else if (hi.confirmBar != lo.confirmBar) b = hi.confirmBar > lo.confirmBar ? hi : lo;
			else if (hi.extremeBar != lo.extremeBar) b = hi.extremeBar > lo.extremeBar ? hi : lo;
			else b = hi;                                    // DV-5.2 tie order: later confirmBar, later extremeBar, then the high
			bool oppHigh = !b.isHigh; int n = m_pa.PivotCount(0, oppHigh);
			for (int k = 0; k < n; k++)
			{
				_Pivot p = oppHigh ? m_pa.High(0, k) : m_pa.Low(0, k);
				if (p == null || p.extremeBar >= b.extremeBar) continue;
				if (a == null || p.extremeBar > a.extremeBar) a = p;
			}
		}

		private bool evaluate(int t, DateTime time)
		{
			var s = m_core.Settings;
			double atr = m_pa.Atr;
			_Pivot b, a; pickAnchor(out b, out a);
			EFibEmpty reason = EFibEmpty.None; double legAtr = double.NaN;
			if (!m_pa.IsWarm || double.IsNaN(atr) || b == null || a == null) reason = EFibEmpty.Warmup;
			else if (t - b.extremeBar > m_look || t - a.extremeBar > m_look) reason = EFibEmpty.Lookback;   // inclusive: age == 8·s_j is inside
			else
			{
				double d = Math.Abs(b.price - a.price);
				legAtr = atr > 0 ? d / atr : double.NaN;
				// §2.4: recorded before the leg filter, once per B
				if (!(m_lastRecValid && m_lastRecHigh == b.isHigh && m_lastRecSeq == b.seq) && !double.IsNaN(legAtr))
				{
					record(legAtr); m_lastRecValid = true; m_lastRecHigh = b.isHigh; m_lastRecSeq = b.seq;
				}
				double thr = Math.Max(s.minLegAtr * atr, percentileThreshold(atr));
				if (!(d >= thr)) reason = EFibEmpty.MinLeg;
			}

			if (reason != EFibEmpty.None)
			{
				Empty = reason;
				if (m_cur == null) return false;
				m_core.Debug("FIB EMPTY tf=" + s.slotLabels[slot] + " r=" + range + " reason=" + reason.ToString());
				m_cur = null; levelCount = 0;
				return true;
			}
			Empty = EFibEmpty.None;
			if (m_cur != null && m_pairHigh == b.isHigh && m_pairB == b.seq && m_pairA == a.seq) return false;   // same set: no repaint
			m_pairHigh = b.isHigh; m_pairB = b.seq; m_pairA = a.seq;
			m_cur = new FibSwingInfo
			{
				slot = slot, range = range, strength = strength, rangeId = m_core.NextRangeId(), up = b.isHigh,
				aPrice = a.price, bPrice = b.price, aTime = a.extremeTime, bTime = b.extremeTime, aBar = a.extremeBar, bBar = b.extremeBar,
				bConfirmTime = b.confirmTime, bConfirmBar = b.confirmBar, createdTime = time, atr = atr, legAtr = legAtr
			};
			buildLevels(s);
			m_core.Journal("FIB RANGE tf=" + s.slotLabels[slot] + " r=" + range + " id=" + m_cur.rangeId + " dir=" + (m_cur.up ? "Up" : "Down")
				+ " aT=" + FibConst.Time(m_cur.aTime) + " bT=" + FibConst.Time(m_cur.bTime) + " confT=" + FibConst.Time(m_cur.bConfirmTime)
				+ " legAtr=" + FibConst.Num(legAtr) + " lagBars=" + m_cur.lagBars);
			return true;
		}

		private void buildLevels(FibCoreSettings s)
		{
			levelCount = 0;
			foreach (var r in FibRatios.All)
			{
				if ((s.ratioMask & (int)r) == 0) continue;
				levels[levelCount++] = new FibLevel
				{
					slot = slot, range = range, strength = strength, rangeId = m_cur.rangeId, ratio = r, kind = FibRatios.Kind(r),
					price = FibRatios.Round(FibRatios.Level(r, m_cur.aPrice, m_cur.bPrice), s.tick), up = m_cur.up,
					createdTime = m_cur.createdTime, aTime = m_cur.aTime, bTime = m_cur.bTime, bConfirmTime = m_cur.bConfirmTime
				};
			}
		}

		private void record(double x)
		{
			int cap = m_hist.Length;
			if (m_histN < cap) m_hist[(m_histStart + m_histN++) % cap] = x;
			else { m_hist[m_histStart] = x; m_histStart = (m_histStart + 1) % cap; }
		}

		/// <summary>§2.4: p = 0 -> 0; n under 20 -> 0 (FIB CALIB warming, once); else sorted ascending, rank ceil(p·n) clamped to 1..n, × ATR_τ.</summary>
		private double percentileThreshold(double atr)
		{
			var s = m_core.Settings;
			if (!(s.minLegPctl > 0)) return 0;
			if (m_histN < FibConst.LegCalibMin)
			{
				if (!m_calibLogged) { m_calibLogged = true; m_core.Info("FIB CALIB warming tf=" + s.slotLabels[slot] + " r=" + range); }
				return 0;
			}
			return LegPercentile(m_hist, m_histStart, m_histN, s.minLegPctl, m_sort) * atr;
		}

		/// <summary>Rank ceil(p·n) (1-based, clamped to 1..n) of the n values of a ring, ascending.</summary>
		internal static double LegPercentile(double[] ring, int start, int n, double p, double[] scratch)
		{
			for (int i = 0; i < n; i++) scratch[i] = ring[(start + i) % ring.Length];
			Array.Sort(scratch, 0, n);
			int rank = (int)Math.Ceiling(p * n);
			if (rank < 1) rank = 1; if (rank > n) rank = n;
			return scratch[rank - 1];
		}
	}

	/// <summary>The Fib core: timeframe slots × doubling ranges (§2), feeding, roll reset (§2.5) and the current level sets.
	/// Hosts feed closed τ-bars per slot (Gate 0: its own buckets; strategies: through FibHtfFeed) and call OnRoll at a roll.</summary>
	public sealed class FibCore
	{
		public readonly FibCoreSettings Settings;
		public Action<string> journal, info, debug;
		private readonly FibRange[][] m_slots;
		private long m_nextId;
		/// <summary>Increments whenever any set changes (new set, emptied, retired at a roll).</summary>
		public long Revision { get; private set; }

		public FibCore(FibCoreSettings settings)
		{
			if (settings == null) throw new ArgumentNullException("settings");
			if (!(settings.tick > 0)) throw new InvalidOperationException("FIB: tick must be > 0");
			if (settings.SlotCount < 1 || settings.SlotCount > FibConst.MaxSlots) throw new InvalidOperationException("FIB: 1.." + FibConst.MaxSlots + " timeframe slots, got " + settings.SlotCount);
			if (settings.ranges < 1 || settings.ranges > 4) throw new InvalidOperationException("FIB: ranges must be 1..4, got " + settings.ranges);
			Settings = settings;
			m_slots = new FibRange[settings.SlotCount][];
			for (int sl = 0; sl < m_slots.Length; sl++)
			{
				m_slots[sl] = new FibRange[settings.ranges];
				for (int j = 1; j <= settings.ranges; j++) m_slots[sl][j - 1] = new FibRange(this, sl, j, settings);
			}
		}

		internal void Journal(string s) { if (journal != null) journal(s); }
		internal void Info(string s) { if (info != null) info(s); }
		internal void Debug(string s) { if (debug != null) debug(s); }
		internal long NextRangeId() { return ++m_nextId; }

		public int SlotCount { get { return m_slots.Length; } }
		public int Ranges { get { return Settings.ranges; } }

		/// <summary>Feeds one closed τ-bar of a slot to every range engine of that slot (§3.2). True when any set changed.</summary>
		public bool Add(int slot, int barNumber, DateTime time, double o, double h, double l, double c, double v)
		{
			bool changed = false;
			foreach (var r in m_slots[slot]) changed |= r.Add(barNumber, time, o, h, l, c, v);
			if (changed) Revision++;
			return changed;
		}

		/// <summary>§2.5 A2-39 Reset: every hosted engine's OnRoll, ranges cleared, leg histories restarted.</summary>
		public void OnRoll(DateTime t)
		{
			bool changed = false;
			foreach (var sl in m_slots) foreach (var r in sl) changed |= r.OnRoll(t);
			if (changed) Revision++;
		}

		/// <summary>§10.3: current anchor pair of range (1..Ranges) in a slot; false when empty.</summary>
		public bool Range(int slot, int range, out FibSwingInfo s)
		{
			s = m_slots[slot][range - 1].Current;
			return s != null;
		}
		public EFibEmpty EmptyReason(int slot, int range) { return m_slots[slot][range - 1].Empty; }
		public double RangeAtr(int slot, int range) { return m_slots[slot][range - 1].Atr; }
		public int RangeHistoryCount(int slot, int range) { return m_slots[slot][range - 1].HistoryCount; }
		public _Pivot LastHigh(int slot, int range) { return m_slots[slot][range - 1].LastHigh; }
		public _Pivot LastLow(int slot, int range) { return m_slots[slot][range - 1].LastLow; }
		public int WarmupBars(int slot, int range) { return m_slots[slot][range - 1].WarmupBars; }

		/// <summary>Appends the current levels of one slot (all ranges, range order, ratio order).</summary>
		public void CollectLevels(int slot, List<FibLevel> into)
		{
			foreach (var r in m_slots[slot]) for (int i = 0; i < r.levelCount; i++) into.Add(r.levels[i]);
		}
		/// <summary>Appends the current levels of every slot.</summary>
		public void CollectLevels(List<FibLevel> into) { for (int sl = 0; sl < m_slots.Length; sl++) CollectLevels(sl, into); }
	}

	/// <summary>§3.1 (P-3) Gate-0 60m aggregator anchored at 09:30 ET: nominal ends 10:30, 11:30, ..., 15:30, then 16:00 (short).
	/// Fed with Eastern bar close times. Minute data: closes on the bar stamped exactly at the nominal end (PostBar rule). Tick data:
	/// closes when a bar of a later bucket arrives (PreBar rule) with time = the nominal end. A bucket still open at the session close
	/// (first non-RTH bar, next trading day's first bar, a roll bar, or Flush) is closed with time = the close time of the session's
	/// last RTH bar. isShort = the covered span (nominal start to the minute-ceiling of its last bar) is under 60 minutes.</summary>
	public sealed class FibRthBucket
	{
		public struct RthBar { public DateTime time, start, nominalEnd; public double o, h, l, c, v; public bool isShort; }
		public static readonly TimeSpan RthOpen = new TimeSpan(9, 30, 0), RthClose = new TimeSpan(16, 0, 0);
		public Action<RthBar> closed;
		private bool m_open; private DateTime m_start, m_end, m_last, m_day; private double m_o, m_h, m_l, m_c, m_v;

		public bool IsOpen { get { return m_open; } }
		/// <summary>Gate 0 IsRthTime: bar-end time in (09:30, 16:00].</summary>
		public static bool IsRth(TimeSpan t) { return t > RthOpen && t <= RthClose; }
		private static int indexOf(DateTime et)
		{
			int k = (int)Math.Ceiling((et.TimeOfDay - RthOpen).TotalMinutes / 60.0);
			return k < 1 ? 1 : k;
		}
		/// <summary>Nominal end of the RTH bucket holding a bar that closes at et: 09:30 + 60·k, capped at 16:00.</summary>
		public static DateTime EndOf(DateTime et)
		{
			DateTime end = et.Date + RthOpen + TimeSpan.FromMinutes(60 * indexOf(et)), cap = et.Date + RthClose;
			return end > cap ? cap : end;
		}
		/// <summary>Nominal start of that bucket: 09:30 + 60·(k-1).</summary>
		public static DateTime StartOf(DateTime et) { return et.Date + RthOpen + TimeSpan.FromMinutes(60 * (indexOf(et) - 1)); }

		/// <summary>Feeds one closed Data1 bar (Eastern close time et, its trading day; roll = first bar of a new contract).</summary>
		public void Add(DateTime et, DateTime tradingDay, double o, double h, double l, double c, double v, bool roll = false)
		{
			bool rth = IsRth(et.TimeOfDay);
			if (m_open && (!rth || tradingDay.Date != m_day || roll)) close(m_last);   // session close / next day / roll, before this bar
			if (!rth) return;
			DateTime end = EndOf(et);
			if (m_open && end != m_end) close(m_end);                                 // PreBar (tick data)
			if (!m_open) { m_open = true; m_end = end; m_start = StartOf(et); m_day = tradingDay.Date; m_o = o; m_h = h; m_l = l; m_v = 0; }
			if (h > m_h) m_h = h; if (l < m_l) m_l = l; m_c = c; m_v += v; m_last = et;
			if (et == m_end) close(m_end);                                              // PostBar (minute data)
		}

		/// <summary>Host-driven session close or end of data: closes an open bucket with the last RTH bar's time.</summary>
		public void Flush() { if (m_open) close(m_last); }

		private void close(DateTime time)
		{
			if (!m_open) return;
			m_open = false;
			DateTime covered = Gate0Bucket.EndOf(m_last, 1);
			if (covered > m_end) covered = m_end;
			var b = new RthBar { time = time, start = m_start, nominalEnd = m_end, o = m_o, h = m_h, l = m_l, c = m_c, v = m_v, isShort = covered - m_start < TimeSpan.FromMinutes(60) };
			if (closed != null) closed(b);
		}
	}

	/// <summary>§5.2 strategy-side tolerance ATR: RTH 5m buckets built from closed Data1 bars with the Gate0Bucket(5) rules
	/// (clock-aligned, RTH = bar-end in (09:30, 16:00]) fed to the Gate0Atr Wilder ATR14: the same classes and order Gate 0 uses
	/// for m_atr5 (PreBar flush on every bar, Add/PostBar on RTH bars, ResetPrev after the PreBar flush on a roll bar).
	/// Roll reset only when rollReset (futures: FibInstrumentRules.RollReset). Times are Eastern bar close times.</summary>
	public sealed class FibAtr5
	{
		public const int Length = 14, Minutes = 5;
		private readonly Gate0Bucket m_b = new Gate0Bucket(Minutes);
		private readonly Gate0Atr m_atr = new Gate0Atr(Length);
		private readonly bool m_rollReset;
		public FibAtr5(bool rollReset) { m_rollReset = rollReset; }
		/// <summary>Wilder ATR14 as of the last closed 5m RTH bucket; NaN until 14 buckets closed.</summary>
		public double Value { get { return m_atr.Value; } }
		/// <summary>Feeds one closed Data1 bar; returns true when a 5m bucket closed on it.</summary>
		public bool Bar(DateTime et, double o, double h, double l, double c, double v, bool roll)
		{
			bool closedAny = false; DateTime e; double bo, bh, bl, bc, bv;
			if (m_b.PreBar(et, out e, out bo, out bh, out bl, out bc, out bv)) { m_atr.Add(bh, bl, bc); closedAny = true; }
			if (roll && m_rollReset) m_atr.ResetPrev();
			if (FibRthBucket.IsRth(et.TimeOfDay))
			{
				m_b.Add(et, o, h, l, c, v);
				if (m_b.PostBar(et)) { m_atr.Add(m_b.h, m_b.l, m_b.c); closedAny = true; }
			}
			return closedAny;
		}
	}

	/// <summary>One cluster (§5.3, §5.4). Masks are bit sets over EFibWitness ordinals.</summary>
	public sealed class FibCluster
	{
		public double price, lo, hi;
		public int tfMask, famMask, tfCount, famCount, score, nRanges, size;
		public bool hasFib;
		public int WitnessMask { get { return tfMask | famMask; } }
	}

	/// <summary>§5.3 deterministic, weightless clustering (M-DVP DV-6.2): seed = max distinct groups F, then max members K, then min
	/// |P - ref|, then the lowest price; the cluster = every unclaimed candidate within tol (inclusive) of the seed. Output does not
	/// depend on candidate order. Reused buffers: no allocation per call once capacity is reached.</summary>
	public sealed class FibClusterer
	{
		private double[] m_price = new double[128]; private int[] m_group = new int[128]; private long[] m_range = new long[128];
		private bool[] m_claimed = new bool[128];
		private long[] m_rangeScratch = new long[128];
		private readonly List<FibCluster> m_clusters = new List<FibCluster>();
		public int CandidateCount { get; private set; }
		public int ClusterCount { get; private set; }
		public FibCluster At(int i) { return m_clusters[i]; }

		public void Clear() { CandidateCount = 0; ClusterCount = 0; }
		public static bool IsFib(EFibWitness g) { return g >= EFibWitness.FibTf1 && g <= EFibWitness.FibTf4; }

		/// <summary>Adds a candidate at its rounded price. rangeId: the Fib level's range id (diagnostic nRanges); ignored for witnesses.</summary>
		public void Add(double price, EFibWitness group, long rangeId)
		{
			if (double.IsNaN(price) || double.IsInfinity(price)) return;
			if (CandidateCount == m_price.Length)
			{
				int n = m_price.Length * 2;
				Array.Resize(ref m_price, n); Array.Resize(ref m_group, n); Array.Resize(ref m_range, n); Array.Resize(ref m_claimed, n); Array.Resize(ref m_rangeScratch, n);
			}
			m_price[CandidateCount] = price; m_group[CandidateCount] = (int)group; m_range[CandidateCount] = IsFib(group) ? rangeId : -1; CandidateCount++;
		}

		/// <summary>Inclusive tolerance test, rounding-safe (as DV-6.2 Within).</summary>
		public static bool Within(double a, double b, double tol) { return Math.Abs(a - b) <= tol * (1 + 1e-12); }
		internal static int Bits(int m) { int c = 0; while (m != 0) { c += m & 1; m >>= 1; } return c; }

		/// <summary>Clusters every candidate; returns the cluster count (0 when tol is not > 0; callers use FibConfluence.Tolerance).</summary>
		public int Cluster(double tol, double refPx)
		{
			ClusterCount = 0;
			int n = CandidateCount;
			for (int i = 0; i < n; i++) m_claimed[i] = false;
			if (!(tol > 0) || double.IsInfinity(tol)) return 0;
			while (true)
			{
				int seed = -1, bF = -1, bK = -1; double bD = 0, bP = 0;
				for (int c = 0; c < n; c++)
				{
					if (m_claimed[c]) continue;
					int mask = 0, k = 0; double pc = m_price[c];
					for (int j = 0; j < n; j++) if (!m_claimed[j] && Within(m_price[j], pc, tol)) { mask |= 1 << m_group[j]; k++; }
					int f = Bits(mask); double d = Math.Abs(pc - refPx);
					bool better = seed < 0 || f > bF || (f == bF && (k > bK || (k == bK && (d < bD || (d == bD && pc < bP)))));
					if (better) { seed = c; bF = f; bK = k; bD = d; bP = pc; }
				}
				if (seed < 0) break;
				if (ClusterCount == m_clusters.Count) m_clusters.Add(new FibCluster());
				var cl = m_clusters[ClusterCount++];
				double ps = m_price[seed]; int gm = 0, size = 0, nr = 0; double lo = ps, hi = ps;
				for (int j = 0; j < n; j++)
				{
					if (m_claimed[j] || !Within(m_price[j], ps, tol)) continue;
					m_claimed[j] = true; size++; gm |= 1 << m_group[j];
					if (m_price[j] < lo) lo = m_price[j]; if (m_price[j] > hi) hi = m_price[j];
					long rid = m_range[j];
					if (rid >= 0)
					{
						bool seen = false; for (int q = 0; q < nr; q++) if (m_rangeScratch[q] == rid) { seen = true; break; }
						if (!seen) m_rangeScratch[nr++] = rid;
					}
				}
				cl.price = ps; cl.lo = lo; cl.hi = hi; cl.size = size; cl.nRanges = nr;
				cl.tfMask = gm & FibConst.FibGroupMask; cl.famMask = gm & ~FibConst.FibGroupMask;
				cl.tfCount = Bits(cl.tfMask); cl.famCount = Bits(cl.famMask); cl.score = cl.tfCount + cl.famCount; cl.hasFib = cl.tfCount > 0;
			}
			return ClusterCount;
		}

		/// <summary>§10.3 FibScoreAt: distinct witness groups (Fib and non-Fib) within tol of a price, without clustering.</summary>
		public int ScoreAt(double price, double tol)
		{
			if (!(tol > 0)) return 0;
			int mask = 0;
			for (int j = 0; j < CandidateCount; j++) if (Within(m_price[j], price, tol)) mask |= 1 << m_group[j];
			return Bits(mask);
		}
	}

	/// <summary>§5.2 tolerance, §5.5 qualification table and Gate-0 types, §10.2 near filter.</summary>
	public static class FibConfluence
	{
		/// <summary>tol = tolAtr · ATR5; skip = Atr5NaN / Atr5Zero when no clustering may happen (no tick floor, P-5).</summary>
		public static double Tolerance(double tolAtr, double atr5, out EFibConfSkip skip)
		{
			if (double.IsNaN(atr5)) { skip = EFibConfSkip.Atr5NaN; return double.NaN; }
			if (!(atr5 > 0)) { skip = EFibConfSkip.Atr5Zero; return double.NaN; }
			skip = EFibConfSkip.None; return tolAtr * atr5;
		}

		/// <summary>§5.5: at least one Fib member and score >= minScore, then the mode table.</summary>
		public static bool Qualifies(FibCluster c, EFibConfMode mode, int minScore)
		{
			if (c == null || !c.hasFib || c.score < minScore) return false;
			switch (mode)
			{
				case EFibConfMode.MtfOnly: return c.tfCount >= 2;
				case EFibConfMode.FibPlusFamily: return c.tfCount >= 1 && c.famCount >= 1;
				case EFibConfMode.Any: return c.tfCount >= 2 || c.famCount >= 1;
				default: return false;
			}
		}

		/// <summary>§5.5 Gate-0 disjoint types: CONF_MTF (tf >= 2, fam = 0), CONF_FIBFAM (tf = 1, fam >= 1), CONF_MTF_FAM (tf >= 2, fam >= 1).</summary>
		public static EFibConfType ConfType(int tfCount, int famCount)
		{
			if (tfCount >= 2) return famCount >= 1 ? EFibConfType.MtfFam : EFibConfType.Mtf;
			if (tfCount == 1 && famCount >= 1) return EFibConfType.FibFam;
			return EFibConfType.None;
		}

		/// <summary>§5.5 report-only CONF_NOFIB: a cluster of the witness list alone with famCount >= 2.</summary>
		public static bool QualifiesNoFib(FibCluster c) { return c != null && !c.hasFib && c.famCount >= 2; }

		/// <summary>§10.2 FibNearAtr (strategies only): |price - lastClose| at most nearAtr · ATR5 (inclusive). False while ATR5 is not usable.</summary>
		public static bool Near(double price, double lastClose, double nearAtr, double atr5)
		{
			if (!(atr5 > 0) || double.IsNaN(price) || double.IsNaN(lastClose)) return false;
			return FibClusterer.Within(price, lastClose, nearAtr * atr5);
		}

		/// <summary>§8 FIB CONF skip line on a change of the not-ready state (null when unchanged). The usable-again line has reason=None.</summary>
		public static string SkipTransition(ref EFibConfSkip last, EFibConfSkip now, double atr5)
		{
			if (now == last) return null;
			last = now;
			return "FIB CONF skip reason=" + now.ToString() + " atr5=" + FibConst.Num(atr5);
		}
	}

	/// <summary>One strategy stream as the host sees it (typed facts from BarsOfData(ds).Info.Resolution).</summary>
	public struct FibStreamFacts
	{
		public int ds; public bool regular; public EFibTfUnit unit; public long size;
		public FibStreamFacts(int ds, bool regular, EFibTfUnit unit, long size) { this.ds = ds; this.regular = regular; this.unit = unit; this.size = size; }
		/// <summary>§10.2 duration key: Minute size, Hour 60·size (so Minute 60 == Hour 1); Day counts sessions in its own domain.</summary>
		public long DurationKey { get { return unit == EFibTfUnit.Minute ? size : unit == EFibTfUnit.Hour ? 60 * size : unit == EFibTfUnit.Day ? 1000000000L + size : -1; } }
	}

	/// <summary>What FibConfig.Validate needs from the strategy host (all typed; labels are for messages only).</summary>
	public sealed class FibHostFacts
	{
		public bool data1Regular; public EGate0BarUnit data1Unit; public long data1Size; public string data1Label = "";
		public int[] htfStreams = new int[0];
		public FibStreamFacts[] streams = new FibStreamFacts[0];   // facts of the chart's streams (looked up by ds)
		/// <summary>Bits over EFibWitness of the non-Fib witness groups this base provides AND whose FibWitness* input is on.</summary>
		public int nonFibGroups;
	}

	/// <summary>Raised by FibConfig.Check after the Error line is written.</summary>
	public sealed class FibConfigException : InvalidOperationException { public FibConfigException(string m) : base(m) { } }

	/// <summary>§10.2 strategy Fib configuration (internal engine config set from individual native [Input]s in code; never an [Input]).
	/// Defaults are the spec's (P-items in §12). The percent input FibMinLegPctl is a fraction 0..1.</summary>
	public sealed class FibConfig
	{
		public bool enabled;
		public int stream1 = 2, stream2 = 3, stream3 = 4;           // P-18; 0 = off for stream2/3 (rev 1.5.4)
		public int pivot = 20, ranges = 3, lookMult = 8;            // P-11, P-28
		public double minLegAtr = 1.5, minLegPctl = 0;              // P-6
		public int legCalibN = 50;                                  // P-22 (constant, not an input)
		public EFibRatioSet ratioSet = EFibRatioSet.StandardExt;    // P-12
		public int ratioMask = 0;                                   // P-21, read only when Custom
		public EFibConfMode mode = EFibConfMode.Any;                // P-17
		public double tolAtr = 0.30;                                // P-5
		public int minScore = 2;                                    // P-15, P-30 (2..8)
		public double nearAtr = 6.0;                                // P-16
		public bool witnessVp = true, witnessVwap = true, witnessPriorDay = true, witnessDvp = false;   // P-20

		public const string Data1Message = "FIB: Fib strategies need 1-minute or finer Data1 (Tick 1, N-second with N dividing 60, Regular Minute 1); ";
		public const string Stream1Required = "FIB: FibStream1 is required; FibStream1 is 0";
		public const string DuplicateTimeframe = "Fib streams: duplicate timeframe";
		public const string NoNonFibGroup = "no non-Fib witness group available on this base";

		/// <summary>Stream of a strategy slot (0..2); 0 = off.</summary>
		public int Stream(int slot) { return slot == 0 ? stream1 : slot == 1 ? stream2 : slot == 2 ? stream3 : 0; }
		/// <summary>Active slots (rev 1.5.4: direct mapping, an off slot stays empty); tfCount can only count these.</summary>
		public int ActiveSlots { get { int n = 0; for (int i = 0; i < FibConst.StrategySlots; i++) if (Stream(i) != 0) n++; return n; } }
		public int EffectiveRatioMask { get { return FibRatios.IsDefined(ratioSet) ? FibRatios.Mask(ratioSet, ratioMask) : 0; } }

		/// <summary>Every violation joined in one message, or null (no clamping). Null when not enabled.</summary>
		public string Validate(FibHostFacts f)
		{
			if (!enabled) return null;
			if (f == null) return "FIB: FibConfig invalid: host facts missing";
			var e = new List<string>();
			string d1 = Gate0Data1.Check(f.data1Regular, f.data1Unit, f.data1Size, f.data1Label ?? "");
			if (d1 != null) e.Add(Data1Message + d1);
			if (stream1 == 0) e.Add(Stream1Required);
			var seen = new List<FibStreamFacts>();
			for (int slot = 0; slot < FibConst.StrategySlots; slot++)
			{
				int ds = Stream(slot); string name = "FibStream" + (slot + 1);
				if (ds == 0) continue;
				if (ds < 2) { e.Add(name + "=" + ds + " (0 = off, else >= 2)"); continue; }
				bool dup = false; foreach (var q in seen) if (q.ds == ds) dup = true;
				if (dup) { e.Add(name + "=" + ds + " is used by another Fib stream"); continue; }
				if (Array.IndexOf(f.htfStreams ?? new int[0], ds) < 0) e.Add(name + "=" + ds + " is not listed in HtfStreams");
				bool found = false; FibStreamFacts sf = default(FibStreamFacts);
				if (f.streams != null) foreach (var q in f.streams) if (q.ds == ds) { sf = q; found = true; break; }
				if (!found) { e.Add(name + "=" + ds + " is not a data stream of this chart"); continue; }
				bool resOk = sf.regular && ((sf.unit == EFibTfUnit.Minute && sf.size >= 15) || (sf.unit == EFibTfUnit.Hour && sf.size >= 1) || (sf.unit == EFibTfUnit.Day && sf.size >= 1));
				if (!resOk) e.Add(name + "=" + ds + " must be a Regular stream of 15 minutes or longer (Minute >= 15, Hour or Day); it is " + (sf.regular ? "Regular " : "non-Regular ") + sf.unit.ToString() + " " + sf.size);
				else foreach (var q in seen) if (q.DurationKey == sf.DurationKey) { e.Add(DuplicateTimeframe + " (" + name + "=" + ds + " and Data" + q.ds + ")"); break; }
				seen.Add(sf);
			}
			if (pivot < 2 || pivot > 100) e.Add("FibPivot=" + pivot + " (2..100)");
			if (ranges < 1 || ranges > 4) e.Add("FibRanges=" + ranges + " (1..4)");
			if (lookMult < 2 || lookMult > 20) e.Add("FibLookMult=" + lookMult + " (2..20)");
			if (!(minLegAtr >= 0) || double.IsInfinity(minLegAtr)) e.Add("FibMinLegAtr=" + FibConst.Num(minLegAtr) + " (>= 0)");
			if (!(minLegPctl >= 0 && minLegPctl < 1)) e.Add("FibMinLegPctl=" + FibConst.Num(minLegPctl) + " (fraction 0 <= x < 1)");
			if (legCalibN < FibConst.LegCalibMin) e.Add("legCalibN=" + legCalibN + " (>= " + FibConst.LegCalibMin + ")");
			if (!FibRatios.IsDefined(ratioSet)) e.Add("FibRatioSet=" + (int)ratioSet + " (undefined)");
			else if (ratioSet == EFibRatioSet.Custom && (ratioMask == 0 || (ratioMask & ~FibRatios.DefinedMask) != 0))
				e.Add("FibRatioMask=" + ratioMask + " (Custom needs a non-zero mask of defined EFibRatio bits, 1.." + FibRatios.DefinedMask + ")");
			if (mode < EFibConfMode.MtfOnly || mode > EFibConfMode.Any) e.Add("FibConfMode=" + (int)mode + " (undefined)");
			else if (mode == EFibConfMode.FibPlusFamily && (f.nonFibGroups & ~FibConst.FibGroupMask) == 0) e.Add("FibConfMode=FibPlusFamily: " + NoNonFibGroup);
			if (!(tolAtr > 0 && tolAtr <= 1)) e.Add("FibConfTolAtr=" + FibConst.Num(tolAtr) + " (0 < x <= 1)");
			if (minScore < 2 || minScore > 8) e.Add("FibConfMinScore=" + minScore + " (2..8)");
			if (!(nearAtr > 0) || double.IsInfinity(nearAtr)) e.Add("FibNearAtr=" + FibConst.Num(nearAtr) + " (> 0)");
			return e.Count == 0 ? null : string.Join(" | ", e);
		}

		/// <summary>rev 1.5.5: Warning text when MtfOnly has fewer than 2 active slots (null otherwise). The run continues.</summary>
		public string MtfOnlyWarning()
		{
			if (!enabled || mode != EFibConfMode.MtfOnly || ActiveSlots >= 2) return null;
			return "FIB WARN mode=MtfOnly activeSlots=" + ActiveSlots + " : fewer than 2 active Fib slots, no cluster can qualify";
		}

		/// <summary>Validate; on failure write the one Error line, then throw FibConfigException. Then writes the MtfOnly Warning, if any.</summary>
		public void Check(FibHostFacts f, Action<string> error, Action<string> warning)
		{
			string err = Validate(f);
			if (err != null) { if (error != null) error(err); throw new FibConfigException(err); }
			string w = MtfOnlyWarning();
			if (w != null && warning != null) warning(w);
		}

		/// <summary>Core settings for the strategy slots (labels from the host's resolutions; tick and tie rule from M-INSTR).</summary>
		public FibCoreSettings CoreSettings(double tick, EPivotTieRule tie, string[] slotLabels)
		{
			return new FibCoreSettings { slotLabels = slotLabels, pivot = pivot, ranges = ranges, lookMult = lookMult, minLegAtr = minLegAtr, minLegPctl = minLegPctl,
				legCalibN = legCalibN, ratioMask = EffectiveRatioMask, tick = tick, tieRule = tie };
		}
	}
	/// <summary>§5.1.2 strategy witness levels, filled by the host's fibWitnesses hook on each Data1 closed bar. Non-Fib groups only
	/// (VolumeProfile, Vwap, PriorDay, Dvp); NaN, infinite, &lt;= 0 and "not seen yet" (0) prices are skipped. Prices are rounded to the
	/// tick (§1.2) when tick &gt; 0. Arrays grow once and are reused (no per-bar allocation).</summary>
	public sealed class FibWitnessList
	{
		private double[] m_price = new double[32]; private EFibWitness[] m_group = new EFibWitness[32];
		public double tick;
		public int Count { get; private set; }
		public double Price(int i) { return m_price[i]; }
		public EFibWitness Group(int i) { return m_group[i]; }
		public void Clear() { Count = 0; }
		/// <summary>Adds one witness level; false when skipped (a Fib group, or a price that is NaN, infinite or &lt;= 0).</summary>
		public bool Add(EFibWitness group, double price)
		{
			if (FibClusterer.IsFib(group) || group < EFibWitness.FibTf1 || group > EFibWitness.Dvp) return false;
			if (double.IsNaN(price) || double.IsInfinity(price) || !(price > 0)) return false;
			if (Count == m_price.Length) { Array.Resize(ref m_price, Count * 2); Array.Resize(ref m_group, Count * 2); }
			m_price[Count] = tick > 0 ? FibRatios.Round(price, tick) : price; m_group[Count] = group; Count++;
			return true;
		}
		/// <summary>Drops every entry of one group (the futures base replaces the base VP entries with PriorRthProfile, §5.1.2).</summary>
		public int RemoveGroup(EFibWitness group)
		{
			int k = 0;
			for (int i = 0; i < Count; i++) if (m_group[i] != group) { m_price[k] = m_price[i]; m_group[k] = m_group[i]; k++; }
			int removed = Count - k; Count = k; return removed;
		}
		/// <summary>Bits over EFibWitness of the groups present.</summary>
		public int GroupMask { get { int m = 0; for (int i = 0; i < Count; i++) m |= 1 << (int)m_group[i]; return m; } }
		/// <summary>Same rounded (group, price) entries in the same order (the host re-clusters only when the witness set changed, §7.3).</summary>
		public bool SameAs(FibWitnessList o)
		{
			if (o == null || o.Count != Count) return false;
			for (int i = 0; i < Count; i++) if (o.m_group[i] != m_group[i] || o.m_price[i] != m_price[i]) return false;
			return true;
		}
		public void CopyFrom(FibWitnessList o)
		{
			Clear(); tick = o.tick;
			for (int i = 0; i < o.Count; i++)
			{
				if (Count == m_price.Length) { Array.Resize(ref m_price, Count * 2); Array.Resize(ref m_group, Count * 2); }
				m_price[Count] = o.m_price[i]; m_group[Count] = o.m_group[i]; Count++;
			}
		}
	}
	// </fib-core>

	// <fib-feed>
	public enum EFibFeedAction { Skip = 0, FeedOne = 1, Replay = 2 }

	/// <summary>Bars to feed on one Data1 call: first..last (oldest first); dropped = missed closed bars older than the host can read.</summary>
	public struct FibFeedPlan
	{
		public EFibFeedAction action; public int first, last, dropped;
		public int Count { get { return action == EFibFeedAction.Skip ? 0 : last - first + 1; } }
	}

	/// <summary>§3.2 strategy feed of the Fib streams (T-F10, T-F22). Per slot it remembers the last fed bar number m and plans
	/// skip (n at most m), feed one (n = m + 1) or replay (n above m + 1, oldest first), so each bar number is fed exactly once.
	/// Intraday n = CurrentBar - HtfClosedIndex (M-MTF closed rule, ClosedBarNumber). Daily n follows the §2.3 release rule (DailyReleased).
	/// Deferred publish: a revision produced on Data1 call k is held and published at the start of call k+1 (BeginCall).</summary>
	public sealed class FibHtfFeed
	{
		private readonly int[] m_last;
		private bool m_hasPending; private long m_pending, m_published = -1;

		public FibHtfFeed(int slots) { m_last = new int[slots]; }
		/// <summary>Last bar number fed in a slot (0 = none yet; MC bar numbers start at 1).</summary>
		public int LastFed(int slot) { return m_last[slot]; }

		/// <summary>M-MTF closed rule: bar number of the newest closed HTF bar (Close, or None stamped at or before the Data1 time).</summary>
		public static int ClosedBarNumber(int currentBar, bool statusClose, bool statusNone, DateTime htfTime0, DateTime data1Time)
		{
			return currentBar - _MtfMath.ClosedIndex(statusClose, statusNone, htfTime0, data1Time, 0);
		}

		/// <summary>§2.3 release rule (B-R51-1): daily k is released when daily k+1 exists (bar existence: k at most currentBar - 1); on a
		/// Globex-keyed host the newest daily is also released once a Data1 bar of a later trading day has arrived. Returns the newest
		/// released daily bar number (never the forming one). Keys are tradingDayKey values (date part used).</summary>
		public static int DailyReleased(int currentBar, bool globexKeyed, DateTime data1TradingDay, DateTime newestDailyTradingDay)
		{
			return globexKeyed && data1TradingDay.Date > newestDailyTradingDay.Date ? currentBar : currentBar - 1;
		}

		/// <summary>Plans the bars to feed for newest closed (or released) bar number n; maxBack = closed bars before n the host can read.</summary>
		public FibFeedPlan Plan(int slot, int n, int maxBack)
		{
			int m = m_last[slot];
			var p = new FibFeedPlan();
			if (n <= m || n < 1) { p.action = EFibFeedAction.Skip; p.first = p.last = n; return p; }
			int first = m + 1, floor = n - Math.Max(0, maxBack);
			if (floor < 1) floor = 1;
			if (first < floor) { p.dropped = floor - first; first = floor; }
			p.first = first; p.last = n; p.action = first == n ? EFibFeedAction.FeedOne : EFibFeedAction.Replay;
			return p;
		}

		/// <summary>Records that bar number n of a slot was fed. Throws when n is not newer than the last fed bar (each bar fed exactly once).</summary>
		public void Fed(int slot, int n)
		{
			if (n <= m_last[slot]) throw new InvalidOperationException("FIB feed: bar " + n + " of slot " + slot + " fed twice or out of order (last " + m_last[slot] + ")");
			m_last[slot] = n;
		}

		/// <summary>Call at the start of every Data1 closed-bar call: publishes the revision held from the previous call. True when it did.</summary>
		public bool BeginCall()
		{
			if (!m_hasPending) return false;
			m_hasPending = false; m_published = m_pending; return true;
		}
		/// <summary>The core's revision after feeding on this call; held until the next call when it differs from the published one.</summary>
		public void Hold(long revision)
		{
			m_pending = revision; m_hasPending = revision != m_published;
		}
		public long Published { get { return m_published; } }
		public bool HasPending { get { return m_hasPending; } }
	}
	// </fib-feed>

	// <fib-instr>
	/// <summary>§6 (P-23) asset class rules: Future -> LeftInclusive (the _VolumeProfileFuturesBase Futures preset) with roll reset;
	/// Stock / SpotFx -> Strict (Library preset), no roll handling; Index / Crypto / Unsupported -> refused (the host calls
	/// InstrumentError.Fail with Engine, RefusalReason and Action).</summary>
	public static class FibInstrumentRules
	{
		public const string Engine = "FIB";
		public const string Action = "use a futures, stock or FX chart";
		public const string NullProfileError = "FIB: instrument profile unavailable (InstrumentConfig.enabled is false); G0-F needs the profile for class and tick";

		public static bool Supported(EAssetClass c) { return c == EAssetClass.Future || c == EAssetClass.Stock || c == EAssetClass.SpotFx; }
		/// <summary>Null when supported, else the refusal reason.</summary>
		public static string RefusalReason(EAssetClass c)
		{
			return Supported(c) ? null : "asset class " + c.ToString() + " is not supported by the G0-F Fib engine (futures, stocks and spot FX only)";
		}
		public static EPivotTieRule TieRule(EAssetClass c)
		{
			switch (c)
			{
				case EAssetClass.Future: return EPivotTieRule.LeftInclusive;
				case EAssetClass.Stock: case EAssetClass.SpotFx: return EPivotTieRule.Strict;
				default: throw new ArgumentOutOfRangeException("c", "FIB: " + RefusalReason(c));
			}
		}
		/// <summary>Roll reset of the hosted engines and the strategy 5m ATR: futures only.</summary>
		public static bool RollReset(EAssetClass c) { return c == EAssetClass.Future; }

		/// <summary>§3.2 (P-4, P-27) FIB CONFIG session label of one stream, from its profile's sessions in exchange time: RTH when every session
		/// spans exactly the profile's RTH window, Other when sessions exist but differ, Unknown when the profile or its sessions are not
		/// available (e.g. a StartCalc profile, before the first bar fills the sessions). Label only.</summary>
		public static string SessionLabel(InstrumentProfile p)
		{
			if (p == null || p.exchangeSessions == null || p.exchangeSessions.Length == 0 || p.exchangeRth == null) return "Unknown";
			foreach (_MtfMath.Session x in p.exchangeSessions)
				if (x.StartTime != p.exchangeRth.start || x.EndTime != p.exchangeRth.end) return "Other";
			return "RTH";
		}
	}
	// </fib-instr>
}
