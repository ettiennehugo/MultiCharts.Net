// IND-03 tests (specs/indicators/03-fibonacci-lattice-indicator.md §10.1 FIB-T1..FIB-T12) plus full IND-03 lifecycles (DvpLattice, G0FibMtf,
// Both) on the multi-stream McStubs harness (IndicatorObject.TestStreams: Data2 15-minute, Data3 30-minute, Data4 Daily).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Indicator;

namespace IndicatorDrawTests
{
	/// <summary>A higher-timeframe stub fed from Data1 minutes: the bar containing t is stamped with its bucket end; Status Close on the bucket's
	/// last Data1 bar, None while it forms (the MC shape the closed-bar rule guards against).</summary>
	sealed class HtfStub
	{
		public readonly BarsStub B = new BarsStub();
		public readonly int Minutes;
		public int Closed;
		public HtfStub(int minutes, bool daily) { Minutes = minutes; Charts.Es(B, minutes); if (daily) B.Info.Resolution = new Resolution(EResolution.Day, 1); }
		public void On(DateTime t, double p)
		{
			DateTime end = t.Date.AddMinutes(Math.Ceiling(t.TimeOfDay.TotalMinutes / Minutes) * Minutes);
			if (B.Time.Data.Count == 0 || B.Time[0] != end) Charts.Add(B, end, p, p + 0.5, p - 0.5, p, 100);
			else { int n = B.Time.Data.Count - 1; B.High.Data[n] = Math.Max(B.High.Data[n], p + 0.5); B.Low.Data[n] = Math.Min(B.Low.Data[n], p - 0.5); B.Close.Data[n] = p; B.Volume.Data[n] += 100; }
			B.Status = t == end ? EBarState.Close : EBarState.None;
			if (t == end) Closed++;
		}
	}

	/// <summary>Drives _IND_03_FibonacciLattice off MultiCharts.</summary>
	sealed class Harness03 : _IND_03_FibonacciLattice
	{
		public Harness03() : base(null) { Create(); }
		public BarsStub B { get { return Bars; } }
		public OutputStub Out { get { return (OutputStub)Output; } }
		public ChartCustomDrawStub Reg { get { return (ChartCustomDrawStub)ChartCustomDraw; } }
		public readonly List<HtfStub> Htf = new List<HtfStub>();
		public int I;
		public void AddHtf(int ds, int minutes, bool daily = false) { var s = new HtfStub(minutes, daily); Htf.Add(s); TestStreams[ds] = s.B; }
		public void Start() { StartCalc(); }
		public void Stop() { StopCalc(); }
		public void Kill() { Destroy(); }
		public void Last() { Bars.LastBarOnChart = true; }
		public void Next(DateTime t, double scale = 1)
		{
			double p = 6000 + (Charts.Price(I++) - 6000) * scale, q = 6000 + (Charts.Price(I) - 6000) * scale;
			p = Math.Round(p * 4) / 4; q = Math.Round(q * 4) / 4;
			foreach (HtfStub s in Htf) s.On(t, q);
			Charts.Add(Bars, t, p, Math.Max(p, q) + 0.5, Math.Min(p, q) - 0.5, q, 200 + (I * 37) % 300);
			CalcBar();
		}
		public Graphics Paint(EDrawPhases ph, FakeEnv env)
		{
			var g = new Graphics();
			((IChartCustomDrawer)this).Draw(new DrawContext { graphics = g, DrawRect = new RectangleF(0, 0, 4000, 400), FullRect = new RectangleF(0, 0, 4000, 400), Environment = env, FinalDraw = false }, ph);
			return g;
		}
	}

	static partial class Program
	{
		static Harness03 RunFib(EFibLatticeModeAlias mode, int data1Min, DateTime from, DateTime to, Action<Harness03> cfg = null, double scale = 1)
		{
			var h = new Harness03();
			Charts.Es(h.B, data1Min);
			h.LatticeMode = (_IND_03_FibonacciLattice.EFibLatticeMode)(int)mode;
			if (mode != EFibLatticeModeAlias.DvpLattice) { h.AddHtf(2, 15); h.AddHtf(3, 30); h.FibStream3 = 0; h.FibPivot = 3; }
			if (cfg != null) cfg(h);
			h.Start();
			var times = Charts.EsTimes(from, to, data1Min).ToList();
			for (int i = 0; i < times.Count; i++) { if (i == times.Count - 1) h.Last(); h.Next(times[i], scale); }
			return h;
		}

		enum EFibLatticeModeAlias { DvpLattice = 0, G0FibMtf = 1, Both = 2 }

		static Ind03DvpRec FRec(DateTime t, params double[] rangeFPrice)
		{
			var r = new Ind03DvpRec { Time = t, Atr = 2, Close = 100 };
			if (rangeFPrice == null) return r;
			var l = new List<Ind03Level>();
			for (int i = 0; i < rangeFPrice.Length; i += 3) l.Add(new Ind03Level { Range = (int)rangeFPrice[i], F = rangeFPrice[i + 1], Price = rangeFPrice[i + 2] });
			r.Levels = l.ToArray();
			return r;
		}

		static CustomDrawChunkStore<Ind03DvpRec>.View Store03(IEnumerable<Ind03DvpRec> rs)
		{
			var s = new CustomDrawChunkStore<Ind03DvpRec>(4);
			foreach (var r in rs) s.Append(r);
			s.Publish();
			return s.Snapshot();
		}

