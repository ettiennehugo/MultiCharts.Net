using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Indicator;
using W = PowerLanguage.Indicator._IND_01_VolumeProfile.EProfileWindow;

namespace IndicatorDrawTests
{
	static partial class Program
	{
		// ---------------------------------------------------------------- fixtures
		static IndicatorEngineHost HostFor(Action<Harness> setup, DateTime firstBar, bool firstBarStep = true)
		{
			var h = new Harness(); setup(h);
			EAssetClass cls;
			var inputs = _IndicatorHostHelper.ReadInputs(h.B.Info, out cls);
			var host = new IndicatorEngineHost();
			var errs = new List<string>();
			host.Start(inputs, SessionReader.Read(h.B), errs.Add, errs.Add, 0);
			if (firstBarStep) host.FirstBar(SessionReader.Read(h.B), firstBar, "Future", "Exchange", "Volume", errs.Add, errs.Add);
			return host;
		}
		static IndicatorEngineHost Es() { return HostFor(h => h.SetupEs(), new DateTime(2024, 11, 4, 8, 0, 0)); }
		static IndicatorEngineHost Pltr() { return HostFor(h => h.SetupStock(), new DateTime(2024, 11, 4, 9, 31, 0)); }

		static Ind01Config Cfg(W w, double tick, EAssetClass cls)
		{
			return new Ind01Config { Window = w, Tick = tick, AssetClass = cls, MaxProfiles = 200, MaxHistoryRecords = 100000, BarPeriodMinutes = 1, CompositeSource = W.RthSession };
		}

		sealed class Feed
		{
			public IndicatorEngineHost Host; public Ind01Model Model; public int Bar;
			public Feed(IndicatorEngineHost host, Ind01Config cfg) { Host = host; Model = new Ind01Model(cfg, null); Model.Attach(new Ind01Calendar(host)); }
			public void Add(DateTime t, double o, double h, double l, double c, double v, bool roll = false)
			{
				Bar++;
				Model.OnBar(new RingBar { bar = Bar, time = t, o = o, h = h, l = l, c = c, v = v }, Host.ToEt(t), roll);
			}
			/// <summary>1-minute bars (bar-time zone) from start (exclusive) to end (inclusive); price p(i), volume v(i).</summary>
			public void Range(DateTime start, DateTime end, Func<DateTime, double> price, Func<DateTime, double> vol, int stepMin = 1)
			{
				for (DateTime t = start.AddMinutes(stepMin); t <= end; t = t.AddMinutes(stepMin)) { double p = price(t); Add(t, p, p + 0.25, p - 0.25, p, vol(t)); }
			}
		}
		static double Flat(DateTime t) { return 6000; }
		static double V100(DateTime t) { return 100; }

