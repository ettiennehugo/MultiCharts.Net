// IND-02 tests (specs/indicators/02-dvp-bands-indicator.md §9.1 DVP-T1..DVP-T11) plus the full IND-02 lifecycle and draw path on the McStubs
// harness. The engine runs with winLen 60 / Fixed1 (fast warm-up); engine parity with the strategy is F-T17 (TestsParity.cs).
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
	/// <summary>Shared chart setups and a deterministic @ES bar generator (Central exchange time, Globex halt 16:00-17:00 CT, no weekends).</summary>
	static class Charts
	{
		public static void Es(BarsStub b, int minutes = 1)
		{
			var h = new Harness(); h.SetupEs();
			b.Info = h.B.Info; b.Info.Resolution = new Resolution(EResolution.Minute, minutes);
			b.Sessions.Clear(); b.Sessions.AddRange(h.B.Sessions);
		}

		public static void Stock(BarsStub b)
		{
			var h = new Harness(); h.SetupStock();
			b.Info = h.B.Info; b.Sessions.Clear(); b.Sessions.AddRange(h.B.Sessions);
		}

		public static IEnumerable<DateTime> EsTimes(DateTime from, DateTime to, int stepMin)
		{
			for (DateTime t = from; t <= to; t = t.AddMinutes(stepMin))
			{
				if (t.TimeOfDay > new TimeSpan(16, 0, 0) && t.TimeOfDay <= new TimeSpan(17, 0, 0)) continue;
				if (t.DayOfWeek == DayOfWeek.Saturday || (t.DayOfWeek == DayOfWeek.Sunday && t.TimeOfDay <= new TimeSpan(17, 0, 0)) || (t.DayOfWeek == DayOfWeek.Friday && t.TimeOfDay > new TimeSpan(16, 0, 0))) continue;
				yield return t;
			}
		}

		public static double Price(int i) { return Math.Round((6000 + 9 * Math.Sin(i / 37.0) + 4 * Math.Sin(i / 11.0) + 2 * Math.Sin(i / 5.0)) * 4) / 4; }

		public static void Add(BarsStub b, DateTime t, double o, double h, double l, double c, double v)
		{
			b.Time.Data.Add(t); b.Open.Data.Add(o); b.High.Data.Add(h); b.Low.Data.Add(l); b.Close.Data.Add(c); b.Volume.Data.Add(v);
			b.UpTicks.Data.Add(v / 2); b.DownTicks.Data.Add(v / 2);
			b.FullSymbolData.Current = b.Time.Data.Count; b.CurrentBar = b.Time.Data.Count; b.Status = EBarState.Close;
		}
	}

	/// <summary>Drives _IND_02_DvpBands off MultiCharts.</summary>
	sealed class Harness02 : _IND_02_DvpBands
	{
		public Harness02() : base(null) { Create(); DvpWinLen = 60; DvpDegMode = EDvpDegMode.Fixed1; }
		public BarsStub B { get { return Bars; } }
		public OutputStub Out { get { return (OutputStub)Output; } }
		public ChartCustomDrawStub Reg { get { return (ChartCustomDrawStub)ChartCustomDraw; } }
		public void Start() { StartCalc(); }
		public void Stop() { StopCalc(); }
		public void Kill() { Destroy(); }
		public int I = 0;
		public void Bar(DateTime t, double o, double h, double l, double c, double v) { Charts.Add(Bars, t, o, h, l, c, v); CalcBar(); }
		public void Next(DateTime t, double jump = 0)
		{
			double p = Charts.Price(I++) + jump, q = Charts.Price(I) + jump;
			Bar(t, p, Math.Max(p, q) + 0.5, Math.Min(p, q) - 0.5, q, 200 + (I * 37) % 300);
		}
		public void Last() { Bars.LastBarOnChart = true; }
		public Graphics Paint(EDrawPhases ph, FakeEnv env)
		{
			var g = new Graphics();
			((IChartCustomDrawer)this).Draw(new DrawContext { graphics = g, DrawRect = new RectangleF(0, 0, 4000, 400), FullRect = new RectangleF(0, 0, 4000, 400), Environment = env, FinalDraw = false }, ph);
			return g;
		}
	}

	static partial class Program
	{
		static Harness02 RunEs02(DateTime from, DateTime to, int stepMin, Action<Harness02> cfg = null, Func<DateTime, double> jump = null)
		{
			var h = new Harness02();
			Charts.Es(h.B, stepMin);
			if (cfg != null) cfg(h);
			h.Start();
			var times = Charts.EsTimes(from, to, stepMin).ToList();
			for (int i = 0; i < times.Count; i++)
			{
				if (i == times.Count - 1) h.Last();
				h.Next(times[i], jump != null ? jump(times[i]) : 0);
			}
			return h;
		}

		static readonly DateTime D0 = new DateTime(2024, 11, 4, 17, 0, 0);

		static Ind02Record Rec2(DateTime t, double atr, params object[] rails)
		{
			var r = new Ind02Record { Time = t, Atr = atr, Valid = rails.Length > 0, Close = 100, Deg = 1, R2 = 0.5 };
			if (rails.Length == 0) return r;
			var l = new List<Ind02Rail>();
			for (int i = 0; i < rails.Length; i += 3) l.Add(new Ind02Rail { Kind = (ELevelKind)rails[i], Z = (double)rails[i + 1], Price = (double)rails[i + 2] });
			r.Rails = l.ToArray();
			return r;
		}

		static CustomDrawChunkStore<Ind02Record>.View Store02(params Ind02Record[] rs)
		{
			var s = new CustomDrawChunkStore<Ind02Record>(4);
			foreach (var r in rs) s.Append(r);
			s.Publish();
			return s.Snapshot();
		}

		// ---------------------------------------------------------------- DVP-T1 / DVP-T2
		static void DVPT1_RecordCopy()
		{
			var h = RunEs02(D0, D0.AddDays(2), 5);
			var v = h.Model.View();
			int k = -1;
			for (int i = 0; i < v.Count; i++) if (v[i].HasRails) { k = i; break; }
			Check(k >= 0, "DVP-T1 a valid record exists (" + v.Count + " records)");
			Ind02Record before = v[k];
			string snap = string.Join(",", before.Rails.Select(r => r.Kind + ":" + r.Price.ToString("R")));
			var times = Charts.EsTimes(D0.AddDays(2).AddMinutes(5), D0.AddDays(3), 5).ToList();
			foreach (var t in times) h.Next(t);
			var v2 = h.Model.View();
			int idx = -1; for (int i = 0; i < v2.Count; i++) if (v2[i].Time == before.Time) idx = i;
			Check(idx >= 0 && string.Join(",", v2[idx].Rails.Select(r => r.Kind + ":" + r.Price.ToString("R"))) == snap && v2[idx].YhatT == before.YhatT,
				"DVP-T1 record unchanged after later engine steps (copied by value)");
			// DVP-T2: the newest record's prices = DvpRails.Price(z) of the same snapshot
			var d = h.DvpHost;
			int ago = d.EndAgo(true, h.B.FullSymbolData.Current);
			DvpSnapshot raw = d.SnapshotRaw(ago);
			DvpRails rails = raw.valid ? d.RailsFor(raw) : null;
			Ind02Record last = h.Model.Last;
			bool same = rails != null && last.HasRails && rails.Count == last.Rails.Length;
			for (int i = 0; same && i < rails.Count; i++) same = last.Rails[i].Kind == rails.Items[i].kind && last.Rails[i].Price == rails.Price(rails.Items[i].z) && last.Rails[i].Z == rails.Items[i].z;
			Check(same, "DVP-T2 rail prices = DvpRails.Price(z) of the same snapshot (" + (rails == null ? 0 : rails.Count) + " rails)");
			Check(last.Time == d.Ring[0].time && last.YhatT == rails.YhatT && last.Sigma == rails.Sigma && last.Atr == raw.atr, "DVP-T2 record stamped on bar t with the t-1 fit values");
		}

		// ---------------------------------------------------------------- DVP-T3 / DVP-T4
		static void DVPT3_Gaps()
		{
			var st = new Ind02Style();
			var v = Store02(Rec2(D0, 2, ELevelKind.DvpPoc, 0.0, 100.0), Rec2(D0.AddMinutes(1), 2, ELevelKind.DvpPoc, 0.0, 100.5), Rec2(D0.AddMinutes(2), 2),
				Rec2(D0.AddMinutes(3), 2, ELevelKind.DvpPoc, 0.0, 101.0), Rec2(D0.AddMinutes(4), 2, ELevelKind.DvpVah, 1.0, 103.0));
			var poc = Ind02Painter.Lines(v, 0, v.Count - 1, st, false).Where(l => l.Key == "POC").ToList();
			Check(poc.Count == 2 && poc[0].Points.Count == 2 && poc[1].Points.Count == 1, "DVP-T3 invalid record splits the POC line (" + poc.Count + ")");
			Check(poc.All(l => l.Points.All(p => p.Time != D0.AddMinutes(2))), "DVP-T3 no point on the gap record");
			Check(poc.All(l => l.Points.Zip(l.Points.Skip(1), (a, b) => (b.Time - a.Time).TotalMinutes).All(m => m == 1)), "DVP-T3 no segment across a gap");
			var va = Ind02Painter.Bands(v, 0, v.Count - 1, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.ValueArea });
			Check(va.Count == 0, "DVP-T3 VA band needs both VAH and VAL on the same record");
		}

		static void DVPT4_NodeJoin()
		{
			var st = new Ind02Style { NodeJoinMaxAtr = 0.5 };
			var v = Store02(Rec2(D0, 2, ELevelKind.DvpHvn, -1.0, 100.0, ELevelKind.DvpHvn, 1.0, 110.0),
				Rec2(D0.AddMinutes(1), 2, ELevelKind.DvpHvn, -1.0, 100.2, ELevelKind.DvpHvn, 1.0, 111.5),
				Rec2(D0.AddMinutes(2), 2, ELevelKind.DvpHvn, -1.0, 100.9, ELevelKind.DvpHvn, 1.0, 101.1));
			var hvn = Ind02Painter.Lines(v, 0, 2, st, false).Where(l => l.Kind == ELevelKind.DvpHvn).OrderBy(l => l.Points[0].Time).ThenBy(l => l.Points[0].Price).ToList();
			// 100 -> 100.2 joins (0.2 <= 1.0); 110 -> 111.5 does not (1.5 > 1.0); bar 2: 100.9 is nearest to 100.2 (0.7) and joins, 101.1 starts new
			Check(hvn.Count == 4, "DVP-T4 node lines " + hvn.Count);
			var main = hvn.FirstOrDefault(l => l.Points.Count == 3);
			Check(main != null && main.Points[0].Price == 100 && main.Points[1].Price == 100.2 && main.Points[2].Price == 100.9, "DVP-T4 nearest same-kind node within NodeJoinMaxAtr x ATR joins");
			Check(hvn.Count(l => l.Points.Count == 1) == 3, "DVP-T4 over the limit a new segment starts");
			var lv = Store02(Rec2(D0, 2, ELevelKind.DvpLvn, 0.0, 100.0), Rec2(D0.AddMinutes(1), 2, ELevelKind.DvpHvn, 0.0, 100.1));
			Check(Ind02Painter.Lines(lv, 0, 1, new Ind02Style { ShowLvn = true }, false).Count == 2, "DVP-T4 nodes join only the same kind");
		}

		// ---------------------------------------------------------------- DVP-T5 / DVP-T6
		static void DVPT5_ShadeModes()
		{
			var M = typeof(_IND_02_DvpBands.EDvpShadeMode);
			var expect = new Dictionary<_IND_02_DvpBands.EDvpShadeMode, EInd02Layer[]>
			{
				{ _IND_02_DvpBands.EDvpShadeMode.None, new EInd02Layer[0] },
				{ _IND_02_DvpBands.EDvpShadeMode.ValueArea, new[] { EInd02Layer.ValueArea } },
				{ _IND_02_DvpBands.EDvpShadeMode.ConfluenceTol, new[] { EInd02Layer.Confluence } },
				{ _IND_02_DvpBands.EDvpShadeMode.AcceptanceBuffer, new[] { EInd02Layer.Acceptance } },
				{ _IND_02_DvpBands.EDvpShadeMode.SigmaBands, new[] { EInd02Layer.Sigma } },
				{ _IND_02_DvpBands.EDvpShadeMode.ValueAreaAndTol, new[] { EInd02Layer.ValueArea, EInd02Layer.Confluence } },
				{ _IND_02_DvpBands.EDvpShadeMode.All, new[] { EInd02Layer.Sigma, EInd02Layer.ValueArea, EInd02Layer.Confluence, EInd02Layer.Acceptance } },
			};
			Check(Enum.GetValues(M).Length == 7, "DVP-T5 seven shade modes");
			var recs = new List<Ind02Record>();
			for (int i = 0; i < 3; i++)
				recs.Add(Rec2(D0.AddMinutes(i), 2, ELevelKind.DvpVal, -0.7, 98.0, ELevelKind.DvpPoc, 0.0, 100.0, ELevelKind.DvpVah, 0.7, 102.0,
					ELevelKind.DvpSigma, -1.0, 97.0, ELevelKind.DvpSigma, 1.0, 103.0, ELevelKind.DvpSigma, -2.0, 94.0, ELevelKind.DvpSigma, 2.0, 106.0,
					ELevelKind.DvpSigma, -3.0, 91.0, ELevelKind.DvpSigma, 3.0, 109.0));
			var v = Store02(recs.ToArray());
			foreach (var kv in expect)
			{
				Check(Ind02Painter.LayersOf(kv.Key).SequenceEqual(kv.Value), "DVP-T5 layers of " + kv.Key);
				var st = new Ind02Style { Shade = kv.Key, ShowSigma3 = true, BandOpacity = 0.2 };
				var bands = Ind02Painter.Bands(v, 0, 2, st);
				var layers = bands.Select(b => b.Layer).Distinct().ToList();
				Check(layers.SequenceEqual(kv.Value), "DVP-T5 polygons of " + kv.Key + " in layer order: " + string.Join(",", layers));
				Check(bands.Zip(bands.Skip(1), (a, b) => (int)a.Layer <= (int)b.Layer).All(x => x), "DVP-T5 draw order sigma -> VA -> conf -> acceptance (" + kv.Key + ")");
			}
			var sig = Ind02Painter.Bands(v, 0, 2, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.SigmaBands, ShowSigma3 = true, BandOpacity = 0.2 });
			Check(sig.Count == 3 && Near(sig.First(b => b.Key.Contains("1")).Opacity, 0.2) && Near(sig.First(b => b.Key.Contains("2")).Opacity, 0.2 * 0.66) && Near(sig.First(b => b.Key.Contains("3")).Opacity, 0.2 * 0.33),
				"DVP-T5 sigma opacities 1 / 0.66 / 0.33 x BandOpacity");
			Check(sig[0].Key.Contains("3") && sig[2].Key.Contains("1"), "DVP-T5 outer sigma band drawn first");
			var va = Ind02Painter.Bands(v, 0, 2, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.ValueArea })[0];
			Check(va.Hi.All(x => x == 102) && va.Lo.All(x => x == 98) && va.Times.Count == 3, "DVP-T5 ValueArea band between DvpVal and DvpVah");
			var sig2 = Ind02Painter.Bands(v, 0, 2, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.SigmaBands, ShowSigma2 = false });
			Check(sig2.Count == 1, "DVP-T5 a sigma pair is shaded only when its ShowSigmaN is on");
		}

		static void DVPT6_Ribbons()
		{
			var v = Store02(Rec2(D0, 4, ELevelKind.DvpPoc, 0.0, 100.0, ELevelKind.DvpSigma, 1.0, 105.0), Rec2(D0.AddMinutes(1), 4, ELevelKind.DvpPoc, 0.0, 101.0, ELevelKind.DvpSigma, 1.0, 106.0));
			var conf = Ind02Painter.Bands(v, 0, 1, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.ConfluenceTol, ConfTol = 0.30 });
			Check(conf.Count == 1 && conf[0].Key == "POC" && Near(conf[0].Hi[0], 101.2) && Near(conf[0].Lo[0], 98.8) && Near(conf[0].Hi[1], 102.2), "DVP-T6 ConfluenceTol ribbon = rail ± 0.30 x ATR (sigma rails excluded)");
			var acc = Ind02Painter.Bands(v, 0, 1, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.AcceptanceBuffer });
			Check(acc.Count == 1 && Near(acc[0].Hi[0], 100.4) && Near(acc[0].Lo[0], 99.6), "DVP-T6 AcceptanceBuffer ribbon = rail ± 0.10 x ATR (DvpAccept.Delta)");
			Check(new Ind02Style().AcceptDelta == DvpAccept.Delta && new Harness02().DvpAcceptDelta == DvpAccept.Delta, "DVP-T6 default acceptance delta = DvpAccept.Delta");
			var withSig = Ind02Painter.Bands(v, 0, 1, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.ConfluenceTol, RibbonOnSigma = true });
			Check(withSig.Count == 2, "DVP-T6 RibbonOnSigma adds ribbons around the sigma rails");
			var off = Ind02Painter.Bands(v, 0, 1, new Ind02Style { Shade = _IND_02_DvpBands.EDvpShadeMode.ConfluenceTol, ShowPoc = false });
			Check(off.Count == 0, "DVP-T6 ribbons only around active (switched-on) rails");
		}

		// ---------------------------------------------------------------- DVP-T7
		static void DVPT7_Styling()
		{
			Check(new Ind02Record { Warming = true }.Dim && new Ind02Record { Warming = true }.Dashed, "DVP-T7 warming -> dimmed + dashed");
			Check(new Ind02Record { Calibrating = true }.Dim && new Ind02Record { Calibrating = true }.Dashed, "DVP-T7 calibrating -> dimmed + dashed");
			Check(new Ind02Record { LowR2 = true }.Dim && !new Ind02Record { LowR2 = true }.Dashed, "DVP-T7 lowR2 -> dimmed");
			Check(new Ind02Record { RollTruncated = true }.Dim && !new Ind02Record { RollTruncated = true }.Dashed, "DVP-T7 rollTruncated -> dimmed");
			float w; System.Drawing.Drawing2D.DashStyle ds; double a;
			Ind02Painter.PenStyle(new Ind02Line { Kind = ELevelKind.DvpPoc }, true, false, out w, out ds, out a);
			Check(w == 2f && ds == System.Drawing.Drawing2D.DashStyle.Solid && a == 0.5, "DVP-T7 POC 2 px solid, dimmed alpha x 0.5");
			Ind02Painter.PenStyle(new Ind02Line { Kind = ELevelKind.DvpLvn }, false, false, out w, out ds, out a);
			Check(w == 1f && ds == System.Drawing.Drawing2D.DashStyle.Dot && a == 1.0, "DVP-T7 LVN dotted");
			Ind02Painter.PenStyle(new Ind02Line { Kind = ELevelKind.DvpSigma }, false, false, out w, out ds, out a);
			Check(ds == System.Drawing.Drawing2D.DashStyle.Dash, "DVP-T7 sigma dashed");
			Ind02Painter.PenStyle(new Ind02Line { Kind = ELevelKind.DvpVah }, false, true, out w, out ds, out a);
			Check(ds == System.Drawing.Drawing2D.DashStyle.Dash, "DVP-T7 warming line dashed");
			var cross = Ind02Model.Make(5, D0, 100, new DvpSnapshot { valid = false, crossesRoll = true, deg = -1, r2 = double.NaN }, null, null);
			Check(!cross.Valid && cross.Rails == null && cross.CrossesRoll, "DVP-T7 crossesRoll (SnapshotRaw) -> gap, no rails");
			Check(Ind02Painter.Badge(new Ind02Record { Warming = true, Deg = 2, DegChanged = true }, new Ind02Style()).Contains("WARMUP") && Ind02Painter.Badge(new Ind02Record { Warming = true, Deg = 2, DegChanged = true }, new Ind02Style()).Contains("DEG 2"), "DVP-T7 badge WARMUP / DEG d");
			Check(Ind02Painter.Badge(new Ind02Record { LowR2 = true, Deg = 1 }, new Ind02Style()).Contains("WEAK FIT") && Ind02Painter.Badge(new Ind02Record { RollTruncated = true, Deg = 1 }, new Ind02Style()).Contains("ROLL"), "DVP-T7 badge WEAK FIT / ROLL");
			// real run across the Dec-2024 roll: crossesRoll gaps and rollTruncated (dimmed) records appear; a gap record has no rails
			DateTime rd = new DateTime(2024, 12, 16);
			var h = RunEs02(rd.AddDays(-5).AddHours(17), rd.AddDays(3).AddHours(16), 15, x => x.DvpWinLen = 120, t => t >= rd.AddHours(17).AddMinutes(15) ? 30 : 0);
			var v = h.Model.View();
			int gaps = 0, trunc = 0, dimTrunc = 0;
			for (int i = 0; i < v.Count; i++) { if (v[i].CrossesRoll) { gaps++; if (v[i].HasRails) gaps += 1000; } if (v[i].RollTruncated) { trunc++; if (v[i].HasRails && v[i].Dim) dimTrunc++; } }
			Check(gaps > 0 && gaps < 1000, "DVP-T7 crossesRoll records are gaps (" + gaps + ")");
			Check(trunc > 0 && dimTrunc == trunc, "DVP-T7 rollTruncated records are dimmed (" + trunc + ")");
		}

		// ---------------------------------------------------------------- DVP-T8
		static void DVPT8_Manifold()
		{
			DateTime rd = new DateTime(2024, 12, 16);
			int checkedNormal = 0, checkedTrunc = 0, bad = 0;
			var h = new Harness02(); Charts.Es(h.B, 15); h.ShowManifoldPanel = true; h.DvpWinLen = 120; h.Start();
			var times = Charts.EsTimes(rd.AddDays(-5).AddHours(17), rd.AddDays(3).AddHours(16), 15).ToList();
			for (int i = 0; i < times.Count; i++)
			{
				h.Next(times[i], times[i] >= rd.AddHours(17).AddMinutes(15) ? 30 : 0);
				var d = h.DvpHost;
				int ago = d.EndAgo(true, h.B.FullSymbolData.Current);
				DvpSnapshot raw = d.SnapshotRaw(ago);
				if (raw == null || !raw.valid) continue;
				DvpFit fit = d.FitFor(raw);
				DvpRails rails = d.RailsFor(raw);
				var man = new DvpManifold(d.Config.manRows, d.Config.splitFlow);
				bool ok = IndicatorDvpHost.BuildManifold(man, fit, d.Ring, ago, d.Config, 0.25);
				if (!ok || !raw.manValid) continue;
				double poc = rails.Items.Take(rails.Count).First(r => r.kind == ELevelKind.DvpPoc).z;
				double vah = rails.Items.Take(rails.Count).First(r => r.kind == ELevelKind.DvpVah).z, val = rails.Items.Take(rails.Count).First(r => r.kind == ELevelKind.DvpVal).z;
				if (man.PocZ != poc || man.VaHiZ != vah || man.VaLoZ != val) bad++;
				if (fit.n < d.Config.winLen) checkedTrunc++; else checkedNormal++;
			}
			Check(bad == 0 && checkedNormal > 20, "DVP-T8 display-copy manifold POC / VA z = the rails' z (" + checkedNormal + " windows, " + bad + " bad)");
			Check(checkedTrunc > 0, "DVP-T8 n < winLen after roll truncation uses the last fit.n ring bars (" + checkedTrunc + " windows)");
			h.Last(); h.Next(times[times.Count - 1].AddMinutes(15));
			var s = h.Published;
			Check(s != null && s.Panel != null && s.Panel.Valid && s.Panel.Rows.Length > 0 && s.Panel.Poc >= 0, "DVP-T8 panel published for the newest bar");
			var l = h.Model.Last;
			double pz = l.Rails.First(r => r.Kind == ELevelKind.DvpPoc).Z;
			Check(Math.Abs(s.Panel.RowZ[s.Panel.Poc] - pz) <= s.Panel.Wz, "DVP-T8 panel POC row at the POC rail z");
			Check(IndicatorDvpHost.BuildManifold(new DvpManifold(64, false), null, h.DvpHost.Ring, 1, h.DvpHost.Config, 0.25) == false, "DVP-T8 no fit -> NO MANIFOLD");
			var g = new Graphics();
			Ind02Painter.DrawPanel(g, CustomDrawView.From(new LinCoords(), new RectangleF(0, 0, 800, 400)), new Ind02Snapshot { Style = new Ind02Style { ShowManifoldPanel = true }, Panel = new Ind02Manifold(), Records = Store02(Rec2(D0, 1)) });
			Check(g.Calls.Contains("DrawString:NO MANIFOLD"), "DVP-T8 invalid panel shows NO MANIFOLD");
		}

		// ---------------------------------------------------------------- DVP-T9 / DVP-T10 / DVP-T11
		static void DVPT9_Validate()
		{
			var h = new Harness02(); Charts.Es(h.B, 5); h.DvpDegMode = EDvpDegMode.SelfCalibrate; h.DvpDegMax = 1;
			Check(Throws(h.Start) && h.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal) && l.Contains("IND-02 DvpConfig") && l.Contains("SelfCalibrate needs degMax")), "DVP-T9 degMax 1 with SelfCalibrate -> Error line, throw");
			var b = new Harness02(); Charts.Es(b.B, 5); b.DvpWinLen = 10; b.DvpVaPct = 70;
			Check(Throws(b.Start) && b.Out.Lines.Count(l => l.StartsWith("Error", StringComparison.Ordinal) && l.Contains("IND-02 DvpConfig")) >= 2, "DVP-T9 every Validate problem is an Error line");
			var c = new Harness02(); Charts.Es(c.B, 5); c.BandOpacity = 18;
			Check(Throws(c.Start) && c.Out.Lines.Any(l => l.Contains("BandOpacity") && l.Contains("0-1")), "DVP-T9 BandOpacity is a 0..1 fraction");
			var e = new Harness02(); Charts.Es(e.B, 5); e.DvpDataStream = 3;
			Check(Throws(e.Start) && e.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal) && l.Contains("DvpDataStream 3")), "DVP-T9 missing DVP stream -> Error, throw");
		}

		static void DVPT10_HostParity()
		{
			var cfg = new DvpConfig { enabled = true };
			for (int j = 0; j < 3; j++)
			{
				var a = IndicatorDvpHost.PivotConfig(cfg, 1, j, EAssetClass.Future);
				var b = new PriceActionConfig { enabled = true, dataStream = 1, layers = 1, strength = 20 << j, pivotMode = EPivotMode.Fractal, minBreakoutLayer = 0, role = "DVP-S" + (20 << j) }.ApplyPresetDefaults(EPriceActionPreset.Futures);
				Check(a.Canon() == b.Canon() && a.Validate() == null, "DVP-T10 futures pivot config R" + (j + 1) + " = startDvpPa + ApplyPresetDefaults(Futures)");
				var s = IndicatorDvpHost.PivotConfig(cfg, 1, j, EAssetClass.Stock);
				Check(s.Canon() != a.Canon() || s.Canon() == new PriceActionConfig { enabled = true, dataStream = 1, layers = 1, strength = 20 << j, pivotMode = EPivotMode.Fractal, minBreakoutLayer = 0, role = "DVP-S" + (20 << j) }.Canon(), "DVP-T10 stock pivot config has no futures preset");
			}
			var h = RunEs02(D0, D0.AddDays(1), 5);
			Check(h.DvpHost.EndAgo(true, h.B.FullSymbolData.Current) == 1, "DVP-T10 endAgo = 1 on Data1 closed bars");
			foreach (bool closed in new[] { true, false })
				Check(h.DvpHost.EndAgo(closed, h.B.FullSymbolData.Current + 1) == DvpHtf.EndAgo(closed, h.DvpHost.Ring.Count, h.DvpHost.Ring[0].bar, h.B.FullSymbolData.Current + 1), "DVP-T10 HTF endAgo follows DvpHtf.EndAgo (closed " + closed + ")");
			// roll resets reach the pivot engines first (pa.OnRoll before the bar): lattice parity across the roll is F-T17
			string src = File.ReadAllText(Path.Combine(RepoRoot(), "_IndicatorEngineHost.Function.CS"));
			string step = Body(src, "public bool Step(RingBar rb, int paBar, bool halfDay)", "public int EndAgo(");
			Check(step != null && step.IndexOf("Ring.Add(rb)") < step.IndexOf("pa.OnRoll") && step.IndexOf("pa.OnRoll") < step.IndexOf("pa.Add(") && step.IndexOf("pa.Add(") < step.IndexOf("Engine.OnBar"), "DVP-T10 step order: ring, pa.OnRoll, pa bar, OnBar");
		}

		static void DVPT11_Overrides()
		{
			foreach (bool conf in new[] { false, true })
				foreach (int ds in new[] { 1, 2 })
				{
					var h = new Harness02(); h.ShowConfMarkers = conf; h.DvpDataStream = ds;
					DvpConfig c = h.BuildDvpConfig();
					Check(c.enabled && c.useFib == conf && c.streams.Length == 1 && c.streams[0] == ds && !c.journalFits && !c.journalRails, "DVP-T11 overrides (conf " + conf + ", ds " + ds + ")");
				}
			string src = File.ReadAllText(Path.Combine(RepoRoot(), "_IndicatorEngineHost.Function.CS"));
			Check(src.Contains("Engine = new _DvpEngine(cfg, \"IND\", (root ?? \"\").ToUpperInvariant(), tick, rollDetect, rthKnown, null, warn, PaLabels);"), "DVP-T11 journal == null");
			var r = RunEs02(D0, D0.AddDays(2), 5, x => x.ShowConfMarkers = true);
			Check(r.DvpHost.Pa != null && r.DvpHost.Pa.Length == 3 && r.Model.View().Count > 0, "DVP-T11 ShowConfMarkers runs the lattice pivot engines");
		}

		// ---------------------------------------------------------------- IND-02 lifecycle + HTF + draw
		static void Ind02_Lifecycle()
		{
			var h = new Harness02(); Charts.Es(h.B, 5); h.Start();
			Check(h.Out.Lines.Count == 0 && h.Reg.Registers == 1, "IND-02 clean StartCalc logs nothing, registers once");
			var times = Charts.EsTimes(D0, D0.AddDays(3), 5).ToList();
			for (int i = 0; i < times.Count; i++) { if (i == times.Count - 1) h.Last(); h.Next(times[i]); }
			Check(h.Out.Lines.Count(l => l.Contains("IND-02 START")) == 1 && h.Out.Lines.Any(l => l.Contains("IND-02 START") && l.Contains("dvp(Data1 winLen 60")), "IND-02 one START line on the first bar");
			var v = h.Model.View();
			Check(v.Count == times.Count, "IND-02 one record per closed bar (" + v.Count + "/" + times.Count + ")");
			Check(!v[0].HasRails && v[v.Count - 1].HasRails, "IND-02 warm-up records are gaps, later records carry rails");
			var env = new FakeEnv { T0 = D0, Px = 1f / 5f * 2f, PTop = 6030, PBottom = 5970 };
			var g1 = h.Paint(EDrawPhases.BeforeSeries, env);
			Check(g1.Calls.Contains("DrawLines") && g1.Calls.Contains("FillPolygon") && g1.Saves == 1 && g1.Restores == 1 && g1.Clips == 1, "IND-02 BeforeSeries: ValueArea polygon + rail polylines " + string.Join(",", g1.Calls.Distinct()));
			var g2 = h.Paint(EDrawPhases.BeforeFGShapes, env);
			Check(g2.Calls.Any(q => q.StartsWith("DrawString:DVP Data1 deg 1", StringComparison.Ordinal)) && g2.Calls.Any(q => q.StartsWith("DrawString:POC ", StringComparison.Ordinal)), "IND-02 BeforeFGShapes: badge + right-edge labels");
			Check(h.Paint(EDrawPhases.AfterBGFill, env).Calls.Count == 0, "IND-02 other phases draw nothing");
			int before = h.Out.Lines.Count;
			var g3 = new Graphics { ThrowOn = n => n == "DrawLines" ? new InvalidOperationException("kaboom") : null };
			((IChartCustomDrawer)h).Draw(new DrawContext { graphics = g3, DrawRect = new RectangleF(0, 0, 4000, 400), Environment = env }, EDrawPhases.BeforeSeries);
			Check(h.Out.Lines.Count == before && g3.Restores == 1, "IND-02 draw fault only queued");
			h.Kill();
			Check(h.Out.Lines.Count(l => l.Contains("IND-02 draw fault") && l.Contains("kaboom")) == 1, "IND-02 Destroy drains the paint-thread log queue");
			Check(h.Reg.Unregisters == 1 && h.Paint(EDrawPhases.BeforeSeries, env).Calls.Count == 0, "IND-02 Destroy unregisters and clears");
			// stock chart runs too (calendar day, no rolls)
			var s = new Harness02(); Charts.Stock(s.B); s.Start();
			DateTime t0 = new DateTime(2024, 11, 4, 9, 31, 0);
			for (int d = 0; d < 3; d++) for (int m = 0; m < 390; m += 1) s.Next(t0.AddDays(d).AddMinutes(m));
			Check(s.Model.Count == 3 * 390 && s.Model.Last.HasRails && !s.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)), "IND-02 stock chart runs");
			// MaxHistoryRecords caps the store
			var m2 = new Harness02(); Charts.Es(m2.B, 1); m2.MaxHistoryRecords = 1000; m2.Start();
			foreach (var t in Charts.EsTimes(D0, D0.AddDays(1), 1)) m2.Next(t);
			Check(m2.Model.Count == 1000 && m2.Model.Dropped > 0, "IND-02 MaxHistoryRecords drops the oldest records");
			// conf markers: diamonds drawn at qualifying cluster prices
			var c = RunEs02(D0, D0.AddDays(4), 5, x => x.ShowConfMarkers = true);
			var cv = c.Model.View(); int withConf = 0;
			for (int i = 0; i < cv.Count; i++) if (cv[i].ConfPrice != null && cv[i].ConfPrice.Length > 0) { withConf++; if (cv[i].ConfFamilies.Any(f => f < DvpConst.MinFamilies)) withConf += 100000; }
			Check(withConf > 0 && withConf < 100000, "IND-02 DvpConf records hold only qualifying clusters (families >= 3): " + withConf);
		}

		static void Ind02_Htf()
		{
			var h = new Harness02(); Charts.Es(h.B, 1);
			var d2 = new BarsStub(); Charts.Es(d2, 5); h.TestStreams[2] = d2;
			h.DvpDataStream = 2; h.DvpWinLen = 30; h.Start();
			int closedHtf = 0;
			foreach (var t in Charts.EsTimes(D0.AddMinutes(1), D0.AddDays(1), 1))
			{
				// the Data2 5-minute bar containing t: its time is the bucket end; Status Close only on the bucket's last minute
				DateTime end = D0.AddMinutes(Math.Ceiling((t - D0).TotalMinutes / 5) * 5);
				double p = Charts.Price((int)(t - D0).TotalMinutes);
				if (d2.Time.Data.Count == 0 || d2.Time[0] != end) { Charts.Add(d2, end, p, p + 1, p - 1, p, 100); }
				else { int n = d2.Time.Data.Count - 1; d2.High.Data[n] = Math.Max(d2.High.Data[n], p + 1); d2.Low.Data[n] = Math.Min(d2.Low.Data[n], p - 1); d2.Close.Data[n] = p; }
				d2.Status = t == end ? EBarState.Close : EBarState.None;
				if (t == end) closedHtf++;
				h.Next(t);
			}
			var v = h.Model.View();
			bool onGrid = true; for (int i = 0; i < v.Count; i++) if ((v[i].Time - D0).TotalMinutes % 5 != 0) onGrid = false;
			Check(v.Count == closedHtf && onGrid, "IND-02 Data2 DVP: one record per closed HTF bar, stamped at HTF times (" + v.Count + "/" + closedHtf + ")");
			Check(v.Count > 0 && v[v.Count - 1].HasRails, "IND-02 Data2 DVP reaches valid rails");
			Check(Ind02Hs(EBarState.None, D0.AddMinutes(5), D0.AddMinutes(3)) == false && Ind02Hs(EBarState.None, D0.AddMinutes(5), D0.AddMinutes(5)) && Ind02Hs(EBarState.Close, D0.AddMinutes(5), D0), "IND-02 HtfClosedIndex rule: a forming HTF bar is never read");
		}

		static bool Ind02Hs(EBarState s, DateTime htf, DateTime d1) { return _IND_02_DvpBands.HtfClosed(s, htf, d1); }
	}
}