		// ---------------------------------------------------------------- FIB-T1 / FIB-T2
		static void FIBT1_Ratios()
		{
			double[] expect = { 0, .22, .5, .62, .71, .786, .886, 1, 1.414, 1.618, 2.618, 3.618, 4.236, -.146, -.272, -.414, -.764, -1, -2, -2.5, -2.62, -3, -3.5, -4 };
			bool same = DvpLattice.NFib == 24;
			for (int i = 0; i < 24; i++) same &= DvpLattice.FibLevel(i) == expect[i];
			Check(same, "FIB-T1 DVP lattice ratios = DvpLattice.FibLevel(0..23) verbatim (.22 .62 .71 -2.62)");
			var h = RunFib(EFibLatticeModeAlias.DvpLattice, 5, D0, D0.AddDays(4));
			var v = h.Model.DvpView();
			int lv = 0; bool inSet = true;
			for (int i = 0; i < v.Count; i++) if (v[i].Valid) foreach (var l in v[i].Levels) { lv++; inSet &= expect.Contains(l.F) && l.Range >= 1 && l.Range <= 3; }
			Check(lv > 100 && inSet, "FIB-T1 recorded lattice ratios come from the 24-ratio set (" + lv + " level-bars)");
		}

		static void FIBT2_Strengths()
		{
			var c = new DvpConfig();
			Check(DvpLattice.Strength(c, 0) == 20 && DvpLattice.Strength(c, 1) == 40 && DvpLattice.Strength(c, 2) == 80 && DvpLattice.Strength(c, 3) == 160, "FIB-T2 strengths 20 / 40 / 80 / 160");
			var h = new Harness03();
			DvpConfig d = h.BuildDvpConfig();
			Check(d.fibPivot == 20 && d.fibLookMult == 8 && d.fibRanges == 3 && d.useFib && d.fibMerge == 0.40 && d.fibNear == 14, "FIB-T2 lookback 8 x strength, defaults passed through");
			for (int j = 0; j < 4; j++) Check(IndicatorDvpHost.PivotConfig(new DvpConfig { fibRanges = 4 }, 1, j, EAssetClass.Future).strength == 20 << j, "FIB-T2 pivot engine R" + (j + 1) + " strength");
			h.DvpFibRanges = 4; h.DvpFibPivot = 10;
			Check(h.BuildDvpConfig().fibRanges == 4 && DvpLattice.Strength(h.BuildDvpConfig(), 3) == 80, "FIB-T2 inputs reach DvpConfig");
		}