		// ---------------------------------------------------------------- F-T9 / VP-T3
		static void FT9_Sessions()
		{
			var es = Es();
			Check(es.HasRth && es.RthStartEt == new TimeSpan(9, 30, 0) && es.RthValueEndEt == new TimeSpan(16, 0, 0), "F-T9 ES RTH (09:30, 16:00] ET " + es.RthLabel);
			var f = new Feed(es, Cfg(W.RthSession, 0.25, EAssetClass.Future));
			// bars in Central time: Tue 2024-11-05 07:00 CT (08:00 ET) .. 16:00 CT, then the Wed session start
			f.Range(new DateTime(2024, 11, 5, 7, 0, 0), new DateTime(2024, 11, 5, 16, 0, 0), Flat, V100);
			f.Range(new DateTime(2024, 11, 5, 17, 0, 0), new DateTime(2024, 11, 6, 9, 0, 0), Flat, V100);
			var p = f.Model.Completed.FirstOrDefault();
			Check(p != null && p.Start == new DateTime(2024, 11, 5, 8, 31, 0) && p.End == new DateTime(2024, 11, 5, 15, 0, 0) && p.Bars == 390,
				"VP-T3 first bar after 09:30 ET included, 16:00 ET included, 16:01 excluded " + (p == null ? "none" : p.Start + "-" + p.End + " n" + p.Bars));
			// early close (day after Thanksgiving 2024-11-29) and no-RTH day (Thanksgiving 2024-11-28)
			var g = new Feed(Es(), Cfg(W.RthSession, 0.25, EAssetClass.Future));
			g.Range(new DateTime(2024, 11, 27, 7, 0, 0), new DateTime(2024, 11, 27, 16, 0, 0), Flat, V100);
			g.Range(new DateTime(2024, 11, 28, 7, 0, 0), new DateTime(2024, 11, 28, 12, 0, 0), Flat, V100);
			g.Range(new DateTime(2024, 11, 29, 7, 0, 0), new DateTime(2024, 11, 29, 16, 0, 0), Flat, V100);
			g.Range(new DateTime(2024, 12, 1, 17, 0, 0), new DateTime(2024, 12, 2, 9, 0, 0), Flat, V100);
			var days = g.Model.Completed.Select(x => x.Start.Date).ToList();
			Check(days.Count == 2 && days[0] == new DateTime(2024, 11, 27) && days[1] == new DateTime(2024, 11, 29), "VP-T3 no-RTH day gives no profile (" + string.Join(",", days.Select(d => d.ToString("MM-dd"))) + ")");
			var early = g.Model.Completed.LastOrDefault();
			TimeSpan ve = es.Clock.RthValueEndEt(new DateTime(2024, 11, 29));
			Check(early != null && ve < new TimeSpan(16, 0, 0) && es.ToEt(early.End).TimeOfDay == ve, "VP-T3 early-close day ends at RthValueEndEt " + ve);
			// CL: exchangeRth converted from exchange (Central) time to ET, not 09:30-16:00
			var cl = HostFor(h =>
			{
				h.SetupEs(); var i = h.B.Info; i.Name = "@CL"; i.Exchange = "NYMEX"; i.MinMove = 1; i.PriceScale = 100; i.BigPointValue = 1000;
				i.ASymbolInfo2.SymbolRoot = "CL"; i.ASymbolInfo2.BigPointValue = 1000;
			}, new DateTime(2024, 11, 4, 8, 0, 0));
			Check(cl.HasRth && cl.RthStartEt == new TimeSpan(9, 0, 0) && cl.RthValueEndEt == new TimeSpan(14, 30, 0), "VP-T3 CL RTH from exchangeRth in ET " + cl.RthLabel);
			// stock: (09:30, 16:00] ET
			var st = Pltr();
			var cal = new Ind01Calendar(st);
			DateTime td;
			Check(st.HasRth && cal.InRth(new DateTime(2024, 11, 5, 9, 31, 0), out td) && cal.InRth(new DateTime(2024, 11, 5, 16, 0, 0), out td)
				&& !cal.InRth(new DateTime(2024, 11, 5, 16, 1, 0), out td) && !cal.InRth(new DateTime(2024, 11, 5, 9, 30, 0), out td), "VP-T3 stock RTH (09:30, 16:00]");
			Check(!cal.InRth(new DateTime(2024, 11, 29, 13, 30, 0), out td) && cal.InRth(new DateTime(2024, 11, 29, 13, 0, 0), out td) && !cal.InRth(new DateTime(2024, 11, 28, 11, 0, 0), out td), "VP-T3 stock early close / holiday");
			// week key and Globex date key
			var c2 = new Ind01Calendar(es);
			Check(c2.TradeDate(new DateTime(2024, 11, 4, 19, 0, 0)) == new DateTime(2024, 11, 5) && c2.TradeDate(new DateTime(2024, 11, 5, 17, 0, 0)) == new DateTime(2024, 11, 5), "F-T9 Globex date key from GlobexDateEt");
		}

