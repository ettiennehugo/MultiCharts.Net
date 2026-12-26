using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Indicator;
using PowerLanguage.Strategy;

namespace IndicatorDrawTests
{
	/// <summary>Exposes _CustomSignal's protected host members (F-T14 / F-T15 / F-T18 parity).</summary>
	sealed class CsProbe : _CustomSignal
	{
		public CsProbe() : base(null) { }
		public static EAssetClass Cls(ESymbolCategory c) { return ClassOf(c); }
		public static bool IsFut(ESymbolCategory c) { return isFuturesCategory(c); }
		public static string ZoneOf(string ex) { return exchangeZoneIdOf(ex); }
		public static TimeZoneInfo Find(string id) { return findTzStrict(id); }
		public static _OrderFlow.VolumeBasis Basis(BuildVolumeOn b) { return volumeBasisOf(b); }
		public string ExTz(string ex) { return exchangeTimeZoneId(ex); }
		public TimeZoneInfo BarTz(IInstrumentSettings i) { return strictBarTimeZone(i); }
		public DateTime Tdk(DateTime t) { return tradingDayKey(t); }
		public bool Rth(DateTime t) { return isRthBar(t); }
		public bool Half(DateTime d) { return todHalfDay(d); }
		public int Min(DateTime t) { return todMinuteOfSession(t); }
		public bool Known() { return rthKnown(); }
	}

	/// <summary>Exposes _VolumeProfileFuturesBase's glue overrides (F-T15).</summary>
	sealed class FbProbe : _VolumeProfileFuturesBase
	{
		public FbProbe() : base(null) { }
		public _CmeSessionClock Clk { get { return SessionClock; } }
		public DateTime Tdk(DateTime t) { return tradingDayKey(t); }
		public bool Rth(DateTime t) { return isRthBar(t); }
		public bool Half(DateTime d) { return todHalfDay(d); }
		public int Min(DateTime t) { return todMinuteOfSession(t); }
		public bool Known() { return rthKnown(); }
	}

	/// <summary>IDrawDataEnviroment over LinCoords-style linear mapping (chart time = bar time).</summary>
	sealed class FakeEnv : IDrawDataEnviroment
	{
		public DateTime T0; public double PTop = 6010, PBottom = 5990; public float Px = 2f, H = 400f;
		public ChartPoint Point2ChartPoint(PointF p) { return new ChartPoint(T0.AddMinutes(p.X / Px), PTop - p.Y / H * (PTop - PBottom)); }
		public PointF ChartPoint2Point(ChartPoint c) { return new PointF((float)((c.Time - T0).TotalMinutes * Px), (float)((PTop - c.Price) / (PTop - PBottom) * H)); }
		public int Price2Y(double price) { return (int)Math.Round((PTop - price) / (PTop - PBottom) * H); }
		public int BarIndex2PointX(uint barIndex) { throw new InvalidOperationException("F-T2: BarIndex2PointX must not be used"); }
		public uint PointX2BarIndex(int x) { throw new InvalidOperationException("F-T2: PointX2BarIndex must not be used"); }
		public bool IsAxisSemilog() { return false; }
		public bool IsAxisInvert() { return false; }
		public int ChartBarCloseDistance { get { return (int)Px; } }
	}

	static partial class Program
	{
		static string Body(string src, string from, string to)
		{
			int a = src.IndexOf(from, StringComparison.Ordinal); if (a < 0) return null;
			int b = src.IndexOf(to, a + from.Length, StringComparison.Ordinal); if (b < 0) return null;
			return src.Substring(a, b - a);
		}

		static readonly string[] NewFiles = { "_CustomDrawHelper.Function.CS", "_IndicatorHostHelper.Function.CS", "_IndicatorEngineHost.Function.CS", "_IND_01_VolumeProfile.Indicator.CS", "_IND_02_DvpBands.Indicator.CS", "_IND_03_FibonacciLattice.Indicator.CS" };