		// ---------------------------------------------------------------- FIB-T3
		static void FIBT3_Lifetime()
		{
			// DVP lattice SegmentPerBar
			var recs = new List<Ind03DvpRec>
			{
				FRec(D0, 1, .5, 100, 2, .62, 105),                     // 0
				FRec(D0.AddMinutes(1), 1, .5, 100, 2, .62, 105),       // 1
				FRec(D0.AddMinutes(2), 1, .5, 100),                    // 2: R2 .62 clipped (fibNear)
				FRec(D0.AddMinutes(3), 1, .5, 100, 2, .62, 105),       // 3: re-enters
				FRec(D0.AddMinutes(4), null),                          // 4: invalid snapshot (gap)
				FRec(D0.AddMinutes(5), 1, .5, 100, 2, .62, 105),       // 5
				FRec(D0.AddMinutes(6), 1, .5, 100.25, 2, .62, 105),    // 6: price change
			};
			var v = Store03(recs);
			var segs = Ind03Painter.Segments(v, 0, v.Count - 1);
			var r1 = segs.Where(s => s.Range == 1).ToList(); var r2 = segs.Where(s => s.Range == 2).ToList();
			Check(r1.Count == 3 && r1[0].FirstIdx == 0 && r1[0].LastIdx == 3 && r1[1].FirstIdx == 5 && r1[1].LastIdx == 5 && r1[2].FirstIdx == 6 && r1[2].Price == 100.25,
				"FIB-T3 R1: one segment to the gap, break at the invalid snapshot, break at the price change");
			Check(r2.Count == 3 && r2[0].LastIdx == 1 && r2[1].FirstIdx == 3 && r2[1].LastIdx == 3 && r2[2].FirstIdx == 5 && r2[2].LastIdx == 6, "FIB-T3 R2: leaves and re-enters the clip -> two segments; gap splits");
			Check(segs.All(s => s.Start == recs[s.FirstIdx].Time && s.End == recs[s.LastIdx].Time), "FIB-T3 creation bar = first emitting record's time");
			bool onlyEmitting = true;
			foreach (var s in segs) for (int i = s.FirstIdx; i <= s.LastIdx; i++) onlyEmitting &= recs[i].Levels != null && recs[i].Levels.Any(l => l.Range == s.Range && l.F == s.F && l.Price == s.Price);
			Check(onlyEmitting, "FIB-T3 a level is drawn only on bars where LatticeFor emitted it");
			var pre = Ind03Painter.Segments(Store03(recs.Take(4)), 0, 3);
			Check(pre.Where(s => s.LastIdx < 3).All(p => segs.Any(s => s.Range == p.Range && s.F == p.F && s.FirstIdx == p.FirstIdx && s.LastIdx == p.LastIdx && s.Price == p.Price)), "FIB-T3 adding later bars never changes earlier (ended) segments");
			var act = Ind03Painter.ActiveSegments(v);
			Check(act.Count == 2 && act.All(s => s.LastIdx == 6) && act.First(s => s.Range == 2).FirstIdx == 5 && act.First(s => s.Range == 1).FirstIdx == 6, "FIB-T3 ShowHistory false: only segments active on the newest bar");
			var shared = recs[0].Levels; var rs = new List<Ind03DvpRec> { FRec(D0, 1, .5, 100), FRec(D0.AddMinutes(1), 1, .5, 100) };
			var r1b = rs[1]; r1b.Levels = rs[0].Levels; rs[1] = r1b;
			Check(Ind03Painter.Segments(Store03(rs), 0, 1).Count == 1, "FIB-T3 shared level arrays extend the open segments");
			// G0-F rays: created at createdTime, closed at the replacement bar
			var fib = NewFibHost();
			var m = new Ind03Model(1000, 2);
			DateTime c0 = D0.AddMinutes(15), p1 = D0.AddMinutes(16), p2 = D0.AddMinutes(61);
			fib.Pub[0].Add(new FibLevel { slot = 0, range = 1, rangeId = 7, ratio = EFibRatio.R500, price = 101, createdTime = c0, aTime = D0, bTime = D0.AddMinutes(10) });
			fib.PubRange[0][0] = new FibSwingInfo { slot = 0, range = 1, rangeId = 7, aPrice = 100, bPrice = 102 };
			m.OnPublish(p1, fib);
			Check(m.CurrentSets.Count == 1 && m.CurrentSets[0].Created == c0 && m.CurrentSets[0].Current && m.CurrentSets[0].APrice == 100, "FIB-T3 G0-F ray starts at createdTime");
			fib.Pub[0].Clear(); fib.Pub[0].Add(new FibLevel { slot = 0, range = 1, rangeId = 8, ratio = EFibRatio.R618, price = 103, createdTime = p2.AddMinutes(-1) });
			m.OnPublish(p2, fib);
			Check(m.HistorySets.Count == 1 && m.HistorySets[0].End == p2 && m.HistorySets[0].RangeId == 7 && m.CurrentSets.Count == 1 && m.CurrentSets[0].RangeId == 8, "FIB-T3 replaced set ends at the replacement bar");
			for (int k = 9; k < 13; k++) { fib.Pub[0].Clear(); fib.Pub[0].Add(new FibLevel { slot = 0, range = 1, rangeId = k, ratio = EFibRatio.R500, price = 100 + k, createdTime = p2.AddMinutes(k) }); m.OnPublish(p2.AddMinutes(k + 1), fib); }
			Check(m.HistorySets.Count == 2 && m.HistorySets[1].RangeId == 11, "FIB-T3 MaxHistorySets keeps the newest replaced sets");
			var st = new Ind03Style { Mode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf, RightMarginPx = 100 };
			var lc = new LinCoords { T0 = D0, Px = 2f };
			var view = CustomDrawView.From(lc, new RectangleF(0, 0, 1000, 400));
			var set = new Ind03Set { Created = D0.AddMinutes(100), End = D0.AddMinutes(200), Prices = new[] { 6000.0 }, Ratios = new[] { .5 } };
			float x0, x1;
			Check(Ind03Painter.RayX(view, st, set, 6000, out x0, out x1) && x0 == 200f && x1 == 400f, "FIB-T3 ray x from the creation bar to the replacement bar (" + x0 + ", " + x1 + ")");
			var cur = new Ind03Set { Created = D0.AddMinutes(100), Prices = new[] { 6000.0 } };
			Check(Ind03Painter.RayX(view, st, cur, 6000, out x0, out x1) && x0 == 200f && x1 == 900f, "FIB-T3 current ray extends to the right edge (left of the label margin)");
			var snap = new Ind03Snapshot { Style = st, Sets = new[] { set, new Ind03Set { Created = D0.AddMinutes(10000) } } };
			view.Clamp(D0, D0.AddMinutes(5000));
			Check(Ind03Painter.DrawnSets(view, snap).Count == 1, "FIB-T3 a set created after the view is never drawn (no backward extension)");
			st.ShowHistory = false;
			Check(Ind03Painter.DrawnSets(view, snap).Count == 0, "FIB-T3 ShowHistory false hides replaced sets");
		}

		static Ind03FibHost NewFibHost(EFibConfMode mode = EFibConfMode.Any, int minScore = 2)
		{
			var f = Ind03FibHost.Facts(true, EGate0BarUnit.Minute, 1, new[] { new FibStreamFacts(2, true, EFibTfUnit.Minute, 15), new FibStreamFacts(3, true, EFibTfUnit.Minute, 30), new FibStreamFacts(4, true, EFibTfUnit.Day, 1) },
				new[] { 2, 3, 4 }, (1 << (int)EFibWitness.PriorDay) | (1 << (int)EFibWitness.Vwap));
			var h = new Ind03FibHost();
			h.Start(new FibConfig { mode = mode, minScore = minScore }, f, EAssetClass.Future, 0.25, s => { throw new InvalidOperationException(s); }, s => { });
			return h;
		}