		// ---------------------------------------------------------------- VP-T4
		static void VPT4_Globex()
		{
			var f = new Feed(Es(), Cfg(W.GlobexDay, 0.25, EAssetClass.Future));
			f.Range(new DateTime(2024, 11, 4, 17, 0, 0), new DateTime(2024, 11, 5, 16, 0, 0), Flat, V100);   // Globex day Tue
			f.Range(new DateTime(2024, 11, 5, 17, 0, 0), new DateTime(2024, 11, 6, 16, 0, 0), Flat, V100);   // Wed
			f.Range(new DateTime(2024, 11, 6, 17, 0, 0), new DateTime(2024, 11, 6, 18, 0, 0), Flat, V100);
			var c = f.Model.Completed;
			Check(c.Count == 2 && c[0].Start == new DateTime(2024, 11, 4, 17, 1, 0) && c[0].End == new DateTime(2024, 11, 5, 16, 0, 0) && c[1].Start == new DateTime(2024, 11, 5, 17, 1, 0), "VP-T4 key changes across 18:00 ET");
			// Thanksgiving 2024-11-28: holiday halt ends the Globex window
			var host = Es();
			TimeSpan? halt = host.Clock.HolidayHaltEt(new DateTime(2024, 11, 28));
			var g = new Feed(host, Cfg(W.GlobexDay, 0.25, EAssetClass.Future));
			g.Range(new DateTime(2024, 11, 27, 17, 0, 0), new DateTime(2024, 11, 28, 15, 0, 0), Flat, V100);
			g.Range(new DateTime(2024, 11, 28, 17, 0, 0), new DateTime(2024, 11, 28, 18, 0, 0), Flat, V100);
			var thx = g.Model.Completed.FirstOrDefault();
			Check(halt != null && thx != null && host.ToEt(thx.End).TimeOfDay <= halt.Value && host.ToEt(thx.End).Date == new DateTime(2024, 11, 28), "VP-T4 holiday halt ends the window " + halt);
		}

		// ---------------------------------------------------------------- F-T10 / VP-T10
		static List<DateTime> Days(DateTime from, int n)
		{
			var r = new List<DateTime>();
			for (DateTime d = from; r.Count < n; d = d.AddDays(1)) if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday) r.Add(d);
			return r;
		}

