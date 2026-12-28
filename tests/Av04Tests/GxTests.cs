using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way AV-04's configureGx does: EntryProvided at the widened stop, ScaleOutThenRunner with T1 at +1 R
// (Points) for T1ScalePct 0.5, no final target, SingleLotMode ExitAtT1, no break-even, no trail, HoldOvernight with MaxHoldDays = MaxHoldSessions (4),
// the runner exit and the roll flatten through Invalidate (INVALIDATE). FlatByHHMM is the resolved 15:55 ET (the host passes -1).
static partial class Program
{
	const double GxTick = 0.25, GxBpv = 50;

	static ExitSession Gx04(double t1Points)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.ScaleOutThenRunner;
		c.T1Mode = ET1Mode.Trigger; c.T1Unit = ETriggerUnit.Points; c.T1Value = t1Points; c.T1ScalePct = 0.5;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.HoldOvernight; c.FlatByHHMM = 1555; c.MaxHoldDays = 4;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = GxTick, Bpv = GxBpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar04(double high, double low, double close, DateTime t, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = GxTick, Bpv = GxBpv, BarMinutes = 1, TimeEt = t, MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static void Gx()
	{
		DateTime fill = new DateTime(2024, 6, 3, 10, 31, 0);   // Monday
		foreach (int side in new[] { 1, -1 })
		{
			string s = S(side) + " ";
			bool lng = side > 0;
			double entry = 5000;
			double structural = _Av04Rules.StructuralStop(side, lng ? 4996 : 5004, lng ? 4998 : 5002, 8, 0.25, GxTick);   // L: min(4996, 4996) - 1 tick = 4995.75
			double widened = _Av04Rules.Widen(side, entry, structural, 14 * GxTick);
			double t1 = _Av04Rules.T1Points(entry, widened, 1.0);
			Check(Near(widened, lng ? 4995.75 : 5004.25) && Near(t1, 4.25), s + "plan: stop 1 tick beyond min(pullback low, AV2 - 0.25 x ATR60), R 4.25, T1 +1 R");

			var e = Gx04(t1);
			var p = new ExitPosition();
			e.Open(p, lng, entry, widened, entry, structural, 2, GxTick, GxBpv, 100000, lng ? "AV04LE" : "AV04SE", fill, 0);
			Check(Near(p.Stop, widened) && Near(p.T1Level, lng ? 5004.25 : 4995.75) && p.T1Qty == 1, s + "GX: EntryProvided stop, T1 at +1 R closing 1 of 2 (T1ScalePct 0.5) (" + p.T1Level + ", " + p.T1Qty + ")");
			Check(double.IsNaN(p.FinalLevel) || p.FinalLevel == 0, s + "GX: no final target (" + p.FinalLevel + ")");
			ExitDecision t1d = e.Manage(p, Bar04(lng ? 5004.5 : 5000.5, lng ? 4999.5 : 4995.5, lng ? 5004 : 4996, fill.AddMinutes(30)));
			Check(p.Open && p.T1Filled && p.OpenQty == 1, s + "GX: T1 fills half; the runner stays (" + t1d.Reason + ", open " + p.OpenQty + ")");
			Check(e.Manage(p, Bar04(entry + 1, entry - 1, entry, fill.AddHours(6))).Reason == null && p.Open, s + "GX: no break-even after T1, overnight hold");
			string inv = e.Manage(p, Bar04(entry + 1, entry - 1, entry, fill.AddDays(1), true)).Reason;
			Check(inv == "INVALIDATE" && !p.Open, s + "GX: the runner exits on Invalidate (60-minute close beyond the trade's AV2) (" + inv + ")");

			// 1 lot exits whole at T1.
			var e1 = Gx04(t1);
			var p1 = new ExitPosition();
			e1.Open(p1, lng, entry, widened, entry, structural, 1, GxTick, GxBpv, 100000, lng ? "AV04LE" : "AV04SE", fill, 0);
			Check(p1.T1Qty == 1, s + "GX 1 lot: ExitAtT1 sizes T1 to the whole lot");
			e1.Manage(p1, Bar04(lng ? 5004.5 : 5000.5, lng ? 4999.5 : 4995.5, lng ? 5004 : 4996, fill.AddMinutes(30)));
			Check(!p1.Open, s + "GX 1 lot: the whole trade exits at T1");

			// Before T1 the whole position exits on Invalidate.
			var e2 = Gx04(t1);
			var p2 = new ExitPosition();
			e2.Open(p2, lng, entry, widened, entry, structural, 3, GxTick, GxBpv, 100000, lng ? "AV04LE" : "AV04SE", fill, 0);
			string r2 = e2.Manage(p2, Bar04(entry + 1, entry - 1, entry, fill.AddHours(2), true)).Reason;
			Check(r2 == "INVALIDATE" && !p2.Open, s + "GX: before T1 the whole position exits on Invalidate (" + r2 + ")");

			// Stop before INVALIDATE on the same bar.
			var e3 = Gx04(t1);
			var p3 = new ExitPosition();
			e3.Open(p3, lng, entry, widened, entry, structural, 2, GxTick, GxBpv, 100000, lng ? "AV04LE" : "AV04SE", fill, 0);
			string r3 = e3.Manage(p3, Bar04(lng ? entry : 5005, lng ? 4995 : entry, lng ? 4995.5 : 5004.5, fill.AddHours(1), true)).Reason;
			Check(r3 != null && r3.Contains("STOP"), s + "GX precedence: the stop before INVALIDATE on the same bar (" + r3 + ")");

			// Time stop: 5 sessions counting the entry session (MaxHoldDays 4): Monday entry exits Friday 15:55 ET.
			var e4 = Gx04(t1);
			var p4 = new ExitPosition();
			e4.Open(p4, lng, entry, widened, entry, structural, 2, GxTick, GxBpv, 100000, lng ? "AV04LE" : "AV04SE", fill, 0);
			foreach (int dd in new[] { 3, 4, 5, 6 })
				Check(e4.Manage(p4, Bar04(entry + 1, entry - 1, entry, new DateTime(2024, 6, dd, 15, 55, 0))).Reason == null && p4.Open, s + "GX hold: 2024-06-0" + dd + " 15:55 holds");
			Check(e4.Manage(p4, Bar04(entry + 1, entry - 1, entry, new DateTime(2024, 6, 7, 15, 54, 0))).Reason == null, s + "GX hold: Friday 15:54 holds");
			string t4 = e4.Manage(p4, Bar04(entry + 1, entry - 1, entry, new DateTime(2024, 6, 7, 15, 55, 0))).Reason;
			Check(t4 == "TIME" && !p4.Open, s + "GX MaxHoldDays 4: exits at the flat-by of the 5th session counting the entry session (Friday 15:55 ET, " + t4 + ")");
		}
		var h4 = ExitSession.HoldDeadline(fill, 4, 1555, null, null);
		Check(h4.At == new DateTime(2024, 6, 7, 15, 55, 0), "GX HoldDeadline: Monday entry, MaxHoldDays 4 -> Friday 2024-06-07 15:55 ET (" + h4.At + ")");
		var fri = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 10, 31, 0), 4, 1555, null, null);
		Check(fri.At == new DateTime(2024, 6, 13, 15, 55, 0), "GX HoldDeadline: Friday entry, MaxHoldDays 4 -> Thursday 2024-06-13, weekends skipped (" + fri.At + ")");
	}
}