		// ---------------------------------------------------------------- FIB-T4 / FIB-T5
		static void FIBT4_G0Levels()
		{
			var h = RunFib(EFibLatticeModeAlias.G0FibMtf, 1, D0, D0.AddDays(3), null, 3);
			var fib = h.FibHost;
			int n = 0; bool ok = true;
			for (int sl = 0; sl < fib.Pub.Length; sl++)
				foreach (FibLevel lv in fib.Pub[sl])
				{
					FibSwingInfo s = fib.PubRange[sl][lv.range - 1];
					if (s == null || s.rangeId != lv.rangeId) continue;
					n++;
					ok &= lv.price == FibRatios.Round(FibRatios.Level(lv.ratio, s.aPrice, s.bPrice), 0.25) && (FibRatios.Mask(EFibRatioSet.StandardExt, 0) & (int)lv.ratio) != 0;
				}
			Check(n > 0 && ok, "FIB-T4 G0-F levels = FibRatios.Level (StandardExt) rounded to the tick (" + n + " levels)");
			var r = new[] { EFibRatio.R236, EFibRatio.R382, EFibRatio.R500, EFibRatio.R618, EFibRatio.R786, EFibRatio.X1272, EFibRatio.X1618 };
			int mask = 0; foreach (var x in r) mask |= (int)x;
			Check(FibRatios.Mask(EFibRatioSet.StandardExt, 0) == mask, "FIB-T4 StandardExt = .236 .382 .5 .618 .786 + 1.272 1.618");
			Check(FibRatios.Level(EFibRatio.R618, 100, 110) == 110 - 0.618 * 10 && FibRatios.Round(103.82, 0.25) == 103.75, "FIB-T4 retracement B - f(B - A); tick rounding");
			Check(h.Model.CurrentSets.Count > 0 && h.Model.CurrentSets.All(s => s.Created <= h.B.Time[0]) && h.Model.HistorySets.All(s => s.End >= s.Created), "FIB-T3 harness: rays start at creation bars, history ends after creation");
		}

		static void FIBT5_Closed()
		{
			DateTime t1 = D0.AddMinutes(7);
			Check(FibHtfFeed.ClosedBarNumber(10, false, true, D0.AddMinutes(15), t1) == 9 && FibHtfFeed.ClosedBarNumber(10, false, true, D0.AddMinutes(5), t1) == 10 && FibHtfFeed.ClosedBarNumber(10, true, false, D0.AddMinutes(15), t1) == 10,
				"FIB-T5 closed rule: Close, or None with HTF time <= Data1 time");
			var h = new Harness03(); Charts.Es(h.B, 1); h.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; h.AddHtf(2, 15); h.AddHtf(3, 30); h.FibStream3 = 0; h.FibPivot = 3;
			h.Start();
			bool never = true; int fedEnd = 0;
			foreach (var t in Charts.EsTimes(D0, D0.AddDays(1), 1))
			{
				h.Next(t);
				never &= h.FibHost.Feed.LastFed(0) <= h.Htf[0].Closed && h.FibHost.Feed.LastFed(1) <= h.Htf[1].Closed;
				fedEnd = h.FibHost.Feed.LastFed(0);
			}
			Check(never, "FIB-T5 the forming HTF bar (Status None, time after Data1) is never fed");
			Check(fedEnd == h.Htf[0].Closed && fedEnd > 50, "FIB-T5 every closed HTF bar is fed (" + fedEnd + "/" + h.Htf[0].Closed + ")");
			Check(_IND_03_FibonacciLattice.HtfClosed(EBarState.None, D0.AddMinutes(15), t1) == false && _IND_03_FibonacciLattice.HtfClosed(EBarState.Close, D0.AddMinutes(15), t1), "FIB-T5 DVP HTF stream uses the same rule");
			Check(FibHtfFeed.DailyReleased(5, true, new DateTime(2024, 11, 6), new DateTime(2024, 11, 5)) == 5 && FibHtfFeed.DailyReleased(5, true, new DateTime(2024, 11, 5), new DateTime(2024, 11, 5)) == 4, "FIB-T5 daily release rule (Globex keyed)");
		}