		static void FT10_FTod()
		{
			var cfg = Cfg(W.RthSession, 0.01, EAssetClass.Stock);
			cfg.WeightMode = _IND_01_VolumeProfile.EVolumeWeightMode.FTodNormalized; cfg.FTodSessions = 20; cfg.FTodMinSessions = 10; cfg.FTodMaxMultiplier = 5.0; cfg.FTodRescale = true;
			var f = new Feed(Pltr(), cfg);
			var days = Days(new DateTime(2024, 11, 4), 12);   // 11-04 .. 11-19, no NYSE holiday
			foreach (var d in days)
			{
				bool last = d == days[days.Count - 1];
				f.Range(d.AddHours(9).AddMinutes(30), d.AddHours(10), t => 20 + (t.Minute % 7) * 0.01, t => last && t.Minute == 45 ? 10000 : 100);
			}
			var snap = f.Model.BuildSnapshot(1, new Ind01Style(), false);
			var bars = new List<Ind01Bar>(); for (int i = 0; i < snap.Bars.Count; i++) bars.Add(snap.Bars[i]);
			var day10 = bars.Where(b => b.time.Date == days[9]).ToList();   // 10th session: only 9 prior sessions
			var day11 = bars.Where(b => b.time.Date == days[10]).ToList();
			var day12 = bars.Where(b => b.time.Date == days[11]).ToList();
			Check(day10.All(b => b.fallback && b.w == b.v), "F-T10 fewer than 10 prior sessions -> raw fallback");
			Check(day11.All(b => !b.fallback && Near(b.w, 100)), "F-T10 causal median of prior completed sessions");
			var spike = day12.First(b => b.time.Minute == 45);
			Check(!spike.fallback && Near(spike.w, 500), "F-T10 cap at FTodMaxMultiplier (10000 -> 5 x 100) " + spike.w);
			var p = f.Model.Completed.Last();
			Check(p.ModeBadge == "F-TOD", "VP-T10 badge F-TOD " + p.ModeBadge);
			Check(f.Model.Completed[0].ModeBadge == "F-TOD*", "VP-T10 fallback badge F-TOD*");
			var dev = snap.Profiles.Last();
			Check(Near(dev.Total(true), day12.Sum(b => b.v), 1e-9), "VP-T10 rescale keeps totals equal");
			// half-day exclusion (calendar side; _TodNormaliser drops halfDay sessions)
			var cal = new Ind01Calendar(Pltr());
			Check(cal.TodHalfDay(new DateTime(2024, 11, 29)) && !cal.TodHalfDay(new DateTime(2024, 11, 27)), "F-T10 stock half day = NYSE early close");
			var fc = new Ind01Calendar(Es());
			Check(fc.TodHalfDay(new DateTime(2024, 11, 29)) && !fc.TodHalfDay(new DateTime(2024, 11, 27)), "F-T10 futures half day");
			// bucket: 5-minute buckets on 1-minute bars divide the bucket median by barsPerBucket (5)
			var cb = Cfg(W.RthSession, 0.01, EAssetClass.Stock);
			cb.WeightMode = _IND_01_VolumeProfile.EVolumeWeightMode.FTodNormalized; cb.FTodMinSessions = 10; cb.FTodBucketMinutes = 5; cb.BarPeriodMinutes = 1;
			var fb = new Feed(Pltr(), cb);
			foreach (var d in days) { bool last = d == days[days.Count - 1]; fb.Range(d.AddHours(9).AddMinutes(30), d.AddHours(10), t => 20, t => last && t.Minute == 47 ? 10000 : 100); }
			var sb = fb.Model.BuildSnapshot(1, new Ind01Style(), false);
			Ind01Bar sp = default(Ind01Bar);
			for (int i = 0; i < sb.Bars.Count; i++) if (sb.Bars[i].time == days[11].AddHours(9).AddMinutes(47)) sp = sb.Bars[i];
			Check(!sp.fallback && Near(sp.w, 500), "VP-T10 bucket median / barsPerBucket " + sp.w);
		}

		// ---------------------------------------------------------------- VP-T1 / VP-T2
		static void VPT1_Accumulator()
		{
			var u = new _ProfileMath.Accumulator(0.25); u.Add(1, DateTime.MinValue, 100, 101, 100, 100.5, 50, 2);
			Check(u.rows.Count == 5 && u.rows.Values.All(x => Near(x, 10)), "VP-T1 BarUniform spreads evenly over 5 rows");
			var c = new _ProfileMath.Accumulator(0.25); c.Add(1, DateTime.MinValue, 100, 101, 100, 100.5, 50, 1);
			Check(c.rows.Count == 1 && Near(c.rows[_ProfileMath.Key(100.5, 0.25)], 50), "VP-T1 Close");
			var t = new _ProfileMath.Accumulator(0.25); t.Add(1, DateTime.MinValue, 100, 101, 100, 100.5, 50, 3);
			Check(t.rows.Count == 1 && t.rows.ContainsKey(_ProfileMath.Key((101 + 100 + 100.5) / 3, 0.25)), "VP-T1 Typical");
		}

		static void VPT2_ValueArea()
		{
			var acc = new _ProfileMath.Accumulator(0.25);
			double[] v = { 5, 10, 40, 80, 30, 10, 5 };
			for (int i = 0; i < v.Length; i++) acc.AddRow(_ProfileMath.Key(100 + i * 0.25, 0.25), v[i]);
			var p = Ind01Model.BuildRows(acc, null, 0.25, true, _IND_01_VolumeProfile.EVolumeWeightMode.Raw, false, 0.70, 0.12);
			int lo, hi, poc; _ProfileMath.ValueAreaExpansion(v, 0.70, out lo, out hi, out poc);
			Check(p.Poc == poc && p.VaLo == lo && p.VaHi == hi && Near(p.PocPrice, 100.75), "VP-T2 POC/VAH/VAL = _ProfileMath at 0.70");
		}

