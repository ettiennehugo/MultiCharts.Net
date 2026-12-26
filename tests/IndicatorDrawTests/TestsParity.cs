using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Strategy;

namespace IndicatorDrawTests
{
	sealed class RollProbe : _VolumeProfileFuturesBase
	{
		public RollProbe() : base(null) { }
		public BarsStub B { get { return Bars; } }
		public void Init() { Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true; StartCalc(); }
		public void Step() { stepRollDetector(); }
		public bool On() { return rollOn(1); }
		public bool Reset() { return rollResetOn(1); }
		public bool Mixed() { return rollMixedOn(1); }
		public RingBar Ring0() { return ringBarOf(1, 0); }
	}
	static partial class Program
	{
		static void FT16_RollParity()
		{
			var p = new RollProbe();
			var hh = new Harness(); hh.SetupEs();
			p.B.Info = hh.B.Info; p.B.Sessions.Clear(); p.B.Sessions.AddRange(hh.B.Sessions);
			p.Init();
			
			var host = Es(); host.StartRoll(EIndRollDetection.Auto, 8, s => { });
			host.Roll.BodyCheck = _IndicatorHostHelper.SpliceBodyCheck(EResolution.Minute, 15);
			DateTime rd = host.Roll.Dates.Where(d => d.Year == 2024 && d.Month == 12).Min();
			int bar = 0, mism = 0, resets = 0; double prev = double.NaN, px = 6000;
			var rng = new Random(5);
			for (DateTime t = rd.AddDays(-4).AddHours(17); t <= rd.AddDays(2).AddHours(16); t = t.AddMinutes(15))
			{
				if (t.TimeOfDay > new TimeSpan(16, 0, 0) && t.TimeOfDay <= new TimeSpan(17, 0, 0)) continue;
				if (t.DayOfWeek == DayOfWeek.Saturday || (t.DayOfWeek == DayOfWeek.Sunday && t.Hour < 17) || (t.DayOfWeek == DayOfWeek.Friday && t.Hour > 16)) continue;
				double o = px + (t.Date == rd.Date && t.Hour == 17 && t.Minute == 15 ? 30 : 0); double c = o + rng.Next(-3, 4) * 0.25; px = c;
				double h = Math.Max(o, c) + 0.5, l = Math.Min(o, c) - 0.5;
				bar++;
				var B = p.B; B.Time.Data.Add(t); B.Open.Data.Add(o); B.High.Data.Add(h); B.Low.Data.Add(l); B.Close.Data.Add(c); B.Volume.Data.Add(10); B.UpTicks.Data.Add(5); B.DownTicks.Data.Add(5);
				B.FullSymbolData.Current = bar; B.Status = EBarState.Close;
				p.Step(); bool on = p.On(), rs = p.Reset(), mx = p.Mixed(); RingBar sr = p.Ring0();
				HostRoll hr; RingBar ir = host.Step(new HostBar { bar = bar, time = t, o = o, h = h, l = l, c = c, v = 10, up = 5, down = 5, prevClose = prev }, out hr);
				prev = c;
				if (rs) resets++;
				bool same = on == hr.Event && rs == hr.Reset && mx == hr.Mixed && sr.bar == ir.bar && sr.tradingDay == ir.tradingDay && sr.rth == ir.rth && sr.rollBar == ir.rollBar && sr.rollMixed == ir.rollMixed;
				if (!same) { mism++; if (mism < 5) Console.WriteLine("F-T16 mismatch " + t + " on " + on + "/" + hr.Event + " rs " + rs + "/" + hr.Reset + " mx " + mx + "/" + hr.Mixed + " td " + sr.tradingDay + "/" + ir.tradingDay + " rth " + sr.rth + "/" + ir.rth); }
			}
			Check(bar > 300 && mism == 0, "F-T16 bar-by-bar roll parity with _VolumeProfileFuturesBase (rollOn / rollResetOn / rollMixedOn / ringBarOf): " + bar + " bars, " + mism + " mismatches");
			Check(resets >= 1, "F-T16 the Dec-2024 roll resets inside the run (" + resets + ")");
		}
	}
	sealed class DvpProbe : _VolumeProfileFuturesBase
	{
		public DvpProbe() : base(null) { }
		public BarsStub B { get { return Bars; } }
		public DvpConfig Cfg { get { return DvpConfig; } }
		public void Init(Action<DvpConfig> cfg) { Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true; cfg(DvpConfig); StartCalc(); }
		public void Calc() { stepRollDetector(); stepVpHelpers(); stepDvp(); }
		public DvpSnapshot Snap() { return dvpSnapshot(1); }
		public IReadOnlyList<LevelRef> Rails() { return dvpRails(1); }
		public bool Reset() { return rollResetOn(1); }
	}
	static partial class Program
	{
		static void FT17_Run(EDvpDegMode deg, EAssetClass hostClass, out int compared, out int valid, out int lattice, out int mism, out int rollResets)
		{
			var p = new DvpProbe();
			var hh = new Harness(); hh.SetupEs();
			p.B.Info = hh.B.Info; p.B.Sessions.Clear(); p.B.Sessions.AddRange(hh.B.Sessions);
			Action<DvpConfig> set = c => { c.enabled = true; c.winLen = 60; c.useFib = true; c.fibPivot = 3; c.fibNear = 50; c.journalFits = false; c.journalRails = false; c.degMode = deg; };
			p.Init(set);
			var host = Es(); host.StartRoll(EIndRollDetection.Auto, 8, s => { });
			host.Roll.BodyCheck = _IndicatorHostHelper.SpliceBodyCheck(EResolution.Minute, 15);
			var cfg = new DvpConfig(); set(cfg);
			var dvp = new IndicatorDvpHost(); dvp.Start(cfg, hostClass, "ES", 0.25, true, true, s => { });
			DateTime rd = host.Roll.Dates.Where(d => d.Year == 2024 && d.Month == 12).Min();
			int bar = 0; mism = 0; compared = 0; valid = 0; lattice = 0; rollResets = 0; double prev = double.NaN, px = 6000;
			var rng = new Random(7);
			for (DateTime t = rd.AddDays(-6).AddHours(17); t <= rd.AddDays(3).AddHours(16); t = t.AddMinutes(15))
			{
				if (t.TimeOfDay > new TimeSpan(16, 0, 0) && t.TimeOfDay <= new TimeSpan(17, 0, 0)) continue;
				if (t.DayOfWeek == DayOfWeek.Saturday || (t.DayOfWeek == DayOfWeek.Sunday && t.Hour < 17) || (t.DayOfWeek == DayOfWeek.Friday && t.Hour > 16)) continue;
				double o = px + (t.Date == rd.Date && t.Hour == 17 && t.Minute == 15 ? 30 : 0); double c = o + rng.Next(-8, 9) * 0.25 + Math.Sin(bar / 9.0) * 1.5; px = c;
				double h = Math.Max(o, c) + 0.25 * rng.Next(1, 6), l = Math.Min(o, c) - 0.25 * rng.Next(1, 6);
				double v = 100 + rng.Next(0, 400);
				bar++;
				var B = p.B; B.Time.Data.Add(t); B.Open.Data.Add(o); B.High.Data.Add(h); B.Low.Data.Add(l); B.Close.Data.Add(c); B.Volume.Data.Add(v); B.UpTicks.Data.Add(v / 2); B.DownTicks.Data.Add(v / 2);
				B.FullSymbolData.Current = bar; B.CurrentBar = bar; B.Status = EBarState.Close;
				p.Calc();
				HostRoll hr; RingBar rb = host.Step(new HostBar { bar = bar, cb = bar, time = t, o = o, h = h, l = l, c = c, v = v, up = v / 2, down = v / 2, prevClose = prev }, out hr);
				prev = c;
				dvp.Step(rb, bar, host.TodHalfDay(rb.tradingDay));
				if (rb.rollBar) rollResets++;
				int ago = dvp.EndAgo(true, bar);
				DvpSnapshot raw = dvp.SnapshotRaw(ago);
				DvpRails rails = raw != null && raw.valid ? dvp.RailsFor(raw) : null;
				DvpLattice lat = rails != null ? dvp.Lattice(raw, ago) : null;
				DvpSnapshot ss = p.Snap();
				var sr = p.Rails();
				compared++;
				bool okSnap = (ss == null) == (rails == null) && (ss == null || (ss.deg == raw.deg && ss.r2 == raw.r2 && ss.sigma == raw.sigma));
				var mine = new List<string>();
				if (rails != null) for (int i = 0; i < rails.Count; i++) mine.Add(rails.Items[i].kind + ":" + rails.Price(rails.Items[i].z).ToString("R"));
				if (lat != null) for (int i = 0; i < lat.Count; i++) mine.Add(ELevelKind.DvpFib + ":" + lat.Price[i].ToString("R"));
				var theirs = sr.Select(r => r.kind + ":" + r.price.ToString("R")).ToList();
				if (rails != null) valid++;
				if (lat != null && lat.Count > 0) lattice++;
				if (!okSnap || !mine.SequenceEqual(theirs)) { mism++; if (mism < 4 && hostClass == EAssetClass.Future) Console.WriteLine("F-T17 mismatch " + t + " snap " + okSnap + " mine " + mine.Count + " theirs " + theirs.Count + " " + string.Join(",", mine.Take(3)) + " | " + string.Join(",", theirs.Take(3))); }
			}
		}

