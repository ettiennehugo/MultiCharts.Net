// Off-MultiCharts tests for the custom-draw indicator suite: IND-00 F-T1..F-T18 and IND-01 VP-T1..VP-T14
// (specs/indicators/00-custom-draw-foundation.md §10.1, 01-volume-profile-indicator.md §9.1). Split by area:
// TestsDraw.cs (helper layer), TestsModel.cs (IND-01 model), TestsHost.cs (host / parity / indicator harness / source scans),
// TestsParity.cs (F-T16 / F-T17 bar-by-bar parity with the _CustomSignal futures host), TestsDvp.cs (IND-02 DVP-T1..T11),
// TestsFib.cs (IND-03 FIB-T1..T12), TestsFollowUp.cs (PR #247 follow-up regressions).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Indicator;

namespace IndicatorDrawTests
{
	static partial class Program
	{
		static int s_pass, s_fail;
		static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

		static void Check(bool ok, string what)
		{
			if (ok) s_pass++;
			else { s_fail++; Console.WriteLine("FAIL " + what); }
		}

		static bool Near(double a, double b, double eps = 1e-9) { return Math.Abs(a - b) <= eps * Math.Max(1.0, Math.Abs(b)); }

		static bool Throws(Action a) { try { a(); return false; } catch (Exception) { return true; } }

		static void Run(string name, Action t)
		{
			try { t(); }
			catch (Exception ex) { s_fail++; Console.WriteLine("FAIL " + name + " threw " + ex.GetType().Name + ": " + ex.Message + System.Environment.NewLine + ex.StackTrace); }
		}

		static string RepoRoot()
		{
			string d = AppContext.BaseDirectory;
			for (int i = 0; i < 10 && d != null; i++, d = Path.GetDirectoryName(d))
				if (File.Exists(Path.Combine(d, "PLStudies.csproj"))) return d;
			throw new InvalidOperationException("repo root not found");
		}

		static int Main()
		{
			Run("F-T1", FT1_Opacity);
			Run("F-T2", FT2_Viewport);
			Run("F-T3", FT3_Culling);
			Run("F-T4", FT4_MergeRows);
			Run("F-T5", FT5_BandY);
			Run("F-T6", FT6_ChunkStore);
			Run("F-T7", FT7_Labels);
			Run("F-T8/VP-T7", FT8_Parser);
			Run("F-T9/VP-T3", FT9_Sessions);
			Run("VP-T4", VPT4_Globex);
			Run("F-T10/VP-T10", FT10_FTod);
			Run("F-T11/F-T13/VP-T13", FT11_SourceScan);
			Run("F-T12", FT12_Lifecycle);
			Run("F-T14", FT14_HelperParity);
			Run("F-T15", FT15_GlueParity);
			Run("F-T16", FT16_Roll);
			Run("F-T17", FT17_Dvp);
			Run("F-T18/VP-T12", FT18_VolumeBasis);
			Run("VP-T1", VPT1_Accumulator);
			Run("VP-T2", VPT2_ValueArea);
			Run("VP-T5", VPT5_WeeklyRoll);
			Run("VP-T6", VPT6_Composite);
			Run("VP-T7b/c", VPT7b_Presets);
			Run("VP-T8", VPT8_SliceMembership);
			Run("VP-T9", VPT9_SliceWidth);
			Run("VP-T11", VPT11_NakedPoc);
			Run("VP-T14", VPT14_Visible);
			Run("Draw", DrawPath);
			Run("F-T16 roll parity", FT16_RollParity);
			Run("F-T17 DVP parity", FT17_DvpParity);
			Run("DVP-T1/T2", DVPT1_RecordCopy);
			Run("DVP-T3", DVPT3_Gaps);
			Run("DVP-T4", DVPT4_NodeJoin);
			Run("DVP-T5", DVPT5_ShadeModes);
			Run("DVP-T6", DVPT6_Ribbons);
			Run("DVP-T7", DVPT7_Styling);
			Run("DVP-T8", DVPT8_Manifold);
			Run("DVP-T9", DVPT9_Validate);
			Run("DVP-T10", DVPT10_HostParity);
			Run("DVP-T11", DVPT11_Overrides);
			Run("IND-02 lifecycle", Ind02_Lifecycle);
			Run("IND-02 HTF", Ind02_Htf);
			Run("FIB-T1", FIBT1_Ratios);
			Run("FIB-T2", FIBT2_Strengths);
			Run("FIB-T3", FIBT3_Lifetime);
			Run("FIB-T4", FIBT4_G0Levels);
			Run("FIB-T5", FIBT5_Closed);
			Run("FIB-T6", FIBT6_Clusters);
			Run("FIB-T7", FIBT7_Combined);
			Run("FIB-T8", FIBT8_Labels);
			Run("FIB-T9", FIBT9_Kd09);
			Run("FIB-T10", FIBT10_Refusals);
			Run("FIB-T11", FIBT11_Facts);
			Run("FIB-T12", FIBT12_HostParity);
			Run("IND-03 lifecycle", Ind03_Lifecycle);
			Run("IND-03 G0/Both", Ind03_G0AndBoth);
			Run("FU-1 F-TOD* badge", FU1_FTodStarBadge);
			Run("FU-2 comparison", FU2_Comparison);
			Run("FU-3 cache key", FU3_CacheKey);
			Run("FU-4 Destroy drains", FU4_DestroyDrains);
			Console.WriteLine("IndicatorDrawTests: " + s_pass + " passed, " + s_fail + " failed");
			return s_fail == 0 ? 0 : 1;
		}
	}

