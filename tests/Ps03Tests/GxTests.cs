using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-03's configureGx does (spec 29 section 5): PocThenEdge = ScaleOutThenRunner with T1Mode Trigger,
// T1Unit / FinalTargetUnit Points, T1ScalePct 0.5; Poc / OppositeEdge = SingleTarget in Points; BreakEven Off, no trail, flat by 15:55 ET, time stops 0, ExitAtT1.
static partial class Program
{
	static ExitSession Gx03(EPs03Target mode, double t1Points, double finalPoints, double scale = 0.5)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off;
		c.TrailMode = ETrailMode.None;
		c.T1Mode = ET1Mode.Trigger;
		c.T1Unit = ETriggerUnit.Points;
		c.FinalTargetUnit = ETriggerUnit.Points;
		if (mode == EPs03Target.PocThenEdge) { c.TargetMode = ETargetMode.ScaleOutThenRunner; c.T1Value = t1Points; c.T1ScalePct = scale; c.FinalTargetValue = finalPoints; }
		else { c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0; c.FinalTargetValue = finalPoints; }
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0; c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar03(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity, Invalidate = false };
	}

	static ExitPosition Open03(ExitSession e, int side, int q, double entry, double stop, double fill = double.NaN)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, double.IsNaN(fill) ? entry : fill, stop, q, Tick, Bpv, 100000, side > 0 ? "PS03LE" : "PS03SE", new DateTime(2024, 6, 4, 10, 21, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { -1, +1 })
		{
			string s = S(side) + " ";
			// Short: confirming bar 5005-5009 -> entry 5004.75; poke high 5012 -> stop 5012.25 (wider than the 14-tick floor); T1 POC 5000; runner VAL + 1 tick 4990.25.
			// Long mirror: confirming bar 4991-4995 -> entry 4995.25; poke low 4988 -> stop 4987.75; T1 5000; runner VAH - 1 tick 5009.75.
			double entry = _Ps03Rules.Trigger(side, 4995, 5005, Tick);
			double structural = _Ps03Rules.StructuralStop(side, side < 0 ? 5012 : 4988, 1, Tick);
			double stop = _Ps03Rules.Widen(side, entry, structural, 14 * Tick);
			double t1, fin;
			_Ps03Rules.Targets(EPs03Target.PocThenEdge, side, Poc, Vah, Val, 1, Tick, out t1, out fin);
			double t1Pts = Math.Abs(t1 - entry), finPts = Math.Abs(fin - entry);
			Check(Near(entry, side < 0 ? 5004.75 : 4995.25) && Near(stop, side < 0 ? 5012.25 : 4987.75) && Near(t1Pts, 4.75) && Near(finPts, 14.5), s + "plan: entry " + entry + ", stop " + stop + ", T1 points " + t1Pts + ", final points " + finPts);
			Check(_Ps03Rules.TargetsOk(EPs03Target.PocThenEdge, side, t1, fin, entry, Tick) && _Ps03Rules.StopOk(side, entry, stop, Tick), s + "plan passes no-target and stop-beyond-entry");

			// PocThenEdge: T1 at the POC for half the position, the runner at the opposite edge.
			var e = Gx03(EPs03Target.PocThenEdge, t1Pts, finPts);
			var p = Open03(e, side, 2, entry, stop);
			Check(Near(p.T1Level, 5000) && Near(p.FinalLevel, fin) && p.T1Qty == 1, s + "GX PocThenEdge: T1 " + p.T1Level + " (qty " + p.T1Qty + "), runner " + p.FinalLevel);
			Check(Near(p.Stop, stop), s + "GX stop: EntryProvided poke stop (" + p.Stop + ")");
			string w1 = e.Manage(p, Bar03(side < 0 ? entry + 0.5 : 5000.5, side < 0 ? 4999.5 : entry - 0.5, 5000)).Reason;
			Check(p.Open && p.OpenQty == 1 && p.T1Filled && Near(p.Stop, stop), s + "GX: T1 at the POC closes half; the runner keeps the initial stop (BreakEven Off, no trail) (" + w1 + ", stop " + p.Stop + ")");
			string w2 = e.Manage(p, Bar03(side < 0 ? 5000 : fin + 0.5, side < 0 ? fin - 0.5 : 5000, fin, 10, 45)).Reason;
			Check(!p.Open && w2 == "TARGET", s + "GX: the runner exits at the opposite edge (" + w2 + ")");

			// The 1-contract case: ExitAtT1 exits everything at T1.
			var one = Gx03(EPs03Target.PocThenEdge, t1Pts, finPts);
			var p1 = Open03(one, side, 1, entry, stop);
			string w3 = one.Manage(p1, Bar03(side < 0 ? entry + 0.5 : 5000.5, side < 0 ? 4999.5 : entry - 0.5, 5000)).Reason;
			Check(!p1.Open, s + "GX ExitAtT1: a 1-lot exits everything at T1 (" + w3 + ")");

			// A fill at or beyond T1 (programme overview 7.2a): T1-SKIPPED, the whole position runs to the final target.
			var sk = Gx03(EPs03Target.PocThenEdge, t1Pts, finPts);
			var ps = Open03(sk, side, 2, entry, stop, side < 0 ? 4999.75 : 5000.25);
			Check(ps.T1Skipped, s + "GX: a fill beyond the planned T1 is T1-SKIPPED");

			// Poc and OppositeEdge cells: single targets.
			double tp, fp;
			_Ps03Rules.Targets(EPs03Target.Poc, side, Poc, Vah, Val, 1, Tick, out tp, out fp);
			var ec = Gx03(EPs03Target.Poc, 0, Math.Abs(fp - entry));
			var pc = Open03(ec, side, 2, entry, stop);
			Check(Near(pc.FinalLevel, 5000) && pc.T1Qty == 0, s + "GX Poc: SingleTarget at the prior POC (" + pc.FinalLevel + "), no T1");
			_Ps03Rules.Targets(EPs03Target.OppositeEdge, side, Poc, Vah, Val, 1, Tick, out tp, out fp);
			var eo = Gx03(EPs03Target.OppositeEdge, 0, Math.Abs(fp - entry));
			var po = Open03(eo, side, 2, entry, stop);
			Check(Near(po.FinalLevel, fin) && po.T1Qty == 0, s + "GX OppositeEdge: SingleTarget at the opposite edge (" + po.FinalLevel + ")");
			string wt = eo.Manage(po, Bar03(side < 0 ? entry + 0.5 : fin + 0.5, side < 0 ? fin - 0.5 : entry - 0.5, fin)).Reason;
			Check(wt == "TARGET" && !po.Open, s + "GX OppositeEdge: the target closes the whole position (" + wt + ")");

			// The stop.
			var st = Gx03(EPs03Target.PocThenEdge, t1Pts, finPts);
			var pst = Open03(st, side, 2, entry, stop);
			string sw = st.Manage(pst, Bar03(side < 0 ? stop + 0.5 : entry + 0.5, side < 0 ? entry - 0.5 : stop - 0.5, side < 0 ? stop + 0.25 : stop - 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !pst.Open, s + "GX: a run through the poke stop closes the position (" + sw + ")");
			// Fill-and-stop on the fill bar (the host then sees armed && !GxArmed while flat).
			var fs = Gx03(EPs03Target.PocThenEdge, t1Pts, finPts);
			var pfs = Open03(fs, side, 1, entry, stop);
			string fsr = fs.Manage(pfs, Bar03(side < 0 ? stop + 1 : entry + 0.25, side < 0 ? entry - 0.25 : stop - 1, side < 0 ? stop + 0.5 : stop - 0.5, 10, 21)).Reason;
			Check(fsr != null && fsr.Contains("STOP") && !pfs.Open, s + "GX: a fill bar that runs through the stop exits on that bar (" + fsr + ")");

			// Flat by 15:55 ET; no time stop before it.
			var fb = Gx03(EPs03Target.PocThenEdge, t1Pts, finPts);
			var pf = Open03(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar03(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, s + "GX: still open at 15:30 ET (TimeStopBars / TimeStopMinutes 0)");
			string why = fb.Manage(pf, Bar03(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", s + "GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
