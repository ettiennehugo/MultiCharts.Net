// PR #247 follow-up regressions (IND-01 VisibleRange F-TOD* badge, comparison outline, eviction-aware cache key; Destroy drains the
// paint-thread log queue in IND-01 / IND-02 / IND-03). F-T16 / F-T17 parity lives in TestsParity.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Indicator;

namespace IndicatorDrawTests
{
	static partial class Program
	{
		static CustomDrawChunkStore<Ind01Bar> FuStore(int n, int fallbackAt, int chunk = 64)
		{
			var s = new CustomDrawChunkStore<Ind01Bar>(chunk);
			for (int i = 0; i < n; i++) s.Append(FuBar(i, i == fallbackAt));
			s.Publish();
			return s;
		}

		static Ind01Bar FuBar(int i, bool fallback)
		{
			double c = 6000 + Math.Round(4 * 3 * Math.Sin(i / 9.0)) / 4;
			double v = 100 + (i * 37) % 200;
			return new Ind01Bar { bar = i + 1, time = D0.AddMinutes(i), et = D0.AddMinutes(i + 60), o = c, h = c + 1, l = c - 1, c = c, v = v, w = fallback ? v : v * (1 + (i % 5) / 4.0), fallback = fallback };
		}

		static Ind01Snapshot FuSnap(CustomDrawChunkStore<Ind01Bar> s, bool comparison, long rev = 1)
		{
			var st = new Ind01Style { Window = _IND_01_VolumeProfile.EProfileWindow.VisibleRange, WeightMode = _IND_01_VolumeProfile.EVolumeWeightMode.FTodNormalized, ShowComparison = comparison };
			return new Ind01Snapshot { Revision = rev, Style = st, Tick = 0.25, Bars = s.Snapshot() };
		}

		static CustomDrawView FuView() { return CustomDrawView.From(new LinCoords { T0 = D0, Px = 2f }, new RectangleF(0, 0, 1000, 400)); }

		static void FU1_FTodStarBadge()
		{
			bool sampled, fb;
			var s = FuStore(200, 50);
			var p = Ind01Model.BuildVisible(s.Snapshot(), D0, D0.AddMinutes(199), 20000, 2, true, false, false, 0.25, 0.70, 0.12, out sampled, out fb);
			Check(fb && p.ModeBadge == "F-TOD*", "FU-1 VisibleRange over a fallback bar: profile badge F-TOD*");
			var q = Ind01Model.BuildVisible(s.Snapshot(), D0, D0.AddMinutes(40), 20000, 2, true, false, false, 0.25, 0.70, 0.12, out sampled, out fb);
			Check(!fb && q.ModeBadge == "F-TOD", "FU-1 range without a fallback bar: F-TOD");
			var r = Ind01Model.BuildVisible(s.Snapshot(), D0, D0.AddMinutes(199), 20000, 2, false, false, false, 0.25, 0.70, 0.12, out sampled, out fb);
			Check(!fb && r.ModeBadge == "RAW", "FU-1 raw weighting never reads F-TOD*");
			var painter = new Ind01Painter(); var v = FuView(); var snap = FuSnap(s, false);
			painter.Visible(v, snap);
			string badge = painter.BadgeText(v, snap);
			Check(badge.Contains("F-TOD*"), "FU-1 VisibleRange badge text shows F-TOD*: " + badge);
			var clean = FuStore(200, -1); var ps = new Ind01Painter(); var sc = FuSnap(clean, false);
			ps.Visible(v, sc);
			Check(!ps.BadgeText(v, sc).Contains("F-TOD*") && ps.BadgeText(v, sc).Contains("F-TOD"), "FU-1 no fallback: F-TOD");
		}