	/// <summary>Linear test coordinates: x = (time - T0) minutes × Px, y from PTop (y = Top) to PBottom (y = Bottom); Inv flips the axis.</summary>
	sealed class LinCoords : IChartCoords
	{
		public DateTime T0 = new DateTime(2024, 11, 4, 0, 0, 0);
		public float Px = 2f, Top = 0f, Bottom = 400f;
		public double PTop = 6010, PBottom = 5990;
		public bool Inv;
		public bool Semilog { get { return false; } }
		public bool Inverted { get { return Inv; } }
		public float BarPitchPx { get { return Px; } }
		public float PriceToY(double price)
		{
			double f = (PTop - price) / (PTop - PBottom);
			if (Inv) f = 1 - f;
			return (float)(Top + f * (Bottom - Top));
		}
		public bool TryChartPoint(PointF p, out DateTime time, out double price)
		{
			time = T0.AddMinutes(p.X / Px);
			double f = (p.Y - Top) / (Bottom - Top);
			if (Inv) f = 1 - f;
			price = PTop - f * (PTop - PBottom);
			return true;
		}
		public bool TryPoint(DateTime time, double price, out PointF point)
		{
			point = new PointF((float)((time - T0).TotalMinutes * Px), PriceToY(price));
			return true;
		}
	}

	/// <summary>Drives _IND_01_VolumeProfile off MultiCharts through the McStubs harness.</summary>
	sealed class Harness : _IND_01_VolumeProfile
	{
		public Harness() : base(null) { Create(); }
		public BarsStub B { get { return Bars; } }
		public OutputStub Out { get { return (OutputStub)Output; } }
		public ChartCustomDrawStub Reg { get { return (ChartCustomDrawStub)ChartCustomDraw; } }
		public void Start() { StartCalc(); }
		public void Stop() { StopCalc(); }
		public void Bar(DateTime t, double o, double h, double l, double c, double v)
		{
			Bars.Time.Data.Add(t); Bars.Open.Data.Add(o); Bars.High.Data.Add(h); Bars.Low.Data.Add(l); Bars.Close.Data.Add(c); Bars.Volume.Data.Add(v);
			Bars.UpTicks.Data.Add(v / 2); Bars.DownTicks.Data.Add(v / 2);
			Bars.FullSymbolData.Current = Bars.Time.Data.Count;
			Bars.Status = EBarState.Close;
			CalcBar();
		}
		public void Last() { Bars.LastBarOnChart = true; }
		public void Kill() { Destroy(); }

		/// <summary>@ES on CME, Exchange time zone (Central), Globex sessions Sun-Thu 17:00 → next day 16:00 CT.</summary>
		public void SetupEs(BuildVolumeOn bvo = BuildVolumeOn.Volume)
		{
			var i = Bars.Info;
			i.Name = "@ES"; i.Exchange = "CME"; i.SessionName = "CME"; i.Category = ESymbolCategory.Future; i.TimeZone = RequestTimeZone.Exchange; i.BVO = bvo;
			i.MinMove = 25; i.PriceScale = 100; i.BigPointValue = 50;
			i.ASymbolInfo2.SymbolRoot = "ES"; i.ASymbolInfo2.PriceScale = 0.01; i.ASymbolInfo2.BigPointValue = 50;
			i.ASymbolInfo2.SymbolCurrency = ATCenterProxy.interop.MTPA_MCSymbolCurrency.eMTPA_MCSC_USD; i.ASymbolInfo2.SymbolExpiry = new DateTime(2038, 1, 1);
			i.Resolution = new Resolution(EResolution.Minute, 1);
			Bars.Sessions.Clear();
			for (var d = DayOfWeek.Monday; d <= DayOfWeek.Friday; d++)
				Bars.Sessions.Add(new SessionObject { StartDay = d - 1, StartTime = new TimeSpan(17, 0, 0), EndDay = d, EndTime = new TimeSpan(16, 0, 0) });
		}

		/// <summary>PLTR stock, Local time zone (the box is America/New_York), RTH sessions Mon-Fri 09:30-16:00.</summary>
		public void SetupStock(BuildVolumeOn bvo = BuildVolumeOn.Volume)
		{
			var i = Bars.Info;
			i.Name = "PLTR"; i.Exchange = "NASDAQ"; i.SessionName = "RTH"; i.Category = ESymbolCategory.Stock; i.TimeZone = RequestTimeZone.Exchange;   // NASDAQ bars are Eastern, so the fixture does not depend on the machine local zone i.BVO = bvo;
			i.MinMove = 1; i.PriceScale = 100; i.BigPointValue = 1;
			i.ASymbolInfo2.SymbolRoot = "PLTR"; i.ASymbolInfo2.PriceScale = 0.01; i.ASymbolInfo2.BigPointValue = 1;
			i.ASymbolInfo2.SymbolCurrency = ATCenterProxy.interop.MTPA_MCSymbolCurrency.eMTPA_MCSC_USD; i.ASymbolInfo2.SymbolExpiry = new DateTime(2038, 1, 1);
			i.Resolution = new Resolution(EResolution.Minute, 1);
			Bars.Sessions.Clear();
			for (var d = DayOfWeek.Monday; d <= DayOfWeek.Friday; d++)
				Bars.Sessions.Add(new SessionObject { StartDay = d, StartTime = new TimeSpan(9, 30, 0), EndDay = d, EndTime = new TimeSpan(16, 0, 0) });
		}
	}
}