		// ---------------------------------------------------------------- FIB-T6 / FIB-T7 / FIB-T8 / FIB-T9
		static void FIBT6_Clusters()
		{
			Check(Near(Ind03Painter.ClusterAlpha(0.15, 2), 0.15) && Near(Ind03Painter.ClusterAlpha(0.15, 3), 0.225) && Near(Ind03Painter.ClusterAlpha(0.15, 4), 0.30) && Near(Ind03Painter.ClusterAlpha(0.15, 7), 0.30), "FIB-T6 opacity x 1.0 / 1.5 / 2.0 by score");
			Check(Near(Ind03Painter.ClusterAlpha(0.4, 4), 0.60) && Near(Ind03Painter.ClusterAlpha(0.4, 3), 0.60), "FIB-T6 opacity capped at 0.60");
			EFibConfSkip sk;
			Check(Near(FibConfluence.Tolerance(0.30, 2.0, out sk), 0.6), "FIB-T6 tolerance = 0.30 x ATR5");
			var fib = NewFibHost();
			fib.Pub[0].Add(new FibLevel { slot = 0, rangeId = 1, price = 100.0 });
			fib.Pub[1].Add(new FibLevel { slot = 1, rangeId = 2, price = 100.25 });
			fib.Wit.Add(EFibWitness.PriorDay, 100.5);
			var q = fib.Confluence(0.6, 2.0, 100);
			Check(q.Count == 1 && q[0].score == 3 && q[0].tfCount == 2 && q[0].famCount == 1 && FibConfluence.ConfType(q[0].tfCount, q[0].famCount) == EFibConfType.MtfFam, "FIB-T6 Any: 2 timeframes + 1 family qualify (score 3, MtfFam)");
			var strict = NewFibHost(EFibConfMode.Any, 4);
			strict.Pub[0].AddRange(fib.Pub[0]); strict.Pub[1].AddRange(fib.Pub[1]); strict.Wit.Add(EFibWitness.PriorDay, 100.5);
			Check(strict.Confluence(0.6, 2.0, 100).Count == 0, "FIB-T6 minScore 4 rejects score 3");
			var mtf = NewFibHost(EFibConfMode.MtfOnly);
			mtf.Pub[0].AddRange(fib.Pub[0]); mtf.Pub[1].AddRange(fib.Pub[1]); mtf.Wit.Add(EFibWitness.PriorDay, 100.5);
			var qm = mtf.Confluence(0.6, 2.0, 100);
			Check(qm.Count == 1 && qm[0].famCount == 0 && qm[0].score == 2, "FIB-T6 MtfOnly ignores witnesses");
			Check(fib.Confluence(double.NaN, double.NaN, 100).Count == 0, "FIB-T6 no clustering while ATR5 is NaN");
			var far = NewFibHost(); far.Pub[0].Add(new FibLevel { slot = 0, rangeId = 1, price = 120 }); far.Pub[1].Add(new FibLevel { slot = 1, rangeId = 2, price = 120 });
			Check(far.Confluence(0.6, 2.0, 100).Count == 0, "FIB-T6 levels beyond nearAtr x ATR5 are not clustered");
			var m = new Ind03Model(1000, 20);
			m.OnClusters(D0, q); m.OnClusters(D0.AddMinutes(1), q); m.OnClusters(D0.AddMinutes(2), new List<FibCluster>());
			var s = m.Snapshot(1, new Ind03Style());
			Check(s.ClosedSpans.Count == 1 && s.ClosedSpans[0].Span.Times.Length == 2 && s.ClosedSpans[0].Span.Kind == EInd03Span.MtfFam && s.ClosedSpans[0].Span.Score == 3, "FIB-T6 cluster band over its lifetime, typed by ConfType");
		}

		static void FIBT7_Combined()
		{
			var dvp = new[] { new Ind03Level { Range = 1, F = .5, Price = 100 }, new Ind03Level { Range = 2, F = .62, Price = 105 } };
			var pub = new List<List<FibLevel>> { new List<FibLevel> { new FibLevel { price = 100.25 }, new FibLevel { price = 107 } }, new List<FibLevel> { new FibLevel { price = 99.8 } } };
			var b = Ind03Model.CombinedBands(dvp, pub, 1.0);
			Check(b.Count == 1 && b[0].Lo == 99.8 && b[0].Hi == 100.25 && b[0].Score == 2 && b[0].Kind == EInd03Span.Combined, "FIB-T7 combined highlight where DVP and G0-F levels are within 0.30 x ATR5");
			var nb = Ind03Model.CombinedBands(dvp, pub, 0.7);
			Check(nb.Count == 1 && nb[0].Lo == 99.8 && nb[0].Hi == 100 && Ind03Model.CombinedBands(dvp, pub, 0.5).Count == 0, "FIB-T7 tolerance scales with ATR5 (0.21 keeps 99.8, drops 100.25; 0.15 keeps none)");
			Check(Ind03Model.CombinedBands(dvp, pub, double.NaN).Count == 0 && Ind03Model.CombinedBands(null, pub, 1).Count == 0, "FIB-T7 nothing without ATR5 or a valid lattice");
		}

		static void FIBT8_Labels()
		{
			var ls = new List<Ind03Label>();
			foreach (float y in new[] { 50f, 52f, 54f, 200f, 399f }) ls.Add(new Ind03Label { Text = "L" + y, DesiredY = y });
			var o = Ind03Painter.Layout(ls, 12f, 0f, 400f);
			bool ordered = true; for (int i = 1; i < o.Count; i++) ordered &= o[i].Y >= o[i - 1].Y + 12f - 1e-3f;
			Check(o.Count == 5 && ordered && o.All(l => l.Y >= 0f && l.Y + 12f <= 400f + 1e-3f), "FIB-T8 de-collision keeps order and view bounds");
			var many = new List<Ind03Label>();
			for (int i = 0; i < 40; i++) many.Add(new Ind03Label { Text = "0." + i, DesiredY = 100f + i * 2f });
			var m = Ind03Painter.Layout(many, 12f, 0f, 200f);
			Check(m.Count < 40 && m.Any(l => l.Text.Contains("/")) && m.All(l => l.Y >= 0f && l.Y + 12f <= 200f + 1e-3f), "FIB-T8 labels that cannot fit merge (" + m.Count + ": " + m[0].Text + ")");
		}