		// ---------------------------------------------------------------- VP-T5 / VP-T6
		static void VPT5_WeeklyRoll()
		{
			var f = new Feed(Es(), Cfg(W.Weekly, 0.25, EAssetClass.Future));
			f.Range(new DateTime(2024, 12, 8, 17, 0, 0), new DateTime(2024, 12, 9, 16, 0, 0), Flat, V100, 5);
			f.Add(new DateTime(2024, 12, 9, 17, 5, 0), 6000, 6001, 5999, 6000, 100, true);   // roll bar mid-week
			f.Range(new DateTime(2024, 12, 9, 17, 5, 0), new DateTime(2024, 12, 10, 16, 0, 0), Flat, V100, 5);
			f.Range(new DateTime(2024, 12, 15, 17, 0, 0), new DateTime(2024, 12, 15, 18, 0, 0), Flat, V100, 5);
			var c = f.Model.Completed;
			Check(c.Count == 2 && c[0].CrossesRoll && !c[0].PostRoll && c[1].PostRoll && c[1].Start == new DateTime(2024, 12, 9, 17, 5, 0), "VP-T5 weekly roll split marks crossesRoll");
		}

		static void VPT6_Composite()
		{
			var cfg = Cfg(W.CompositeN, 0.25, EAssetClass.Future); cfg.CompositeSessions = 3; cfg.CompositeSource = W.RthSession; cfg.CompositeIncludeDeveloping = false;
			var f = new Feed(Es(), cfg);
			f.Range(new DateTime(2024, 11, 5, 8, 30, 0), new DateTime(2024, 11, 5, 15, 0, 0), Flat, V100);
			f.Range(new DateTime(2024, 11, 6, 8, 30, 0), new DateTime(2024, 11, 6, 10, 0, 0), Flat, V100);
			var s = f.Model.BuildSnapshot(1, new Ind01Style(), false);
			Check(s.Composite != null && s.Composite.Bars == 390 && Near(s.Composite.Total(true), 39000), "VP-T6 composite uses completed sessions only");
			f.Range(new DateTime(2024, 11, 6, 10, 0, 0), new DateTime(2024, 11, 6, 15, 0, 0), Flat, V100);
			f.Add(new DateTime(2024, 11, 7, 8, 31, 0), 6000, 6001, 5999, 6000, 100, true);   // roll on the next session
			f.Range(new DateTime(2024, 11, 7, 8, 31, 0), new DateTime(2024, 11, 7, 15, 0, 0), Flat, V100);
			f.Range(new DateTime(2024, 11, 8, 8, 30, 0), new DateTime(2024, 11, 8, 9, 0, 0), Flat, V100);
			s = f.Model.BuildSnapshot(2, new Ind01Style(), false);
			Check(s.Composite != null && s.Composite.Bars == 390 && s.Composite.RollCut && s.Composite.Start == new DateTime(2024, 11, 7, 8, 31, 0), "VP-T6 composite cut at the roll (ROLL-CUT)");
		}