		/// <summary>IND-00 §7.6 F-T17: the indicator DVP host (IndicatorEngineHost + IndicatorDvpHost) against the strategy's own stepRollDetector /
		/// stepVpHelpers / stepDvp on a _VolumeProfileFuturesBase (Table roll from the profile, futures pivot preset), bar by bar across the Dec-2024
		/// roll: snapshot (valid, deg, r2, sigma), every rail price and every lattice level (dvpRails publish order) must match.</summary>
		static void FT17_DvpParity()
		{
			int n, v, lat, mism, resets;
			FT17_Run(EDvpDegMode.Fixed1, EAssetClass.Future, out n, out v, out lat, out mism, out resets);
			Check(n > 600 && v > 300 && lat > 300 && mism == 0, "F-T17 DVP host parity (Fixed1): " + n + " bars, " + v + " valid, " + lat + " with lattice, " + mism + " mismatches");
			Check(resets >= 1, "F-T17 run crosses a roll reset (pa.OnRoll before the bar, StepDvp order) (" + resets + ")");
			FT17_Run(EDvpDegMode.SelfCalibrate, EAssetClass.Future, out n, out v, out lat, out mism, out resets);
			Check(n > 600 && mism == 0, "F-T17 DVP host parity (SelfCalibrate): " + n + " bars, " + v + " valid, " + mism + " mismatches");
			FT17_Run(EDvpDegMode.Fixed1, EAssetClass.Stock, out n, out v, out lat, out mism, out resets);
			Check(mism > 0, "F-T17 sensitivity: without the futures pivot preset the lattice differs (" + mism + " mismatches)");
		}
	}
}