		static void FIBT9_Kd09()
		{
			Check(Ind03Model.Kd09State(2, double.NaN) == EKd09State.Pass && Ind03Model.Kd09State(3, 0.5) == EKd09State.Pass, "FIB-T9 PASS at nRanges >= 2");
			Check(Ind03Model.Kd09State(1, 0.30) == EKd09State.Disagree && Ind03Model.Kd09State(1, 0.75) == EKd09State.Disagree && Ind03Model.Kd09State(1, 1.0) == EKd09State.Disagree, "FIB-T9 DISAGREE? in 0.30-1.0 ATR");
			Check(Ind03Model.Kd09State(1, 0.29) == EKd09State.None && Ind03Model.Kd09State(1, 1.01) == EKd09State.None && Ind03Model.Kd09State(0, double.NaN) == EKd09State.None, "FIB-T9 otherwise KD09 —");
			Check(Ind03Painter.Kd09Text(new Ind03DvpRec { Kd09 = EKd09State.Disagree, Kd09Ref = 6000.25 }) == "KD09 DISAGREE? @ 6000.25" && Ind03Painter.Kd09Text(new Ind03DvpRec { Kd09Ref = double.NaN }) == "KD09 —", "FIB-T9 badge text names the reference price");
			var h = RunFib(EFibLatticeModeAlias.DvpLattice, 5, D0, D0.AddDays(4), x => x.ShowKd09Badge = true);
			var v = h.Model.DvpView(); int states = 0, withRef = 0;
			for (int i = 0; i < v.Count; i++) if (v[i].Valid && v[i].Levels.Length > 0) { states++; if (CustomDrawView.IsPrice(v[i].Kd09Ref) && v[i].Levels.Any(l => l.Price == v[i].Kd09Ref)) withRef++; }
			Check(states > 0 && withRef == states, "FIB-T9 NearestLevel reference = the lattice level nearest the close (" + withRef + "/" + states + ")");
			var g = h.Paint(EDrawPhases.BeforeFGShapes, new FakeEnv { T0 = D0, Px = 0.4f, PTop = 6030, PBottom = 5970 });
			Check(g.Calls.Any(c => c.StartsWith("DrawString:KD09 ", StringComparison.Ordinal)), "FIB-T9 KD-09 badge drawn");
		}