		static void FT11_SourceScan()
		{
			string root = RepoRoot();
			string ind = File.ReadAllText(Path.Combine(root, "_IND_01_VolumeProfile.Indicator.CS"));
			string calc = Body(ind, "protected override void CalcBar()", "protected override void StopCalc()");
			Check(calc != null && !calc.Contains("ReDraw("), "F-T11 no ReDraw() inside CalcBar");
			string proj = File.ReadAllText(Path.Combine(root, "PLStudies.csproj"));
			foreach (string f in NewFiles)
			{
				string s = Regex.Replace(File.ReadAllText(Path.Combine(root, f)), @"//.*", "");   // code only (comments may name what is banned)
				Check(!s.Contains("StreamWriter") && !s.Contains("Enum.Parse") && !s.Contains("Enum.TryParse"), "F-T11 no StreamWriter / Enum.Parse in " + f);
				Check(proj.Contains("<Compile Include=\"" + f + "\" />"), "F-T11 " + f + " in PLStudies.csproj");
				Check(!Regex.IsMatch(s, @"(?<![\w_])VolumeProfile\s*\.|VolumeProfileByDataStream"), "VP-T13 no built-in VolumeProfile collection in " + f);
			}
			string draw = Body(ind, "// <draw-path>", "// </draw-path>");
			Check(draw != null && draw.Contains("IChartCustomDrawer.Draw(") && !draw.Contains("Output.") && !draw.Contains("File.") && !Regex.IsMatch(draw, @"\bLog\("), "F-T13 draw path writes no Output / file");
			Check(draw != null && !draw.Contains("FinalDraw =="), "F-T13 draw gated on phase only (no FinalDraw gate, Step-0 probe)");
			string painter = Body(ind, "internal sealed class Ind01Painter", "static void tri(");
			Check(painter != null && !painter.Contains("Output.") && !painter.Contains("File.") && !painter.Contains("m_log"), "F-T13 painter (reached from Draw) writes no Output / file");
			Check(ind.Contains("[UpdateOnEveryTick(false)]"), "IND-01 UpdateOnEveryTick(false)");
		}