		// ---------------------------------------------------------------- VP-T7b / VP-T7c / VP-T8
		static void VPT7b_Presets()
		{
			var P = _IND_01_VolumeProfile.ECustomWindowsPreset.Auto;
			List<Ind01Slice> s; string bad;
			Check(Ind01Windows.TryParse(Ind01Windows.SpecOf(P, EAssetClass.Future, null), out s, out bad) && s.Count == 4, "VP-T7b Auto future -> FuturesGlobexRth (4)");
			Check(Ind01Windows.TryParse(Ind01Windows.SpecOf(P, EAssetClass.Stock, null), out s, out bad) && s.Count == 5, "VP-T7b Auto stock -> EquitiesExtendedRth (5)");
			Check(Ind01Windows.SpecOf(_IND_01_VolumeProfile.ECustomWindowsPreset.EquitiesRthOnly, EAssetClass.Stock, null) == Ind01Windows.EquitiesRthOnly
				&& Ind01Windows.SpecOf(_IND_01_VolumeProfile.ECustomWindowsPreset.Custom, EAssetClass.Stock, "10:00-11:00") == "10:00-11:00", "VP-T7b named presets / Custom verbatim");
			foreach (string spec in new[] { Ind01Windows.FuturesGlobexRth, Ind01Windows.EquitiesExtendedRth, Ind01Windows.EquitiesRthOnly })
				Check(Ind01Windows.TryParse(spec, out s, out bad), "VP-T7b preset passes validation " + spec);
			// RTH-only stock series: pre / post slices stay empty
			var cfg = Cfg(W.CustomWindows, 0.01, EAssetClass.Stock); cfg.Preset = P;
			var f = new Feed(Pltr(), cfg);
			foreach (var d in Days(new DateTime(2024, 11, 4), 3)) f.Range(d.AddHours(9).AddMinutes(30), d.AddHours(16), t => 20, V100);
			var lanes = new HashSet<int>(f.Model.Completed.Select(p => p.Lane));
			Check(!lanes.Contains(0) && !lanes.Contains(4) && lanes.Contains(1) && lanes.Contains(2) && lanes.Contains(3), "VP-T7b empty pre/post slices skipped on RTH-only stock " + string.Join(",", lanes));
			// VP-T7c trade-date placement
			var es = new Ind01Calendar(Es()); var st = new Ind01Calendar(Pltr());
			List<Ind01Slice> fs; Ind01Windows.TryParse(Ind01Windows.FuturesGlobexRth, out fs, out bad);
			List<Ind01Slice> ss; Ind01Windows.TryParse(Ind01Windows.EquitiesExtendedRth, out ss, out bad);
			long dk = new DateTime(2024, 11, 5).Ticks / TimeSpan.TicksPerDay;
			Check(Ind01Model.SliceKey(es, fs[0], new DateTime(2024, 11, 4, 20, 0, 0)) == dk && Ind01Model.SliceKey(es, fs[0], new DateTime(2024, 11, 5, 9, 0, 0)) == dk, "VP-T7c futures overnight slice -> next trade date");
			Check(Ind01Model.SliceKey(st, ss[4], new DateTime(2024, 11, 5, 17, 0, 0)) == dk, "VP-T7c equities 16:00-20:00 -> same trade date");
		}

		static void VPT8_SliceMembership()
		{
			var st = new Ind01Calendar(Pltr());
			List<Ind01Slice> s; string bad; Ind01Windows.TryParse(Ind01Windows.EquitiesRthOnly, out s, out bad);
			DateTime t = new DateTime(2024, 11, 5, 10, 30, 0);
			Check(Ind01Model.SliceKey(st, s[0], t) != long.MinValue && Ind01Model.SliceKey(st, s[1], t) == long.MinValue, "VP-T8 10:30 bar belongs only to the slice ending 10:30");
			Check(Ind01Model.SliceKey(st, s[2], new DateTime(2024, 11, 29, 13, 30, 0)) == long.MinValue && Ind01Model.SliceKey(st, s[1], new DateTime(2024, 11, 29, 12, 30, 0)) != long.MinValue, "VP-T8 early-close clamping");
			Check(Ind01Model.SliceKey(st, s[1], new DateTime(2024, 11, 28, 11, 0, 0)) == long.MinValue, "VP-T8 holiday skipped");
			var es = new Ind01Calendar(Es());
			Check(Ind01Model.SliceKey(es, s[1], new DateTime(2024, 11, 28, 11, 0, 0)) == long.MinValue, "VP-T8 futures no-RTH day skips RTH slice");
		}