		static void FU2_Comparison()
		{
			bool sampled, fb;
			var s = FuStore(200, -1);
			var p = Ind01Model.BuildVisible(s.Snapshot(), D0, D0.AddMinutes(199), 20000, 2, true, true, true, 0.25, 0.70, 0.12, out sampled, out fb);
			double raw = 0; for (int i = 0; i < 200; i++) raw += FuBar(i, false).v;
			Check(p.Other != null && Near(p.Other.Sum(), raw, 1e-6) && Near(p.Active.Sum(), raw, 1e-6) && p.OtherPoc >= 0, "FU-2 comparison: Other = raw volume, f-tod rescaled to the raw total");
			var nr = Ind01Model.BuildVisible(s.Snapshot(), D0, D0.AddMinutes(199), 20000, 2, true, true, false, 0.25, 0.70, 0.12, out sampled, out fb);
			Check(!Near(nr.Active.Sum(), raw, 1e-6) && Near(nr.Other.Sum(), raw, 1e-6), "FU-2 FTodRescaleToRawTotal false keeps f-tod units");
			var rw = Ind01Model.BuildVisible(s.Snapshot(), D0, D0.AddMinutes(199), 20000, 2, false, true, true, 0.25, 0.70, 0.12, out sampled, out fb);
			Check(rw.Other != null && Near(rw.Active.Sum(), raw, 1e-6) && Near(rw.Other.Sum(), raw, 1e-6), "FU-2 raw active: Other = f-tod rescaled to raw");
			Check(Ind01Model.BuildVisible(s.Snapshot(), D0, D0.AddMinutes(199), 20000, 2, true, false, true, 0.25, 0.70, 0.12, out sampled, out fb).Other == null, "FU-2 no comparison: no Other");
			var v = FuView();
			var gOn = new Graphics(); new Ind01Painter().DrawShapes(gOn, v, FuSnap(s, true));
			var gOff = new Graphics(); new Ind01Painter().DrawShapes(gOff, v, FuSnap(s, false));
			int onR = gOn.Calls.Count(c => c == "DrawRectangle"), offR = gOff.Calls.Count(c => c == "DrawRectangle");
			Check(onR > offR && offR == 0 && gOn.Calls.Count(c => c == "DrawLine") > gOff.Calls.Count(c => c == "DrawLine"), "FU-2 ShowComparisonOutline draws the outline and its POC tick in VisibleRange (" + onR + " outline rows)");
		}

		static void FU3_CacheKey()
		{
			var s = FuStore(100, -1, 8);
			var painter = new Ind01Painter(); painter.SetClock(() => 0);
			var v = FuView();
			v.Clamp(D0.AddMinutes(-500), D0.AddMinutes(1000));
			var a = painter.Visible(v, FuSnap(s, false));
			Check(painter.VisibleBuilds == 1 && painter.Visible(v, FuSnap(s, false)) == a && painter.VisibleBuilds == 1, "FU-3 unchanged range and records: cached");
			s.Append(FuBar(100, false)); s.DropFront(1); s.Publish();
			var snap = FuSnap(s, false);
			Check(snap.Bars.Count == 100 && snap.Bars.Dropped > 0, "FU-3 eviction keeps the count (" + snap.Bars.Count + ", dropped " + snap.Bars.Dropped + ")");
			var b = painter.Visible(v, snap);
			Check(painter.VisibleBuilds == 2 && b != a && b.Start == snap.Bars[0].time, "FU-3 an eviction under an unchanged count rebuilds inside the debounce window");
		}

		static void FU4_DestroyDrains()
		{
			var h = new Harness(); h.SetupEs(); h.ProfileWindow = _IND_01_VolumeProfile.EProfileWindow.VisibleRange; h.Start();
			for (int i = 0; i < 30; i++) h.Bar(D0.AddMinutes(i), 6000, 6001, 5999, 6000, 100);
			h.Last(); h.Bar(D0.AddMinutes(30), 6000, 6001, 5999, 6000, 100);
			var env = new FakeEnv { T0 = D0, Px = 2f, PTop = 6010, PBottom = 5990 };
			((IChartCustomDrawer)h).Draw(new DrawContext { graphics = new Graphics { ThrowOn = n => n == "FillRectangle" || n == "DrawLine" ? new InvalidOperationException("vp boom") : null }, DrawRect = new RectangleF(0, 0, 1000, 400), FullRect = new RectangleF(0, 0, 1000, 400), Environment = env }, EDrawPhases.BeforeSeries);
			Check(!h.Out.Lines.Any(l => l.Contains("vp boom")), "FU-4 the paint thread never logs directly");
			h.Kill();
			Check(h.Out.Lines.Count(l => l.Contains("IND-01 draw fault") && l.Contains("vp boom")) == 1, "FU-4 IND-01 Destroy drains the paint-thread log queue");
		}
	}
}