		// ---------------------------------------------------------------- FIB-T10 / FIB-T11 / FIB-T12
		static void FIBT10_Refusals()
		{
			var a = new Harness03(); Charts.Es(a.B, 1); a.B.Info.Category = ESymbolCategory.Index; a.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; a.AddHtf(2, 15); a.AddHtf(3, 30); a.AddHtf(4, 1440, true);
			Check(Throws(a.Start) && a.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)), "FIB-T10 unsupported asset class -> Error, throw: " + a.Out.Lines.FirstOrDefault(l => l.StartsWith("Error", StringComparison.Ordinal)));
			var b = new Harness03(); Charts.Es(b.B, 1); b.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf;
			Check(Throws(b.Start) && b.Out.Lines.Count(l => l.StartsWith("Error", StringComparison.Ordinal) && l.Contains("FibStream1 = Data2")) == 1, "FIB-T10 missing Fib stream -> Error naming it, throw");
			var c = new Harness03(); Charts.Es(c.B, 1); c.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; c.AddHtf(2, 15); c.AddHtf(3, 30);
			Check(Throws(c.Start) && c.Out.Lines.Any(l => l.Contains("FibStream3 = Data4")), "FIB-T10 missing slot-3 stream named");
			var d = new Harness03(); Charts.Es(d.B, 1); d.ClusterOpacity = 15;
			Check(Throws(d.Start) && d.Out.Lines.Any(l => l.Contains("ClusterOpacity") && l.Contains("0-1")), "FIB-T10 ClusterOpacity is a 0..1 fraction");
			var e = new Harness03(); Charts.Es(e.B, 1); Check(!Throws(e.Start), "FIB-T10 DvpLattice mode needs no Fib streams");
			var s = new Harness03(); Charts.Stock(s.B); s.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; s.AddHtf(2, 15); s.AddHtf(3, 30); s.FibStream3 = 0;
			foreach (var st in s.Htf) Charts.Stock(st.B);
			s.Htf[0].B.Info.Resolution = new Resolution(EResolution.Minute, 15); s.Htf[1].B.Info.Resolution = new Resolution(EResolution.Minute, 30);
			s.Start(); s.Next(new DateTime(2024, 11, 4, 9, 31, 0));
			Check(!s.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)) && s.FibHost != null && !s.FibHost.RollReset, "FIB-T10 stocks supported, no roll reset");
		}

		static void FIBT11_Facts()
		{
			var h = new Harness03(); Charts.Es(h.B, 1); h.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; h.AddHtf(2, 15); h.AddHtf(3, 30); h.AddHtf(4, 1440, true); h.FibStream3 = 0;
			h.Start(); h.Next(D0.AddMinutes(1));
			FibHostFacts f = h.BuildFacts();
			Check(f.htfStreams.SequenceEqual(new[] { 2, 3 }) && f.streams.Length == 3 && f.streams[2].unit == EFibTfUnit.Day && f.data1Unit == EGate0BarUnit.Minute && f.data1Size == 1 && f.data1Regular, "FIB-T11 FibHostFacts: htfStreams = enabled Fib streams, facts of Data2..4");
			Check(f.nonFibGroups == ((1 << (int)EFibWitness.VolumeProfile) | (1 << (int)EFibWitness.Vwap) | (1 << (int)EFibWitness.PriorDay)), "FIB-T11 nonFibGroups = computable witnesses that are on (no DVP witness by default)");
			Check(h.FibHost != null && h.FibHost.Labels.SequenceEqual(new[] { "15m", "30m", "off" }) && !h.FibHost.NoWitness, "FIB-T11 FibCore built on the first CalcBar");
			var w = new Harness03(); Charts.Es(w.B, 1); w.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; w.AddHtf(2, 15); w.AddHtf(3, 30); w.FibStream3 = 0;
			w.FibConfMode = EFibConfMode.FibPlusFamily; w.FibWitnessVp = false; w.FibWitnessVwap = false; w.FibWitnessPriorDay = false;
			w.Start();
			bool threw = Throws(() => w.Next(D0.AddMinutes(1)));
			Check(!threw && w.Out.Lines.Count(l => l.StartsWith("Warning", StringComparison.Ordinal) && l.Contains("NO WITNESS")) == 1 && !w.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)), "FIB-T11 FibPlusFamily without a witness: one Warning, no throw");
			Check(w.FibHost.Config.mode == EFibConfMode.Any && w.FibHost.NoWitness, "FIB-T11 validated as Any");
			w.Last(); w.Next(D0.AddMinutes(2));
			Check(Ind03Painter.Badge(w.Published).Contains("NO WITNESS") && Ind03Painter.Badge(w.Published).Contains("no VP,VWAP,PriorDay,DVP"), "FIB-T11 badge NO WITNESS lists the missing witnesses: " + Ind03Painter.Badge(w.Published));
			var dv = new Harness03(); Charts.Es(dv.B, 1); dv.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; dv.AddHtf(2, 15); dv.AddHtf(3, 30); dv.FibStream3 = 0;
			dv.FibConfMode = EFibConfMode.FibPlusFamily; dv.FibWitnessVp = false; dv.FibWitnessVwap = false; dv.FibWitnessPriorDay = false; dv.FibWitnessDvp = true;
			dv.Start(); dv.Next(D0.AddMinutes(1));
			Check(dv.FibHost.Config.mode == EFibConfMode.FibPlusFamily && !dv.FibHost.NoWitness && dv.DvpHost != null, "FIB-T11 DVP witness counts (runs the DVP engine in G0FibMtf)");
			var bad = new Harness03(); Charts.Es(bad.B, 5); bad.LatticeMode = _IND_03_FibonacciLattice.EFibLatticeMode.G0FibMtf; bad.AddHtf(2, 15); bad.AddHtf(3, 30); bad.FibStream3 = 0;
			bad.Start();
			Check(Throws(() => bad.Next(D0.AddMinutes(5))) && bad.Out.Lines.Count(l => l.StartsWith("Error", StringComparison.Ordinal) && l.Contains("1-minute or finer")) == 1, "FIB-T11 FibConfig.Check errors (5-minute Data1) -> Error, throw");
		}

		static void FIBT12_HostParity()
		{
			for (int j = 0; j < 3; j++)
			{
				var a = IndicatorDvpHost.PivotConfig(new DvpConfig(), 1, j, EAssetClass.Future);
				var b = new PriceActionConfig { enabled = true, dataStream = 1, layers = 1, strength = 20 << j, pivotMode = EPivotMode.Fractal, minBreakoutLayer = 0, role = "DVP-S" + (20 << j) }.ApplyPresetDefaults(EPriceActionPreset.Futures);
				Check(a.Canon() == b.Canon(), "FIB-T12 futures lattice pivot config R" + (j + 1) + " includes ApplyPresetDefaults(Futures)");
			}
			// pa.OnRoll on roll-reset bars: the lattice across the Dec-2024 roll matches the strategy bar by bar (F-T17); here the indicator's
			// records equal the host's own lattice query on the same bar
			DateTime rd = new DateTime(2024, 12, 16);
			var h = new Harness03(); Charts.Es(h.B, 15); h.DvpFibPivot = 3; h.Start();
			int same = 0, n = 0;
			foreach (var t in Charts.EsTimes(rd.AddDays(-5).AddHours(17), rd.AddDays(3).AddHours(16), 15))
			{
				h.Next(t);
				var d = h.DvpHost; int ago = d.EndAgo(true, h.B.FullSymbolData.Current);
				DvpSnapshot raw = d.SnapshotRaw(ago);
				DvpLattice lat = raw != null && raw.valid ? d.Lattice(raw, ago) : null;
				Ind03DvpRec r = h.Model.LastDvp;
				n++;
				if (lat == null ? !r.Valid : r.Valid && r.Levels.Length == lat.Count && Enumerable.Range(0, lat.Count).All(i => r.Levels[i].Price == lat.Price[i] && r.Levels[i].F == lat.F[i] && r.Levels[i].Range == lat.Range[i] + 1)) same++;
			}
			Check(n > 500 && same == n, "FIB-T12 SegmentPerBar records = LatticeFor of the same bar, across the roll (" + same + "/" + n + ")");
			Check(h.DvpHost.Config.useFib && h.DvpHost.Pa.Length == 3 && h.DvpHost.PaLabels.Contains("PA1-DVP-S3"), "FIB-T12 DVP-owned pivot engines per range");
		}

		// ---------------------------------------------------------------- IND-03 lifecycles
		static void Ind03_Lifecycle()
		{
			var h = RunFib(EFibLatticeModeAlias.DvpLattice, 5, D0, D0.AddDays(4));
			Check(h.Out.Lines.Count(l => l.Contains("IND-03 START") && l.Contains("mode(DvpLattice)") && l.Contains("fib(off)")) == 1 && !h.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)), "IND-03 DvpLattice START line");
			var env = new FakeEnv { T0 = D0, Px = 0.4f, PTop = 6030, PBottom = 5970 };
			var g1 = h.Paint(EDrawPhases.BeforeSeries, env);
			Check(g1.Calls.Count(c => c == "DrawLine") > 10 && g1.Saves == 1 && g1.Restores == 1, "IND-03 DvpLattice segments drawn (" + g1.Calls.Count(c => c == "DrawLine") + ")");
			var g2 = h.Paint(EDrawPhases.BeforeFGShapes, env);
			Check(g2.Calls.Any(c => c.StartsWith("DrawString:FIB DvpLattice DVP Data1 R3", StringComparison.Ordinal)) && g2.Calls.Any(c => c.StartsWith("DrawString:", StringComparison.Ordinal) && c.Contains(" R1")), "IND-03 badge and ratio labels");
			Check(h.Paint(EDrawPhases.AfterBGFill, env).Calls.Count == 0, "IND-03 other phases draw nothing");
			var g3 = new Graphics { ThrowOn = n => n == "DrawLine" ? new InvalidOperationException("fib boom") : null };
			((IChartCustomDrawer)h).Draw(new DrawContext { graphics = g3, DrawRect = new RectangleF(0, 0, 4000, 400), Environment = env }, EDrawPhases.BeforeSeries);
			int before = h.Out.Lines.Count;
			h.Stop();
			Check(h.Out.Lines.Count(l => l.Contains("IND-03 draw fault") && l.Contains("fib boom")) == 1 && h.Reg.Unregisters == 1, "IND-03 StopCalc drains the queue and unregisters");
			var k = RunFib(EFibLatticeModeAlias.DvpLattice, 5, D0, D0.AddDays(1));
			((IChartCustomDrawer)k).Draw(new DrawContext { graphics = new Graphics { ThrowOn = n => n == "DrawLine" ? new InvalidOperationException("late") : null }, DrawRect = new RectangleF(0, 0, 4000, 400), Environment = env }, EDrawPhases.BeforeSeries);
			k.Kill();
			Check(k.Out.Lines.Count(l => l.Contains("IND-03 draw fault") && l.Contains("late")) == 1, "IND-03 Destroy drains the paint-thread log queue");
			var nh = RunFib(EFibLatticeModeAlias.DvpLattice, 5, D0, D0.AddDays(4), x => x.ShowHistory = false);
			int all = Ind03Painter.Segments(nh.Model.DvpView(), 0, nh.Model.DvpCount - 1).Count, act = Ind03Painter.ActiveSegments(nh.Model.DvpView()).Count;
			Check(act > 0 && act < all, "IND-03 ShowHistory false draws only active segments (" + act + " of " + all + ")");
			var v = h.Model.DvpView(); int merged = 0;
			for (int i = 0; i < v.Count; i++) if (v[i].MergeLo != null) merged += v[i].MergeLo.Length;
			Check(merged > 0, "IND-03 merged-count bands where >= 2 ranges lie within 0.40 ATR (" + merged + ")");
		}

		static void Ind03_G0AndBoth()
		{
			var g = RunFib(EFibLatticeModeAlias.G0FibMtf, 1, D0, D0.AddDays(3), null, 3);
			Check(!g.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)) && g.DvpHost == null && g.FibHost != null, "IND-03 G0FibMtf runs without the DVP engine");
			Check(g.Model.CurrentSets.Count > 0, "IND-03 G0-F level sets (" + g.Model.CurrentSets.Count + " current, " + g.Model.HistorySets.Count + " replaced)");
			var s = g.Published;
			Check(s != null && s.Sets.Length == g.Model.CurrentSets.Count + g.Model.HistorySets.Count && CustomDrawView.IsPrice(s.LastAtr5), "IND-03 G0 publish carries sets and ATR5");
			var env = new FakeEnv { T0 = D0, Px = 1f, PTop = 6060, PBottom = 5940 };
			var p1 = g.Paint(EDrawPhases.BeforeSeries, env);
			Check(p1.Calls.Count(c => c == "DrawLine") > 0, "IND-03 G0 rays drawn");
			var p2 = g.Paint(EDrawPhases.BeforeFGShapes, env);
			Check(p2.Calls.Any(c => c.StartsWith("DrawString:FIB G0FibMtf G0 15m|30m|off", StringComparison.Ordinal)) && p2.Calls.Any(c => c.Contains(" 15m") || c.Contains(" 30m")), "IND-03 G0 badge and timeframe labels");
			var b = RunFib(EFibLatticeModeAlias.Both, 1, D0, D0.AddDays(3), null, 3);
			Check(!b.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)) && b.DvpHost != null && b.FibHost != null && b.Model.DvpCount > 0 && b.Model.CurrentSets.Count > 0, "IND-03 Both runs both engines");
			var bs = b.Published; int comb = bs.OpenSpans.Count(x => x.Kind == EInd03Span.Combined);
			for (int i = 0; i < bs.ClosedSpans.Count; i++) if (bs.ClosedSpans[i].Span.Kind == EInd03Span.Combined) comb++;
			Check(comb > 0, "IND-03 Both: combined highlight spans (" + comb + ")");
			var bp = b.Paint(EDrawPhases.BeforeSeries, env);
			Check(bp.Calls.Contains("DrawPolygon") || comb == 0, "IND-03 combined highlight outlined");
		}
	}
}