		// ---------------------------------------------------------------- VP-T11
		static void VPT11_NakedPoc()
		{
			var cfg = Cfg(W.RthSession, 0.25, EAssetClass.Future); cfg.NakedPocTickTolerance = 1;
			var f = new Feed(Es(), cfg);
			f.Range(new DateTime(2024, 11, 5, 8, 30, 0), new DateTime(2024, 11, 5, 15, 0, 0), t => 6000, V100);   // POC 6000
			f.Range(new DateTime(2024, 11, 6, 8, 30, 0), new DateTime(2024, 11, 6, 9, 0, 0), t => 6010, V100);
			var s = f.Model.BuildSnapshot(1, new Ind01Style(), false);
			Check(s.Extend.Length >= 1 && s.Extend[0] == DateTime.MaxValue, "VP-T11 untouched POC extends to the right edge");
			f.Add(new DateTime(2024, 11, 6, 9, 1, 0), 6001, 6001, 6000.25, 6001, 100);   // within 1 tick
			f.Add(new DateTime(2024, 11, 6, 9, 2, 0), 6000, 6000, 6000, 6000, 100);
			s = f.Model.BuildSnapshot(2, new Ind01Style(), false);
			Check(s.Extend[0] == new DateTime(2024, 11, 6, 9, 1, 0), "VP-T11 naked POC ends on the first later touch within tolerance");
		}

		// ---------------------------------------------------------------- VP-T14
		static void VPT14_Visible()
		{
			var store = new CustomDrawChunkStore<Ind01Bar>(8);
			var acc = new _ProfileMath.Accumulator(0.25);
			DateTime t0 = new DateTime(2024, 11, 5, 9, 0, 0);
			for (int i = 0; i < 100; i++)
			{
				double p = 6000 + (i % 13) * 0.5;
				var b = new Ind01Bar { bar = i + 1, time = t0.AddMinutes(i), o = p, h = p + 1, l = p - 0.5, c = p + 0.25, v = 10 + i, w = 10 + i };
				store.Append(b);
				if (i >= 20 && i <= 60) acc.Add(b.bar, b.time, b.o, b.h, b.l, b.c, b.v, 2);
			}
			store.Publish();
			bool sampled;
			var p1 = Ind01Model.BuildVisible(store.Snapshot(), t0.AddMinutes(20), t0.AddMinutes(60), 1000, 2, false, 0.25, 0.7, 0.12, out sampled);
			double[] ap, av; acc.Dense(out ap, out av);
			bool same = p1 != null && p1.Prices.Length == ap.Length;
			for (int i = 0; same && i < ap.Length; i++) same = Near(p1.Prices[i], ap[i]) && Near(p1.Active[i], av[i]);
			Check(same && !sampled, "VP-T14 dense-bin result equals the Accumulator for the same bars");
			var p2 = Ind01Model.BuildVisible(store.Snapshot(), t0.AddMinutes(-500), t0.AddMinutes(5000), 1000, 2, false, 0.25, 0.7, 0.12, out sampled);
			Check(p2 != null && p2.Bars == 100 && p2.Start == t0 && p2.End == t0.AddMinutes(99), "VP-T14 range clamped to the records");
			var p3 = Ind01Model.BuildVisible(store.Snapshot(), t0, t0.AddMinutes(99), 30, 2, false, 0.25, 0.7, 0.12, out sampled);
			Check(sampled && p3.Sampled && p3.Bars <= 30, "VP-T14 bar cap sets SAMPLED");
			// the painter clamps the view to [first, last] record time
			var painter = new Ind01Painter();
			var snap = new Ind01Snapshot { Bars = store.Snapshot(), Style = new Ind01Style { Window = W.VisibleRange }, Tick = 0.25, Revision = 1 };
			var c = new LinCoords { T0 = t0.AddMinutes(-50) };
			var v = CustomDrawView.From(c, new System.Drawing.RectangleF(0, 0, 1000, 400));
			var vp = painter.Visible(v, snap);
			Check(vp != null && vp.Bars == 100 && painter.Visible(v, snap) == vp && painter.VisibleBuilds == 1, "VP-T14 painter clamp + cache");
		}
	}
}