		static void FT12_Lifecycle()
		{
			var h0 = HostFor(h => h.SetupEs(), DateTime.MinValue, false);
			Check(h0.Started && !h0.Ready && !h0.HasRth && h0.Profile.exchangeRth == null, "F-T12 Start: session fields unavailable before FirstBar");
			h0.FirstBar(SessionReader.Read(new Func<IInstrument>(() => { var hh = new Harness(); hh.SetupEs(); return hh.B; })()), new DateTime(2024, 11, 4, 8, 0, 0), "Future", "Exchange", "Volume", s => { }, s => { });
			Check(h0.Ready && h0.HasRth && h0.Profile.exchangeRth != null, "F-T12 FirstBar sets exchangeRth / RTH");
			Check(Throws(() => h0.Clock.ToString()) == false, "F-T12 clock exists");
			var bad = new Harness(); bad.SetupEs(); bad.B.Info.Exchange = "NOWHERE";
			Check(Throws(bad.Start) && bad.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal) && l.Contains("tz")), "F-T12 unresolved bar zone -> tz refusal (Error, then throw)");
			var ok = new Harness(); ok.SetupEs(); ok.Start();
			Check(ok.Out.Lines.Count == 0, "F-T12 StartCalc logs nothing on a clean start (START line waits for FirstBar)");
			ok.Bar(new DateTime(2024, 11, 5, 8, 31, 0), 6000, 6001, 5999, 6000, 100);
			Check(ok.Out.Lines.Count(l => l.Contains("IND-01 START")) == 1, "F-T12 one START line on the first CalcBar");
		}

		static void FT14_HelperParity()
		{
			foreach (ESymbolCategory c in (ESymbolCategory[])Enum.GetValues(typeof(ESymbolCategory)))
			{
				string a, b;
				try { a = _IndicatorHostHelper.ClassOf(c).ToString(); } catch (InvalidOperationException) { a = "throw"; }
				try { b = CsProbe.Cls(c).ToString(); } catch (InvalidOperationException) { b = "throw"; }
				Check(a == b, "F-T14 ClassOf " + c);
				Check(_IndicatorHostHelper.IsFuturesCategory(c) == CsProbe.IsFut(c), "F-T14 IsFuturesCategory " + c);
			}
			var probe = new CsProbe();
			foreach (string ex in new[] { "CME", "CBOT", "NYMEX", "COMEX", "GLOBEX", "ECBOT", "NYSE", "NASDAQ", "ARCA", "BATS", "ICE", "EUREX", "LSE", "NOWHERE", "", null, "cme", "CME GLOBEX" })
			{
				Check(_IndicatorHostHelper.ExchangeZoneIdOf(ex) == CsProbe.ZoneOf(ex), "F-T14 ExchangeZoneIdOf " + ex);
				Check(_IndicatorHostHelper.ExchangeTimeZoneId(ex) == probe.ExTz(ex), "F-T14 ExchangeTimeZoneId " + ex);
			}
			foreach (string id in new[] { "Eastern Standard Time", "Central Standard Time", "UTC", "Not A Zone", "" })
			{
				TimeZoneInfo a = null, b = null; bool ta = false, tb = false;
				try { a = _IndicatorHostHelper.FindTzStrict(id); } catch (Exception) { ta = true; }
				try { b = CsProbe.Find(id); } catch (Exception) { tb = true; }
				Check(ta == tb && (a == null ? b == null : b != null && a.Id == b.Id), "F-T14 FindTzStrict " + id);
			}
			foreach (RequestTimeZone z in new[] { RequestTimeZone.Local, RequestTimeZone.GMT, RequestTimeZone.Exchange })
				foreach (string ex in new[] { "CME", "NASDAQ", "NOWHERE" })
				{
					var info = new InstrumentSettings { TimeZone = z, Exchange = ex };
					TimeZoneInfo a = null, b = null; bool ta = false, tb = false;
					try { a = _IndicatorHostHelper.StrictBarTimeZone(info); } catch (Exception) { ta = true; }
					try { b = probe.BarTz(info); } catch (Exception) { tb = true; }
					Check(ta == tb && (a == null ? b == null : b != null && a.Id == b.Id), "F-T14 StrictBarTimeZone " + z + " " + ex);
				}
		}

		static void FT15_GlueParity()
		{
			var fb = new FbProbe();
			_CmeSessionClock clk = fb.Clk;
			var cs = new CsProbe();
			for (DateTime t = new DateTime(2024, 11, 25, 0, 0, 0); t < new DateTime(2024, 12, 3); t = t.AddMinutes(17))
			{
				Check(_IndicatorHostHelper.TradingDayKey(t, EAssetClass.Future, clk, false, null) == fb.Tdk(t), "F-T15 TradingDayKey fut " + t);
				Check(_IndicatorHostHelper.IsRthBar(t, EAssetClass.Future, clk) == fb.Rth(t), "F-T15 IsRthBar fut " + t);
				Check(_IndicatorHostHelper.TodMinuteOfSession(t, EAssetClass.Future, clk) == fb.Min(t), "F-T15 TodMinute fut " + t);
				Check(_IndicatorHostHelper.TradingDayKey(t, EAssetClass.Stock, clk, false, null) == cs.Tdk(t), "F-T15 TradingDayKey base " + t);
				Check(_IndicatorHostHelper.IsRthBar(t, EAssetClass.Stock, clk) == cs.Rth(t), "F-T15 IsRthBar base " + t);
				Check(_IndicatorHostHelper.TodMinuteOfSession(t, EAssetClass.Stock, clk) == cs.Min(t), "F-T15 TodMinute base " + t);
			}
			for (DateTime d = new DateTime(2024, 1, 1); d < new DateTime(2025, 1, 1); d = d.AddDays(1))
			{
				Check(_IndicatorHostHelper.TodHalfDay(d, EAssetClass.Future, clk) == fb.Half(d), "F-T15 TodHalfDay fut " + d.ToShortDateString());
				Check(_IndicatorHostHelper.TodHalfDay(d, EAssetClass.Stock, clk) == cs.Half(d), "F-T15 TodHalfDay base " + d.ToShortDateString());
			}
			Check(_IndicatorHostHelper.RthKnown(EAssetClass.Future) == fb.Known() && _IndicatorHostHelper.RthKnown(EAssetClass.Stock) == cs.Known(), "F-T15 RthKnown");
		}

		static void FT16_Roll()
		{
			var host = Es();
			host.StartRoll(EIndRollDetection.Auto, 8, s => { });
			Check(host.RollMode == EIndRollDetection.Table && host.Roll.Dates.Count > 0, "F-T16 Auto -> Table on futures with roll dates (" + host.Roll.Dates.Count + ")");
			DateTime rd = host.Roll.Dates.Where(d => d.Year == 2024 && d.Month == 12).DefaultIfEmpty(DateTime.MinValue).Min();
			Check(rd != DateTime.MinValue, "F-T16 a Dec-2024 roll date " + rd.ToShortDateString());
			int events = 0; RingBar evBar = default(RingBar); int bar = 0; double prev = double.NaN;
			for (DateTime t = rd.AddDays(-2).AddHours(17); t <= rd.AddHours(16); t = t.AddMinutes(15))
			{
				if (t.TimeOfDay > new TimeSpan(16, 0, 0) && t.TimeOfDay <= new TimeSpan(17, 0, 0)) continue;
				HostRoll r;
				RingBar rb = host.Step(new HostBar { bar = ++bar, time = t, o = 6000, h = 6001, l = 5999, c = 6000, v = 10, up = 5, down = 5, prevClose = prev }, out r);
				prev = 6000;
				if (r.Event) { events++; evBar = rb; }
				Check(rb.rollBar == r.Reset && rb.rollMixed == (r.Reset && r.Mixed), "F-T16 RingBarOf roll flags = ringBarOf mapping");
			}
			Check(events == 1 && evBar.tradingDay == rd.Date, "F-T16 Table roll fires once on the roll trading day (" + events + ", " + evBar.tradingDay.ToShortDateString() + ")");
			var st = Pltr();
			st.StartRoll(EIndRollDetection.Auto, 8, s => { });
			Check(st.RollMode == EIndRollDetection.Off, "F-T16 Auto -> Off on stocks");
			var hb = new HostBar { bar = 1, time = rd, o = 1, h = 2, l = 0.5, c = 1.5, v = 9, up = 4, down = 5 };
			var x = _IndicatorHostHelper.RingBarOf(hb, rd.Date, true, true, true);
			var y = _IndicatorHostHelper.RingBarOf(hb, rd.Date, true, false, true);
			Check(x.rollBar && x.rollMixed && !y.rollBar && !y.rollMixed && x.v == 9 && x.up == 4, "F-T16 RingBarOf: rollMixed only with rollReset");
		}

		static void FT17_Dvp()
		{
			var a = new PriceActionConfig(); _IndicatorHostHelper.PresetExtraPriceAction(a, EAssetClass.Future);
			var b = new PriceActionConfig().ApplyPresetDefaults(EPriceActionPreset.Futures);
			Check(a.Canon() == b.Canon(), "F-T17 futures pivot config includes ApplyPresetDefaults(Futures)");
			var c = new PriceActionConfig(); _IndicatorHostHelper.PresetExtraPriceAction(c, EAssetClass.Stock);
			Check(c.Canon() == new PriceActionConfig().Canon(), "F-T17 non-futures unchanged");
			foreach (bool closed in new[] { true, false })
				for (int n = 0; n < 4; n++)
					Check(_IndicatorHostHelper.DvpEndAgo(closed, n, 10, 12) == DvpHtf.EndAgo(closed, n, 10, 12), "F-T17 endAgo from DvpHtf.EndAgo");
			// StepDvp order / lattice fill arrive with the DVP host adapter in IND-02 (PR #2).
		}

		static void FT18_VolumeBasis()
		{
			foreach (BuildVolumeOn v in new[] { BuildVolumeOn.Volume, BuildVolumeOn.TickCount, (BuildVolumeOn)0 })
				Check(_IndicatorHostHelper.VolumeBasisOf(v) == CsProbe.Basis(v), "F-T18 VolumeBasisOf " + (int)v);
			var a = new Harness(); a.SetupEs(); a.ProfileSource = _IND_01_VolumeProfile.EVpSource.TickLadder; a.Start();
			Check(a.Out.Lines.Count(l => l.StartsWith("Warning", StringComparison.Ordinal) && l.Contains(_IND_01_VolumeProfile.TickLadderWarning)) == 1 && !a.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)), "VP-T12 v1 TickLadder: one Warning, BarUniform fallback");
			a.Bar(new DateTime(2024, 11, 5, 8, 31, 0), 6000, 6001, 5999, 6000, 100);
			Check(a.Out.Lines.Any(l => l.Contains("IND-01 START") && l.Contains("TickLadder→BarUniform")), "VP-T12 START line names the fallback");
			var b = new Harness(); b.SetupEs(BuildVolumeOn.TickCount); b.ProfileSource = _IND_01_VolumeProfile.EVpSource.TickLadder;
			Check(Throws(b.Start) && b.Out.Lines.Count(l => l.StartsWith("Error", StringComparison.Ordinal)) == 1, "F-T18 futures Tick Count + TickLadder -> Error and throw");
			var c = new Harness(); c.SetupStock(BuildVolumeOn.TickCount); c.ProfileSource = _IND_01_VolumeProfile.EVpSource.TickLadder; c.Start();
			Check(!c.Out.Lines.Any(l => l.StartsWith("Error", StringComparison.Ordinal)), "VP-T12 non-futures Tick Count -> no error");
			// Accumulator skip of l <= 0 bars is counted
			var d = new Harness(); d.SetupEs(); d.Start();
			d.Bar(new DateTime(2024, 11, 5, 8, 31, 0), 6000, 6001, 5999, 6000, 100);
			d.Bar(new DateTime(2024, 11, 5, 8, 32, 0), 0, 0, 0, 0, 100);
			d.Last();
			d.Bar(new DateTime(2024, 11, 5, 8, 33, 0), 6000, 6001, 5999, 6000, 100);
			Check(d.Out.Lines.Any(l => l.Contains("1 bars skipped")), "VP-T12 skipped l <= 0 bar counted");
		}

		static void DrawPath()
		{
			var h = new Harness(); h.SetupEs(); h.Start();
			for (DateTime t = new DateTime(2024, 11, 5, 8, 30, 0).AddMinutes(1); t <= new DateTime(2024, 11, 6, 9, 0, 0); t = t.AddMinutes(1))
			{
				if (t.TimeOfDay > new TimeSpan(16, 0, 0) && t.TimeOfDay <= new TimeSpan(17, 0, 0)) continue;
				if (t == new DateTime(2024, 11, 6, 9, 0, 0)) h.Last();
				double p = 6000 + (t.Minute % 9) * 0.25;
				h.Bar(t, p, p + 0.5, p - 0.5, p, 100 + t.Minute);
			}
			Check(h.Reg.Registers == 1 && h.Reg.Current == h, "Draw registered once");
			var env = new FakeEnv { T0 = new DateTime(2024, 11, 5, 8, 0, 0) };
			Func<EDrawPhases, Graphics> paint = ph =>
			{
				var g = new Graphics();
				((IChartCustomDrawer)h).Draw(new DrawContext { graphics = g, DrawRect = new RectangleF(0, 0, 3200, 400), FullRect = new RectangleF(0, 0, 3200, 400), Environment = env, FinalDraw = false }, ph);
				return g;
			};
			var g0 = paint(EDrawPhases.AfterBGFill);
			Check(g0.Calls.Count == 0 && g0.Saves == 0, "Draw: other phases do nothing");
			var g1 = paint(EDrawPhases.BeforeSeries);
			Check(g1.Calls.Count(c => c == "FillRectangle") > 0 && g1.Saves == 1 && g1.Restores == 1 && g1.Clips == 1, "Draw: BeforeSeries draws shapes with FinalDraw false (Save / SetClip / Restore)");
			var g2 = paint(EDrawPhases.BeforeFGShapes);
			Check(g2.Calls.Any(c => c.StartsWith("DrawString:RTH RAW", StringComparison.Ordinal)), "Draw: BeforeFGShapes draws the badge " + string.Join("|", g2.Calls.Where(c => c.StartsWith("DrawString")).Take(2)));
			int before = h.Out.Lines.Count;
			var g3 = new Graphics { ThrowOn = name => name == "FillRectangle" ? new InvalidOperationException("boom") : null };
			((IChartCustomDrawer)h).Draw(new DrawContext { graphics = g3, DrawRect = new RectangleF(0, 0, 3200, 400), Environment = env }, EDrawPhases.BeforeSeries);
			((IChartCustomDrawer)h).Draw(new DrawContext { graphics = g3, DrawRect = new RectangleF(0, 0, 3200, 400), Environment = env }, EDrawPhases.BeforeSeries);
			Check(h.Out.Lines.Count == before && g3.Restores == 2, "F-T13 Draw fault only enqueued (no log from the paint thread), state restored");
			h.Bar(new DateTime(2024, 11, 6, 9, 1, 0), 6000, 6001, 5999, 6000, 100);
			Check(h.Out.Lines.Count(l => l.Contains("draw fault") && l.Contains("boom")) == 1, "F-T13 queue drained in CalcBar, once");
			h.Stop();
			Check(h.Reg.Unregisters == 1 && paint(EDrawPhases.BeforeSeries).Calls.Count == 0, "Draw: StopCalc unregisters and clears the snapshot");
		}
	}
}
