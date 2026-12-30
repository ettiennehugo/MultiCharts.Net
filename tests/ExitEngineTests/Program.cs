using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PowerLanguage.Function;

// Off-MC tests for the GX engine in _GenericExit.Strategy.CS (specs/generic-exit-manager-spec.md rev 1.1 §8.3).
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static bool Has(System.Collections.Generic.List<string> log, string part) { return log.Any(s => s.Contains(part)); }

	static ExitMarket Mkt(double tick = 0.25, double bpv = 50, int floor = 14, double atr = 2)
	{
		return new ExitMarket { Tick = tick, Bpv = bpv, FloorTicks = floor, AtrStop = atr, AtrTrail = atr, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" };
	}

	static ExitSession Eng(Action<ExitConfig> set = null, ExitMarket? mkt = null)
	{
		var e = new ExitSession();
		e.Config.FlatByHHMM = 1555;
		if (set != null) set(e.Config);
		e.Start(mkt ?? Mkt());
		return e;
	}

	static void Main()
	{
		Defaults();
		TickGridMatrix();
		InitialStops();
		Disaster();
		Triggers();
		Rev06();
		T1QtyAndSkip();
		BreakEvenAndTrail();
		Precedence();
		Clock();
		FlatByAfterEntry();
		FlatByExchangeClock();
		FlatByFromRegularSession();
		FlatByResolvedLogRateLimit();
		FlatByEarlyClose(); EntryCutoffNextBar();
		FlatByLastBarBeforeCutoff(); ReconcileCloseReason();
		MaxHoldSessions();
		EmbeddedFillAnchorsStop();
		Control();
		Idx();
		RAccount();
		RiskFields();
		OverBudget();
		LogOnce();
		ExitReasonMap();
		ConsecutivePositions();
		FillBarT1Resumes();
		WrapperProtectedT1();
		RecalcClearsGx();
		PtFillScalesT1();
		RunnerStopAfterPartial();
		EmbeddedFillDefersT1();
		FillBarPartialStopKeepsRemainder();
		Gx2Source();
		Gx3Source();
		GxFillBarUnarmed();
		ReconfigurePerTrade();
		T1MidToTarget();
		FlatByDueReasonText();
		Console.WriteLine("ExitEngineTests: " + s_pass.ToString(CultureInfo.InvariantCulture) + " passed, " + s_fail.ToString(CultureInfo.InvariantCulture) + " failed");
		Environment.Exit(s_fail == 0 ? 0 : 1);
	}

	static void Defaults()
	{
		var c = new ExitConfig();
		Check(c.InitialStop == EInitialStop.AtrMultiple && c.StopAtrMult == 1.5 && c.StopAtrLength == 14, "default AtrMultiple 1.5 x 14");
		Check(c.StopTicks == 0 && c.StopSwingBars == 5 && c.StopPct == 0 && c.FillBarDisasterStop, "default stop extras");
		Check(c.TargetMode == ETargetMode.ScaleOutThenRunner && c.T1Unit == ETriggerUnit.RMultiple && c.T1Value == 1 && c.T1ScalePct == 0.5, "default T1");
		Check(c.FinalTargetUnit == ETriggerUnit.RMultiple && c.FinalTargetValue == 0 && c.SingleLotMode == ESingleLotMode.ExitAtT1, "default final off, ExitAtT1");
		Check(c.BreakEven == EBreakEven.AfterT1 && c.BreakEvenUnit == ETriggerUnit.RMultiple && c.BreakEvenValue == 1 && c.BreakEvenOffsetTicks == 1, "default BE");
		Check(c.TrailMode == ETrailMode.Chandelier && c.TrailStart == ETrailStart.AfterT1 && c.TrailAtrMult == 3 && c.TrailAtrLength == 22, "default trail");
		Check(c.TrailStartUnit == ETriggerUnit.RMultiple && c.TrailStartValue == 1 && c.TrailBars == 2 && c.TrailEmaLength == 20, "default trail unit");
		Check(c.TimeStopBars == 0 && c.TimeStopMinutes == 0 && c.SessionExit == ESessionExit.FlatBy && c.FlatByHHMM == -1 && c.MaxHoldDays == 0, "default clock derives from the session");
		Check(c.NewsExitMinutes == 0 && c.RollExit == ERollExit.FlattenBeforeSplice && c.AddStopMode == EAddStopMode.RaiseToAddLow && c.ExitControl == EExitControl.None, "default news roll add control");
		Check(c.ControlExitBarsM1 == 30 && c.ControlExitBarsM5 == 12 && c.ControlExitBarsM15 == 8 && c.ControlExitBarsH1 == 6 && c.ControlExitBarsD1 == 5, "default control N");
		Check(c.InitialStopIdx == -1 && c.T1UnitIdx == -1 && c.FinalTargetUnitIdx == -1 && c.BreakEvenIdx == -1 && c.BreakEvenUnitIdx == -1 && c.TrailModeIdx == -1 && c.TrailStartIdx == -1 && c.TrailStartUnitIdx == -1, "default idx -1");
		Check(c.ControlSeed == 12345, "ControlSeed 12345");
	}

	static void InitialStops()
	{
		foreach (bool lng in new[] { true, false })
		{
			string side = lng ? "long" : "short";
			var es = Mkt();
			es.SignalLow = 4990; es.SignalHigh = 5010; es.SwingLow = 4980; es.SwingHigh = 5020; es.EntryStop = lng ? 4990 : 5010;
			var e = Eng(c => { c.Embedded = true; c.StopTicks = 20; c.StopPct = 0.01; }, es);
			double entry = 5000;
			e.Effective.InitialStop = EInitialStop.AtrMultiple;
			double atr = e.InitialStop(lng, entry, es);
			Check(Near(atr, lng ? 5000 - 3.5 : 5000 + 3.5), side + " AtrMultiple widened to ES floor 14 ticks (3pt raw < 3.5)");
			e.Effective.InitialStop = EInitialStop.FixedTicks;
			Check(Near(e.InitialStop(lng, entry, es), lng ? 4995 : 5005), side + " FixedTicks 20 = 5pt, outside the floor");
			e.Config.StopTicks = 8;
			Check(Near(e.InitialStop(lng, entry, es), lng ? 4996.5 : 5003.5), side + " FixedTicks 8 widened to 14");
			e.Effective.InitialStop = EInitialStop.SignalBarExtreme;
			Check(Near(e.InitialStop(lng, entry, es), lng ? 4989.75 : 5010.25), side + " SignalBarExtreme");
			e.Effective.InitialStop = EInitialStop.SwingExtreme;
			Check(Near(e.InitialStop(lng, entry, es), lng ? 4979.75 : 5020.25), side + " SwingExtreme");
			e.Effective.InitialStop = EInitialStop.Percent;
			Check(Near(e.InitialStop(lng, entry, es), lng ? 4950 : 5050), side + " Percent 1");
			e.Effective.InitialStop = EInitialStop.EntryProvided;
			Check(Near(e.InitialStop(lng, entry, es), lng ? 4990 : 5010), side + " EntryProvided kept when outside the floor");
			es.EntryStop = lng ? 4998 : 5002;
			Check(Near(e.InitialStop(lng, entry, es), lng ? 4996.5 : 5003.5), side + " EntryProvided widened to the floor");

			var nq = Mkt(0.25, 20, 19, 2);
			e.Effective.InitialStop = EInitialStop.AtrMultiple;
			Check(Near(e.InitialStop(lng, entry, nq), lng ? 5000 - 4.75 : 5000 + 4.75), side + " NQ floor 19 ticks widens a 3pt ATR stop");
		}
		var bad = Eng(c => { c.StopTicks = 0; c.InitialStop = EInitialStop.FixedTicks; });
		Check(bad.Effective.InitialStop == EInitialStop.AtrMultiple && Has(bad.Log, "Error: GX INITIAL-STOP invalid(FixedTicks StopTicks=0) using AtrMultiple"), "FixedTicks 0 falls back");
		Check(bad.Log.Count(s => s.Contains("INITIAL-STOP invalid")) == 1, "invalid stop logged once");
		bad.InitialStop(true, 5000, Mkt());
		Check(bad.Log.Count(s => s.Contains("INITIAL-STOP invalid")) == 1, "later stops do not log the error again");
		var pct = Eng(c => { c.InitialStop = EInitialStop.Percent; c.StopPct = 0; });
		Check(pct.Effective.InitialStop == EInitialStop.AtrMultiple && Has(pct.Log, "invalid(Percent StopPct=0)"), "Percent 0 falls back");
		var sw = Eng(c => { c.InitialStop = EInitialStop.SwingExtreme; c.StopSwingBars = 0; });
		Check(Has(sw.Log, "invalid(SwingExtreme StopSwingBars=0)"), "SwingExtreme 0 falls back");
		var wrap = Eng(c => { c.Embedded = false; c.InitialStop = EInitialStop.EntryProvided; });
		Check(wrap.Effective.InitialStop == EInitialStop.AtrMultiple && Has(wrap.Log, "invalid(EntryProvided EntryProvided=wrapper)"), "EntryProvided invalid in the wrapper");
		var emb = Eng(c => { c.Embedded = true; c.InitialStop = EInitialStop.EntryProvided; });
		Check(emb.Effective.InitialStop == EInitialStop.EntryProvided && !Has(emb.Log, "INITIAL-STOP invalid"), "EntryProvided valid when embedded");
	}

	static void Disaster()
	{
		foreach (bool lng in new[] { true, false })
		{
			var m = Mkt();
			m.SignalLow = 4990; m.SignalHigh = 5010; m.SwingLow = 4988; m.SwingHigh = 5012;
			var e = Eng(c => { c.StopTicks = 20; c.StopPct = 0.0005; }, m);
			e.Effective.InitialStop = EInitialStop.AtrMultiple;
			Check(Near(e.DisasterDistance(5000, m), 3.5) && Near(e.DisasterDollars(5000, m), 175), (lng ? "long " : "short ") + "ATR disaster uses the floor, $175/contract");
			e.Effective.InitialStop = EInitialStop.FixedTicks;
			Check(Near(e.DisasterDistance(5000, m), 5), "FixedTicks disaster is 20 ticks");
			e.Config.StopTicks = 4;
			Check(Near(e.DisasterDistance(5000, m), 3.5), "FixedTicks disaster never under the floor");
			e.Config.StopTicks = 20;
			e.Effective.InitialStop = EInitialStop.Percent;
			Check(Near(e.DisasterDistance(5000, m), 3.5), "Percent 0.05 of 5000 is under the floor");
			e.Config.StopPct = 0.01;
			Check(Near(e.DisasterDistance(5000, m), 50), "Percent 1 disaster is 50 points");
			e.Effective.InitialStop = EInitialStop.SignalBarExtreme;
			double sig = Math.Max(Math.Abs(5000 - (4990 - 0.25)), Math.Abs((5010 + 0.25) - 5000));
			Check(Near(e.DisasterDistance(5000, m), sig), "SignalBarExtreme disaster is the larger side");
			e.Effective.InitialStop = EInitialStop.SwingExtreme;
			double swd = Math.Max(Math.Abs(5000 - (4988 - 0.25)), Math.Abs((5012 + 0.25) - 5000));
			Check(Near(e.DisasterDistance(5000, m), swd), "SwingExtreme disaster is the larger side");
			double prior = e.DisasterDistance(5000, m);
			Check(Near(ExitSession.HandoverStop(lng, 5002, 3.5, 0.25), lng ? 4998.5 : 5005.5), (lng ? "long" : "short") + " handover stop is fill ∓ the prior flat distance");
			var p = new ExitPosition();
			Check(e.DisasterThisBar(p, true, 5000, m) && p.DisasterCalling && Near(p.DisasterDistance, prior), "disaster called while flat");
			Check(!e.DisasterThisBar(p, false, 5002, m) && !p.DisasterCalling, "disaster not called in a position");
			Check(e.DisasterThisBar(p, true, 5000, m) && p.DisasterCalling, "disaster called again once flat");
		}
		var emb = Eng(c => c.Embedded = true);
		Check(!emb.DisasterThisBar(new ExitPosition(), true, 5000, Mkt()) && Has(emb.Log, "GX START") && !Has(emb.Log, "FILLBAR"), "embedded sends no disaster stop and no FILLBAR line");
		var off = Eng(c => c.FillBarDisasterStop = false);
		Check(!off.DisasterThisBar(new ExitPosition(), true, 5000, Mkt()) && Has(off.Log, "FILLBAR-UNPROTECTED"), "FillBarDisasterStop off");
		var on = Eng();
		Check(Has(on.Log, "EXIT Info: GX FILLBAR-PROTECTION mode(DisasterStop) builtin(GenerateStopLoss PerContract) handover(next bar after fill)"), "FILLBAR-PROTECTION line");
		Check(on.NoteFillBarStop(true, true, 100, 80, 12) && on.FillBarStops == 1 && Has(on.Log, "FILLBAR-STOP bar(12) netChange($-20.00)"), "FILLBAR-STOP detected");
		Check(!on.NoteFillBarStop(false, true, 100, 80, 13) && on.FillBarStops == 1, "a seen position is not a fill-bar stop");
	}

	static void Triggers()
	{
		foreach (bool lng in new[] { true, false })
		{
			double entry = 5000, r = 4, tick = 0.25, bpv = 50;
			string err;
			double dR = ExitSession.TriggerDistance(ETriggerUnit.RMultiple, 1, entry, r, tick, bpv, out err);
			double dP = ExitSession.TriggerDistance(ETriggerUnit.PercentOfEntry, 0.005, entry, r, tick, bpv, out err);
			double dT = ExitSession.TriggerDistance(ETriggerUnit.Ticks, 6, entry, r, tick, bpv, out err);
			double dPt = ExitSession.TriggerDistance(ETriggerUnit.Points, 1.1, entry, r, tick, bpv, out err);
			double dC = ExitSession.TriggerDistance(ETriggerUnit.CurrencyPerContract, 250, entry, r, tick, bpv, out err);
			Check(Near(dR, 4) && Near(ExitSession.TriggerLevel(lng, entry, dR, tick), lng ? 5004 : 4996), (lng ? "L" : "S") + " RMultiple");
			Check(Near(dP, 25) && Near(ExitSession.TriggerLevel(lng, entry, dP, tick), lng ? 5025 : 4975), (lng ? "L" : "S") + " PercentOfEntry");
			Check(Near(dT, 1.5) && Near(ExitSession.TriggerLevel(lng, entry, dT, tick), lng ? 5001.5 : 4998.5), (lng ? "L" : "S") + " Ticks");
			Check(Near(ExitSession.TriggerLevel(lng, entry, dPt, tick), lng ? 5001.25 : 4998.75), (lng ? "L" : "S") + " Points 1.1 rounds away to 1.25");
			Check(Near(dC, 5) && Near(ExitSession.TriggerLevel(lng, entry, dC, tick), lng ? 5005 : 4995), (lng ? "L" : "S") + " CurrencyPerContract $250 = 5pt");
			Check(double.IsNaN(ExitSession.TriggerDistance(ETriggerUnit.RMultiple, 0, entry, r, tick, bpv, out err)) && err == "value<=0", (lng ? "L" : "S") + " value 0 is off");
		}
		var e = Eng(c => { c.T1Value = 0; });
		Check(!e.T1On && Has(e.Log, "Error: GX T1 value(0) <= 0: feature off"), "T1 value 0 logs Error and turns the feature off");
		var f = Eng(c => { c.FinalTargetValue = -1; });
		Check(!f.FinalOn && Has(f.Log, "Error: GX FINAL value(-1) <= 0: feature off"), "negative final target is off");
		var be = Eng(c => { c.BreakEven = EBreakEven.AtTrigger; c.BreakEvenValue = 0; });
		Check(be.BeDisabled && Has(be.Log, "Error: GX BE value(0) <= 0: feature off"), "BE value 0 is off");
		var tr = Eng(c => { c.TrailStart = ETrailStart.AtTrigger; c.TrailStartValue = 0; });
		Check(tr.TrailTriggerDisabled && Has(tr.Log, "Error: GX TRAIL value(0) <= 0: feature off"), "trail start value 0 is off");
	}

		static void Rev06()
	{
		var off = Eng();
		Check(!off.FinalOn && off.Config.FinalTargetValue == 0, "FinalTargetValue 0 leaves no final target");
		foreach (bool lng in new[] { true, false })
		{
			var e = Eng(c => { c.TrailStart = ETrailStart.AtTrigger; c.TargetMode = ETargetMode.None; });
			var p = new ExitPosition();
			double stop = lng ? 4996 : 5004;
			e.Open(p, lng, 5000, 5000, stop, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			var bar = Bar(lng, lng ? 5003.75 : 4996.25, lng ? 4996.5 : 5003.5, lng ? 5003.75 : 4996.25);
			var d0 = e.Manage(p, bar);
			Check(d0.Reason == null && !p.TrailOn, (lng ? "L" : "S") + " AtTrigger 1R not reached yet");
			var hit = Bar(lng, lng ? 5004 : 4996, lng ? 4996.5 : 5003.5, lng ? 5004 : 4996);
			var d1 = e.Manage(p, hit);
			Check(d1.Reason == null && p.TrailOn, (lng ? "L" : "S") + " TrailStart AtTrigger RMultiple 1 starts at ±1R");
		}
	}

	static void T1QtyAndSkip()
	{
		int[] qs = { 1, 2, 3, 5 };
		double[] pcts = { 0, 0.33, 0.5, 1 };
		foreach (int q in qs)
		{
			foreach (double pct in pcts)
			{
				int exitAt = ExitSession.T1Qty(q, pct, ESingleLotMode.ExitAtT1, ETargetMode.ScaleOutThenRunner);
				int runner = ExitSession.T1Qty(q, pct, ESingleLotMode.RunnerOnly, ETargetMode.ScaleOutThenRunner);
				int expect;
				if (pct == 0) expect = 0;
				else if (q == 1) expect = 1;
				else if (pct >= 1) expect = q;
				else
				{
					expect = (int)Math.Floor(q * pct);
					if (expect < 1) expect = 1;
					if (expect > q - 1) expect = q - 1;
				}
				Check(exitAt == expect, "T1 q=" + q + " pct=" + pct + " ExitAtT1 => " + expect + " got " + exitAt);
				Check(q == 1 ? runner == (pct == 0 ? 0 : 0) : runner == exitAt, "T1 q=" + q + " pct=" + pct + " RunnerOnly");
				if (q == 1 && pct > 0) Check(runner == 0 && exitAt == 1, "q=1 SingleLotMode");
			}
		}
		Check(ExitSession.T1Qty(4, 0.5, ESingleLotMode.ExitAtT1, ETargetMode.None) == 0, "TargetMode None has no T1");
		Check(ExitSession.T1Qty(4, 0.1, ESingleLotMode.ExitAtT1, ETargetMode.SingleTarget) == 4, "SingleTarget takes the whole position");

		var when = new DateTime(2024, 6, 3, 10, 0, 0);
		foreach (bool lng in new[] { true, false })
		{
			double planned = 5000;
			double plannedStop = lng ? 4996 : 5004;
			double t1 = lng ? 5004 : 4996;
			double fillShort = lng ? 5002 : 4998;
			double actualStop = lng ? 4999 : 5001;
			var e = Eng();
			var p = new ExitPosition();
			e.Open(p, lng, planned, plannedStop, fillShort, actualStop, 2, 0.25, 50, 100000, "LE", when, 0);
			Check(!p.T1Skipped && p.T1Qty == 1 && Near(p.T1Level, t1), (lng ? "L" : "S") + " fill short of the planned T1 keeps it");
			Check(Near(p.PlannedRPrice, 4) && Near(p.InitialRPrice, 3) && Near(p.T1Level, t1), (lng ? "L" : "S") + " planned T1 uses planned R, not the fill R");

			var past = Eng();
			var pp = new ExitPosition();
			double fillPast = lng ? 5006 : 4994;
			past.Open(pp, lng, planned, plannedStop, fillPast, actualStop, 2, 0.25, 50, 100000, "LE", when, 0);
			Check(pp.T1Skipped && pp.T1Qty == 0 && pp.TrailOn && Near(pp.T1Level, t1), (lng ? "L" : "S") + " fill at or beyond the planned T1 skips");
			Check(past.Log.Any(s => s.Contains("T1-SKIPPED side(" + (lng ? "+1" : "-1") + ")") && s.Contains("action(trail-all)") && s.Contains("qty(2)")), (lng ? "L" : "S") + " T1-SKIPPED info line");

			var fin = Eng(c => c.FinalTargetValue = 2);
			var pf = new ExitPosition();
			fin.Open(pf, lng, planned, plannedStop, fillPast, actualStop, 2, 0.25, 50, 100000, "LE", when, 0);
			Check(pf.T1Skipped && !pf.FinalSkipped && Near(pf.FinalLevel, lng ? 5008 : 4992), (lng ? "L" : "S") + " final target stays beyond the fill");

			var single = Eng(c => { c.TargetMode = ETargetMode.SingleTarget; c.FinalTargetValue = 1; });
			var ps = new ExitPosition();
			single.Open(ps, lng, planned, plannedStop, fillPast, actualStop, 2, 0.25, 50, 100000, "LE", when, 0);
			Check(ps.T1Skipped && ps.FinalSkipped && ps.TrailOn && Near(ps.FinalLevel, t1), (lng ? "L" : "S") + " SingleTarget passed at the fill trails all");
		}
		var plan = Eng();
		double pe, ps2;
		Check(plan.NotePlan(true, true, true, 5000, 4996, 10, 10, out pe, out ps2) && plan.PlanSource == "plan" && Near(pe, 5000) && Near(ps2, 4996), "valid plan keys => plan");
		Check(!Has(plan.Log, _ExitEngine.PlanFillInfo), "a valid plan does not log the fill fallback");
		Check(!plan.NotePlan(true, false, true, 5000, 4996, 10, 10, out pe, out ps2) && plan.PlanSource == "fill" && Has(plan.Log, _ExitEngine.PlanFillInfo), "missing key => fill");
		int nPlan = plan.Log.Count(s => s.Contains("T1-PLAN"));
		Check(!plan.NotePlan(true, true, true, double.NaN, 4996, 10, 10, out pe, out ps2) && plan.PlanSource == "fill", "non-finite => fill");
		Check(!plan.NotePlan(true, true, true, 5000, 5001, 10, 10, out pe, out ps2), "wrong side => fill");
		Check(!plan.NotePlan(false, true, true, 5000, 4996, 10, 10, out pe, out ps2), "short plan with the stop below entry => fill");
		Check(!plan.NotePlan(true, true, true, 5000, 4996, 12, 10, out pe, out ps2), "keys written after the fill bar => fill");
		Check(plan.Log.Count(s => s.Contains("T1-PLAN")) == nPlan, "fill fallback is logged once per run");
		Check(_ExitEngine.PlanKeysValid(false, true, true, 5000, 5004, 9, 10), "short plan written before the fill is valid");
		Check(!_ExitEngine.PlanKeysValid(true, true, true, double.PositiveInfinity, 4996, 10, 10), "infinity is not a plan");
		var m = Mkt();
		Check(Near(_ExitEngine.InitialStop(EInitialStop.AtrMultiple, true, 5000, m, new ExitConfig(), false), 4996.5), "static InitialStop matches the widened ATR stop");
	}

	static void BreakEvenAndTrail()
	{
		foreach (bool lng in new[] { true, false })
		{
			var e = Eng();
			var p = new ExitPosition();
			double fill = 5000, stop = lng ? 4996 : 5004;
			e.Open(p, lng, fill, fill, stop, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			e.ScaleOut(p, 1, lng ? 5004 : 4996, 50);
			var bar = Bar(lng, lng ? 5004 : 4996.5, lng ? 4996.5 : 5003.5, lng ? 5004 : 4996.5);
			var d = e.Manage(p, bar);
			double be = ExitSession.BreakEvenStop(lng, fill, 1, 0.25);
			Check(p.BeDone && Near(p.Stop, be) && d.Reason == null, (lng ? "L" : "S") + " AfterT1 moves the stop to entry ± 1 tick");

			var tight = Eng();
			var pT = new ExitPosition();
			tight.Open(pT, lng, fill, fill, lng ? 5001 : 4999, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			tight.ScaleOut(pT, 1, lng ? 5004 : 4996, 50);
			tight.Manage(pT, bar);
			Check(Near(pT.Stop, lng ? 5001 : 4999), (lng ? "L" : "S") + " BE does not loosen a tighter stop");

			var fb = Eng(c => { c.T1ScalePct = 0; c.BreakEven = EBreakEven.AfterT1; });
			Check(Has(fb.Log, "GX BE AfterT1 fallback(AtTrigger)") && Has(fb.Log, "GX TRAIL AfterT1 fallback(AtTrigger)"), "fallback logged once for BE and trail");
			Check(fb.Log.Count(s => s.Contains("fallback(AtTrigger)")) == 2, "each fallback once");
			var pF = new ExitPosition();
			fb.Open(pF, lng, fill, fill, stop, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(pF.T1Qty == 0, "no T1 order when scale is 0");
			var early = Bar(lng, 5002, 4998, lng ? 5002 : 4998);
			fb.Manage(pF, early);
			Check(!pF.BeDone && !pF.TrailOn, (lng ? "L" : "S") + " fallback waits for +1R");
			var hit = Bar(lng, lng ? 5004 : 4996, lng ? 4996.5 : 5003.5, lng ? 5004 : 4996);
			fb.Manage(pF, hit);
			Check(pF.BeDone && pF.TrailOn, (lng ? "L" : "S") + " fallback AtTrigger fires at ±1R");

			var tr = Eng(c => { c.TrailStart = ETrailStart.Immediately; c.TrailAtrMult = 1; c.TargetMode = ETargetMode.None; c.BreakEven = EBreakEven.Off; });
			var pR = new ExitPosition();
			tr.Open(pR, lng, fill, fill, stop, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			double close = lng ? 5010 : 4990;
			double extreme = lng ? 5010.2 : 4989.8;
			var tbar = Bar(lng, extreme, lng ? 4996.5 : 5003.5, close);
			tbar.AtrTrail = 0.3;
			tr.Manage(pR, tbar);
			double candidate = lng ? pR.Extreme - 0.3 : pR.Extreme + 0.3;
			double capped = lng ? Math.Max(stop, Math.Min(candidate, close - 0.25)) : Math.Min(stop, Math.Max(candidate, close + 0.25));
			Check(candidate < close && candidate > close - 0.25 || !lng, (lng ? "L" : "S") + " fixture puts the candidate inside the last tick");
			if (!lng) Check(candidate > close && candidate < close + 0.25, "short fixture puts the candidate inside the last tick");
			Check(Near(pR.Stop, capped), (lng ? "L" : "S") + " trail capped one tick inside the close, got " + pR.Stop.ToString(CultureInfo.InvariantCulture));
			double held = pR.Stop;
			var back = Bar(lng, lng ? 5010 : 4990, lng ? 5010 : 4990, lng ? 5010.5 : 4989.9);
			back.AtrTrail = 8;
			var backDecision = tr.Manage(pR, back);
			Check(backDecision.Reason == null && (lng ? pR.Stop >= held - 1e-9 : pR.Stop <= held + 1e-9), (lng ? "L" : "S") + " trail is one-way");

			var thru = Eng(c => { c.TrailStart = ETrailStart.Immediately; c.TrailMode = ETrailMode.Ema; c.TargetMode = ETargetMode.None; c.BreakEven = EBreakEven.Off; });
			var pU = new ExitPosition();
			thru.Open(pU, lng, fill, fill, stop, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			var ubar = Bar(lng, lng ? 5001 : 4990, lng ? 5010 : 4999, lng ? 5000.25 : 4999.75);
			ubar.Ema = lng ? 5002 : 4998;
			var ud = thru.Manage(pU, ubar);
			Check(ud.TrailThrough && ud.Reason == null && pU.TrailThroughNext, (lng ? "L" : "S") + " candidate through the market arms TRAIL-THROUGH");
			var next = Bar(lng, lng ? 5001 : 4990, lng ? 5010 : 4999, lng ? 5000.5 : 4999.5);
			var nd = thru.Manage(pU, next);
			Check(nd.Reason == "TRAIL-THROUGH", (lng ? "L" : "S") + " next bar exits TRAIL-THROUGH");
		}
	}

	static ExitBar Bar(bool lng, double favorable, double adverse, double close)
	{
		return new ExitBar
		{
			High = lng ? favorable : Math.Max(adverse, close),
			Low = lng ? Math.Min(adverse, close) : favorable,
			Close = close,
			Tick = 0.25,
			Bpv = 50,
			AtrTrail = 2,
			TimeEt = new DateTime(2024, 6, 3, 10, 1, 0),
			BarMinutes = 1,
			MinutesToNews = double.NaN
		};
	}

	static void Precedence()
	{
		string all = ExitSession.Precedence(true, true, true, true, true, true, true, true, true, "T1");
		Check(all == "FLAT-BY-MM", "1 force close wins");
		Check(ExitSession.Precedence(false, true, true, true, true, true, true, true, true, "TARGET") == "STOP", "2 stop before target");
		Check(ExitSession.Precedence(false, false, true, true, true, true, true, true, true, "T1") == "T1", "3 target");
		Check(ExitSession.Precedence(false, false, false, true, true, true, true, true, true, "T1") == "NEWS", "4 news");
		Check(ExitSession.Precedence(false, false, false, false, true, true, true, true, true, "T1") == "FLATBY", "5 session");
		Check(ExitSession.Precedence(false, false, false, false, false, true, true, true, true, "T1") == "ROLL", "6 roll");
		Check(ExitSession.Precedence(false, false, false, false, false, false, true, true, true, "T1") == "INVALIDATE", "7 invalidate");
		Check(ExitSession.Precedence(false, false, false, false, false, false, false, true, true, "T1") == "TIME", "8 time");
		Check(ExitSession.Precedence(false, false, false, false, false, false, false, false, true, "T1") == "CONTROL", "9 control");
		Check(ExitSession.Precedence(false, false, false, false, false, false, false, false, false, "T1") == null, "none");

		foreach (bool lng in new[] { true, false })
		{
			var e = Eng(c => { c.Embedded = true; c.ExitControl = EExitControl.FixedBars; c.NewsExitMinutes = 30; });
			e.MappedBars = 2;
			var p = new ExitPosition();
			e.Open(p, lng, 5000, 5000, lng ? 4990 : 5010, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			p.ControlN = 1;
			var bar = Bar(lng, 5001, lng ? 4980 : 5020, 5000);
			bar.ForceClose = true;
			bar.Invalidate = true;
			bar.RollFlattenBar = true;
			bar.TimeEt = new DateTime(2024, 6, 3, 15, 55, 0);
			bar.MinutesToNews = 5;
			var d = e.Manage(p, bar);
			Check(d.Reason == "FLAT-BY-MM", (lng ? "L" : "S") + " Manage returns the first of several exits");
		}
	}

	static void Clock()
	{
		foreach (bool lng in new[] { true, false })
		{
			var e = Eng(c => c.TimeStopBars = 3);
			var p = new ExitPosition();
			e.Open(p, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			ExitDecision d = new ExitDecision();
			for (int i = 0; i < 2; i++) d = e.Manage(p, Quiet(lng, new DateTime(2024, 6, 3, 10, i + 1, 0)));
			Check(d.Reason == null, (lng ? "L" : "S") + " time stop waits for 3 bars");
			d = e.Manage(p, Quiet(lng, new DateTime(2024, 6, 3, 10, 4, 0)));
			Check(d.Reason == "TIME", (lng ? "L" : "S") + " time stop on bar 3");

			var em = Eng(c => c.TimeStopMinutes = 30);
			var pm = new ExitPosition();
			em.Open(pm, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(em.Manage(pm, Quiet(lng, new DateTime(2024, 6, 3, 10, 29, 0))).Reason == null, (lng ? "L" : "S") + " 29 min is not the time stop");
			Check(em.Manage(pm, Quiet(lng, new DateTime(2024, 6, 3, 10, 30, 0))).Reason == "TIME", (lng ? "L" : "S") + " 30 min time stop");

			var es = Eng();
			var ps = new ExitPosition();
			es.Open(ps, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(es.Manage(ps, Quiet(lng, new DateTime(2024, 6, 3, 15, 54, 0))).Reason == null, (lng ? "L" : "S") + " 15:54 holds");
			Check(es.Manage(ps, Quiet(lng, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " FlatBy 15:55");

			var eve = Eng();
			var peven = new ExitPosition();
			eve.Open(peven, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 11, 17, 18, 0, 0), 0);
			Check(eve.Manage(peven, Quiet(lng, new DateTime(2024, 11, 17, 18, 20, 0))).Reason == null, (lng ? "L" : "S") + " 18:20 is held; the deadline is the next 15:55");
			Check(eve.Manage(peven, Quiet(lng, new DateTime(2024, 11, 18, 15, 54, 0))).Reason == null, (lng ? "L" : "S") + " 15:54 the next day still holds");
			Check(eve.Manage(peven, Quiet(lng, new DateTime(2024, 11, 18, 15, 55, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " the next day's 15:55 is FLATBY");
			var night = Eng();
			var pnight = new ExitPosition();
			night.Open(pnight, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 11, 18, 0, 0, 0), 0);
			Check(night.Manage(pnight, Quiet(lng, new DateTime(2024, 11, 18, 0, 30, 0))).Reason == null, (lng ? "L" : "S") + " 00:30 is before FlatBy");

			var ee = Eng();
			var pe = new ExitPosition();
			ee.Open(pe, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			var early = Quiet(lng, new DateTime(2024, 6, 3, 13, 9, 0));
			early.EarlyClose = true; early.RthCloseHHMM = 1315;
			Check(ee.Manage(pe, early).Reason == null, (lng ? "L" : "S") + " early close waits until RthClose − 5 min");
			early.TimeEt = new DateTime(2024, 6, 3, 13, 10, 0);
			Check(ee.Manage(pe, early).Reason == "FLATBY", (lng ? "L" : "S") + " early close flattens at 13:10");

			var hol = Eng();
			var ph = new ExitPosition();
			hol.Open(ph, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			var hb = Quiet(lng, new DateTime(2024, 6, 3, 15, 55, 0));
			hb.HolidayClosed = true;
			Check(hol.Manage(ph, hb).Reason == null, (lng ? "L" : "S") + " a full-close holiday does not flatten");
		}
		var daily = Mkt();
		daily.BarKind = EGxBarKind.Day; daily.DailyOrLonger = true; daily.ResolutionLabel = "1 day"; daily.BarMinutes = 1440;
		var ed = Eng(null, daily);
		Check(Has(ed.Log, "Warning: GX SESSION FlatBy ignored on 1 day bars: HoldOvernight"), "daily FlatBy warning");
		var pd = new ExitPosition();
		ed.Open(pd, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 0, 0, 0), 0);
		var db = Quiet(true, new DateTime(2024, 6, 3, 15, 55, 0));
		Check(ed.Manage(pd, db).Reason == null, "daily FlatBy does not fire inside the bar");

		var hold = Eng(c => { c.SessionExit = ESessionExit.HoldOvernight; c.MaxHoldDays = 2; });
		var ph2 = new ExitPosition();
		hold.Open(ph2, false, 5000, 5000, 5100, 1, 0.25, 50, 100000, "SE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		Check(hold.Manage(ph2, Quiet(false, new DateTime(2024, 6, 4, 15, 55, 0))).Reason == null, "MaxHoldDays 2 holds on day 1");
		// Owner 2026-11-22 11:53 CT ("I mean hold till next session close"): N sessions end at the Nth next session's cutoff.
		Check(hold.Manage(ph2, Quiet(false, new DateTime(2024, 6, 5, 10, 0, 0))).Reason == null, "MaxHoldDays 2 holds into session 2");
		Check(hold.Manage(ph2, Quiet(false, new DateTime(2024, 6, 5, 15, 55, 0))).Reason == "TIME", "MaxHoldDays 2 exits at session 2's cutoff");

		var news = Eng(c => c.NewsExitMinutes = 10);
		Check(!ExitSession.NewsWindow(0, 10, 1) && !ExitSession.NewsWindow(11, 10, 1) && ExitSession.NewsWindow(10, 10, 1) && !ExitSession.NewsWindow(double.NaN, 10, 1), "news window 0 < m < N+B");
		var pn = new ExitPosition();
		news.Open(pn, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		var nb = Quiet(true, new DateTime(2024, 6, 3, 10, 1, 0));
		nb.MinutesToNews = 10;
		Check(news.Manage(pn, nb).Reason == "NEWS", "news exit inside the window");

		var roll = Eng(c => c.SessionExit = ESessionExit.HoldOvernight);
		var pr = new ExitPosition();
		roll.Open(pr, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		var rb = Quiet(true, new DateTime(2024, 6, 3, 16, 0, 0));
		rb.RollFlattenBar = true;
		Check(roll.Manage(pr, rb).Reason == "ROLL", "roll flatten before the splice");
		var ign = Eng(c => { c.SessionExit = ESessionExit.HoldOvernight; c.RollExit = ERollExit.Ignore; });
		var pi = new ExitPosition();
		ign.Open(pi, false, 5000, 5000, 5100, 1, 0.25, 50, 100000, "SE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		var ib = Quiet(false, new DateTime(2024, 6, 3, 16, 0, 0));
		ib.RollFlattenBar = true;
		Check(ign.Manage(pi, ib).Reason == null, "Ignore does not flatten on the splice");
	}

	static void FlatByAfterEntry()
	{
		var rthDeadline = ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 10, 0, 0), 1555);
		Check(rthDeadline == new DateTime(2024, 6, 3, 15, 55, 0), "a 10:00 entry is due at 15:55 the same day");
		var after = ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 16, 0, 0), 1555);
		Check(after == new DateTime(2024, 6, 4, 15, 55, 0), "a 16:00 entry is due at 15:55 the next day");
		var eve = ExitSession.FlatByDeadline(new DateTime(2024, 11, 17, 18, 20, 0), 1555);
		Check(eve == new DateTime(2024, 11, 18, 15, 55, 0), "an 18:20 Globex entry is due at 15:55 the next day");
		var atCut = ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 15, 55, 0), 1555);
		Check(atCut == new DateTime(2024, 6, 4, 15, 55, 0), "an entry exactly at 15:55 waits for the next cutoff");

		foreach (bool lng in new[] { true, false })
		{
			var e = Eng();
			var p = new ExitPosition();
			var entry = new DateTime(2024, 6, 3, 10, 0, 0);
			e.Open(p, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", entry, 0);
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 3, 15, 54, 0))).Reason == null, (lng ? "L" : "S") + " RTH 10:00 holds at 15:54");
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " RTH 10:00 closes at 15:55 the same day");

			var late = Eng();
			var pl = new ExitPosition();
			late.Open(pl, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 16, 0, 0), 0);
			Check(late.Manage(pl, Quiet(lng, new DateTime(2024, 6, 3, 16, 0, 0))).Reason == null, (lng ? "L" : "S") + " a 16:00 entry is not closed on its fill bar");
			Check(late.Manage(pl, Quiet(lng, new DateTime(2024, 6, 3, 18, 20, 0))).Reason == null, (lng ? "L" : "S") + " a 16:00 entry is held through the evening");
			Check(late.Manage(pl, Quiet(lng, new DateTime(2024, 6, 4, 15, 54, 0))).Reason == null, (lng ? "L" : "S") + " a 16:00 entry holds at 15:54 the next day");
			Check(late.Manage(pl, Quiet(lng, new DateTime(2024, 6, 4, 15, 55, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " a 16:00 entry closes at the next day's 15:55");

			var gap = Eng();
			var pg = new ExitPosition();
			gap.Open(pg, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 16, 0, 0), 0);
			Check(gap.Manage(pg, Quiet(lng, new DateTime(2024, 6, 4, 16, 10, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " the first bar after the deadline flattens when 15:55 itself has no bar");

			var globex = Eng();
			var pgx = new ExitPosition();
			var night = new DateTime(2024, 11, 17, 18, 20, 0);
			globex.Open(pgx, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", night, 0);
			Check(globex.Manage(pgx, Quiet(lng, night)).Reason == null, (lng ? "L" : "S") + " 18:20 is not a flat-by");
			Check(globex.Manage(pgx, Quiet(lng, new DateTime(2024, 11, 18, 0, 30, 0))).Reason == null, (lng ? "L" : "S") + " overnight 00:30 is still before the next 15:55");
			Check(globex.Manage(pgx, Quiet(lng, new DateTime(2024, 11, 18, 15, 55, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " an 18:20 entry closes at the next day's 15:55");

			var fri = Eng();
			var pf = new ExitPosition();
			fri.Open(pf, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 11, 15, 18, 20, 0), 0);
			Check(fri.Manage(pf, Quiet(lng, new DateTime(2024, 11, 17, 18, 0, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " a Friday 18:20 entry flattens on the first bar after Saturday 15:55");

			var add = Eng();
			var pa = new ExitPosition();
			var original = new DateTime(2024, 6, 3, 16, 0, 0);
			add.Open(pa, lng, 5000, 5000, lng ? 4900 : 5100, 2, 0.25, 50, 100000, "LE", original, 0);
			add.OnAdd(pa, 5010, 1, lng ? 5008 : 5012, 5005, 50, 0.25);
			Check(pa.FillTime == original && pa.AddCount == 1, (lng ? "L" : "S") + " an add keeps the original entry time");
			Check(add.Manage(pa, Quiet(lng, new DateTime(2024, 6, 4, 10, 0, 0))).Reason == null, (lng ? "L" : "S") + " the morning after an add is not a new deadline");
			Check(add.Manage(pa, Quiet(lng, new DateTime(2024, 6, 4, 15, 55, 0))).Reason == "FLATBY", (lng ? "L" : "S") + " the add exits at the original entry's next 15:55");
		}
	}

	static TimeZoneInfo Tz(string windowsId, string iana)
	{
		try { return TimeZoneInfo.FindSystemTimeZoneById(windowsId); }
		catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById(iana); }
		catch (InvalidTimeZoneException) { return TimeZoneInfo.FindSystemTimeZoneById(iana); }
	}

	static void FlatByExchangeClock()
	{
		TimeZoneInfo ct = Tz("Central Standard Time", "America/Chicago");
		TimeZoneInfo et = Tz("Eastern Standard Time", "America/New_York");
		var exch = new DateTime(2024, 6, 3, 15, 50, 0);
		var local = new DateTime(2024, 6, 3, 16, 50, 0);
		DateTime fromExchange = ExitSession.ToExchangeClock(exch, ct, ct);
		DateTime fromLocal = ExitSession.ToExchangeClock(local, et, ct);
		Check(fromExchange == fromLocal && fromExchange == exch, "a CME Exchange bar and the same instant on an Eastern Local chart are one Central time");
		DateTime due = ExitSession.FlatByDeadline(fromExchange, 1555);
		Check(due == ExitSession.FlatByDeadline(fromLocal, 1555) && due == new DateTime(2024, 6, 3, 15, 55, 0), "that futures entry is due at 15:55 Central the same day");
		var lateEx = new DateTime(2024, 6, 3, 16, 0, 0);
		var lateLocal = new DateTime(2024, 6, 3, 17, 0, 0);
		DateTime late = ExitSession.ToExchangeClock(lateLocal, et, ct);
		Check(late == ExitSession.ToExchangeClock(lateEx, ct, ct) && ExitSession.FlatByDeadline(late, 1555) == new DateTime(2024, 6, 4, 15, 55, 0), "a 16:00 Central entry is held to 15:55 Central the next day");
		var stock = new DateTime(2024, 6, 3, 15, 50, 0);
		DateTime stockEt = ExitSession.ToExchangeClock(stock, et, et);
		Check(stockEt == stock && ExitSession.FlatByDeadline(stockEt, 1555) == new DateTime(2024, 6, 3, 15, 55, 0), "a NYSE stock uses Eastern: 15:50 is due at 15:55 Eastern the same day");
		Check(ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 16, 0, 0), 1555) == new DateTime(2024, 6, 4, 15, 55, 0), "a 16:00 Eastern stock entry is held to the next day's 15:55 Eastern");
		Check(ExitSession.ExchangeHhmm(new DateTime(2024, 11, 29), 1315, et, ct) == 1215, "an early close of 13:15 Eastern is 12:15 Central");
		DateTime winterEx = ExitSession.ToExchangeClock(new DateTime(2024, 1, 15, 15, 50, 0), ct, ct);
		DateTime winterLocal = ExitSession.ToExchangeClock(new DateTime(2024, 1, 15, 16, 50, 0), et, ct);
		Check(winterEx == winterLocal, "Central and Eastern stay one hour apart in January");
	}

	static void FlatByFromRegularSession()
	{
		TimeZoneInfo ct = Tz("Central Standard Time", "America/Chicago");
		TimeZoneInfo et = Tz("Eastern Standard Time", "America/New_York");
		int esEnd = ExitSession.ExchangeHhmm(new DateTime(2024, 6, 3), 1600, et, ct);
		int esFlat = ExitSession.FlatByFromSessionEnd(esEnd);
		Check(esEnd == 1500 && esFlat == 1455, "CME equity RTH ends 16:00 Eastern, so the flat-by is 14:55 Central");
		Check(ExitSession.FlatByFromSessionEnd(1600) == 1555, "NYSE regular session ends 16:00 Eastern, so the flat-by is 15:55 Eastern");
		Check(ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 10, 0, 0), esFlat) == new DateTime(2024, 6, 3, 14, 55, 0), "a morning CME entry closes at 14:55 Central the same day");
		Check(ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 15, 0, 0), esFlat) == new DateTime(2024, 6, 4, 14, 55, 0), "an entry after the CME cutoff is held to the next session's cutoff");
		Check(ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 16, 0, 0), 1555) == new DateTime(2024, 6, 4, 15, 55, 0), "an explicit FlatByHHMM still overrides the session");
		var e = Eng(c => c.FlatByHHMM = esFlat);
		var p = new ExitPosition();
		e.Open(p, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		Check(e.Manage(p, Quiet(true, new DateTime(2024, 6, 3, 14, 54, 0))).Reason == null, "14:54 Central holds");
		Check(e.Manage(p, Quiet(true, new DateTime(2024, 6, 3, 14, 55, 0))).Reason == "FLATBY", "14:55 Central is the CME session-end flat-by");
		var day = new DateTime(2024, 6, 3);
		Check(ExitSession.FlatByFromSessionEnd(ExitSession.ExchangeHhmm(day, 1430, et, ct)) == 1325, "CL flattens at 13:25 Central");
		Check(ExitSession.FlatByFromSessionEnd(ExitSession.ExchangeHhmm(day, 1330, et, ct)) == 1225, "GC flattens at 12:25 Central");
		Check(ExitSession.FlatByFromSessionEnd(ExitSession.ExchangeHhmm(day, 1500, et, ct)) == 1355, "ZN and 6E flatten at 13:55 Central");
		Check(ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 13, 30, 0), 1325) == new DateTime(2024, 6, 4, 13, 25, 0), "a CL entry after 13:25 Central is held to the next session");
		ExitSession.FlatByChoice early = ExitSession.ChooseFlatBy(-1, false, "", 0);
		Check(!early.Resolved && early.Hhmm == -1 && early.Source == "pending", "a call before the first bar does not fall back to 15:55");
		ExitSession.FlatByChoice esChoice = ExitSession.ChooseFlatBy(-1, true, "rth", 1500);
		Check(esChoice.Resolved && esChoice.Hhmm == 1455 && esChoice.Source == "rth", "once the RTH end is known, ES resolves to 14:55");
		ExitSession.FlatByChoice clChoice = ExitSession.ChooseFlatBy(-1, true, "rth", 1330);
		Check(clChoice.Resolved && clChoice.Hhmm == 1325 && clChoice.Source == "rth", "SR-7: a CL row close (13:30 Central, from RthRows) resolves only after data is ready, as rth");
		ExitSession.FlatByChoice pitKind = ExitSession.ChooseFlatBy(-1, true, "pit", 1330);
		Check(pitKind.Resolved && pitKind.Hhmm == 1555 && pitKind.Source == "fallback", "SR-7: there is no separate pit kind; the pit hours are RthRows rows");
		ExitSession.FlatByChoice forced = ExitSession.ChooseFlatBy(1555, true, "rth", 1500);
		Check(forced.Resolved && forced.Hhmm == 1555 && forced.Source == "explicit", "an explicit clock is kept once data is ready");
		ExitSession.FlatByChoice none = ExitSession.ChooseFlatBy(-1, true, "", 0);
		Check(none.Resolved && none.Hhmm == 1555 && none.Source == "fallback", "the 15:55 fallback is only after data is ready and no regular session exists");
	}

	// Owner 2026-12-06 (t603u): rate-limit the GX FLATBY resolved(...) Info line. _GX_00_TestHost calls
	// gxConfigure on every new entry, which clears m_gxFlatResolved and would otherwise re-log ~once per trade.
	static void FlatByResolvedLogRateLimit()
	{
		var log = new ExitSession.FlatByResolvedLog();
		Check(log.ShouldLog(1455, "Central Standard Time", "rth"), "the first resolution of a run is logged");
		Check(!log.ShouldLog(1455, "Central Standard Time", "rth"), "the same clock, zone and source are not logged again");
		Check(!log.ShouldLog(1455, "Central Standard Time", "rth"), "a third identical resolve (gxConfigure on every entry) still does not log");
		Check(log.ShouldLog(1555, "Central Standard Time", "rth"), "a changed clock is logged again");
		Check(!log.ShouldLog(1555, "Central Standard Time", "rth"), "the new clock is not repeated");
		Check(log.ShouldLog(1555, "Eastern Standard Time", "rth"), "a changed zone is logged again");
		Check(log.ShouldLog(1555, "Eastern Standard Time", "explicit"), "a changed source is logged again");
		Check(!log.ShouldLog(1555, "Eastern Standard Time", "explicit"), "the new source is not repeated");
		Check(log.ShouldLog(1210, "Central Standard Time", "rth"), "a date-aware cutoff change (different resolved clock) is logged again");
		log = default(ExitSession.FlatByResolvedLog);
		Check(log.ShouldLog(1455, "Central Standard Time", "rth"), "a new run logs the first resolution again");
		var unknown = new ExitSession.FlatByResolvedLog();
		Check(unknown.ShouldLog(1455, "?", "rth"), "an unresolved zone still logs the first time");
		Check(!unknown.ShouldLog(1455, "?", "rth"), "an unresolved zone is not repeated");
		Check(unknown.ShouldLog(1455, "Central Standard Time", "rth"), "a zone appearing after unknown is a change");
		string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
		string src = File.ReadAllText(Path.Combine(root, "_CustomSignal.Strategy.CS"));
		string configure = MethodBody(src, "protected void gxConfigure(ExitConfig cfg)");
		string resolve = MethodBody(src, "protected void gxResolveFlatBy(ExitConfig cfg, int requested)");
		string reset = MethodBody(src, "private void gxResetRun()");
		Check(resolve.IndexOf("m_gxFlatLog.ShouldLog(choice.Hhmm, tz, choice.Source)", StringComparison.Ordinal) >= 0
			&& resolve.IndexOf("GX FLATBY resolved(", StringComparison.Ordinal) >= 0
			&& resolve.IndexOf("source(\" + choice.Source + \")", StringComparison.Ordinal) >= 0, "gxResolveFlatBy keeps the resolved line text and rate-limits it");
		Check(configure.IndexOf("m_gxFlatResolved = false", StringComparison.Ordinal) >= 0
			&& configure.IndexOf("m_gxFlatLog", StringComparison.Ordinal) < 0, "gxConfigure re-resolves but does not clear the rate-limit state");
		Check(reset.IndexOf("m_gxFlatLog = default(ExitSession.FlatByResolvedLog)", StringComparison.Ordinal) >= 0, "gxResetRun (from StartCalc) clears the rate-limit state for a new run");
	}

	// Owner 2026-11-22 "Yes, fix GX for early closes". The fake calendars carry the real exchange-zone ends that
	// InstrumentFlatCalendar returns (InstrumentTests pins those): CME equity in Central, NYSE in Eastern.
	static ExitSession.FlatDay CmeEquityCt(DateTime d)
	{
		if (d == new DateTime(2023, 4, 7)) return new ExitSession.FlatDay { EndHhmm = 815, Reason = "Good Friday (abbreviated), session ends 08:15 CT" };
		if (d == new DateTime(2024, 1, 15)) return new ExitSession.FlatDay { EndHhmm = 1200, Reason = "Martin Luther King Jr. Day, session ends 12:00 CT" };
		if (d == new DateTime(2024, 11, 28)) return new ExitSession.FlatDay { EndHhmm = 1200, Reason = "Thanksgiving, session ends 12:00 CT" };
		if (d == new DateTime(2024, 11, 29)) return new ExitSession.FlatDay { EndHhmm = 1215, Reason = "Day after Thanksgiving, session ends 12:15 CT" };
		if (d == new DateTime(2024, 3, 29)) return new ExitSession.FlatDay { Closed = true, EndHhmm = -1, Reason = "Good Friday" };
		return ExitSession.FlatDay.Regular;
	}

	static ExitSession.FlatDay NyseEt(DateTime d)
	{
		if (d == new DateTime(2024, 11, 28) || d == new DateTime(2024, 7, 4)) return new ExitSession.FlatDay { Closed = true, EndHhmm = -1, Reason = "NYSE holiday" };
		if (d == new DateTime(2024, 11, 29)) return new ExitSession.FlatDay { EndHhmm = 1300, Reason = "Day after Thanksgiving, session ends 13:00 ET" };
		if (d == new DateTime(2024, 7, 3)) return new ExitSession.FlatDay { EndHhmm = 1300, Reason = "Independence Day eve, session ends 13:00 ET" };
		return ExitSession.FlatDay.Regular;
	}

	static ExitSession CalEng(int flatBy, Func<DateTime, ExitSession.FlatDay> cal)
	{
		var e = Eng(c => c.FlatByHHMM = flatBy);
		e.FlatCalendar = cal;
		return e;
	}

	// Coder 2026-11-22 (Analyst Set3: GX-00 fills stamped 14:55:00 CT and 12:10 CT on 2024-11-29): an entry sent at a bar close fills
	// on the next bar, stamped with its close, so the send bar is blocked when the NEXT bar is at or after the cutoff.
	static void EntryCutoffNextBar()
	{
		Func<DateTime, ExitSession.FlatDay> cme = CmeEquityCt;
		TimeSpan m1 = TimeSpan.FromMinutes(1);
		DateTime reg = ExitSession.CutoffFor(new DateTime(2024, 11, 27), 1455, cme(new DateTime(2024, 11, 27))).At;
		Check(reg == new DateTime(2024, 11, 27, 14, 55, 0), "regular day cutoff 14:55 CT");
		Check(!ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 53, 0), m1, reg), "14:53 bar may send: it fills on the 14:54 bar");
		Check(ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 54, 0), m1, reg), "14:54 bar is blocked: it would fill on the 14:55 cutoff bar");
		Check(ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 55, 0), m1, reg), "the cutoff bar itself is blocked");
		DateTime early = ExitSession.CutoffFor(new DateTime(2024, 11, 29), 1455, cme(new DateTime(2024, 11, 29))).At;
		Check(early == new DateTime(2024, 11, 29, 12, 10, 0), "day after Thanksgiving: 12:15 CT close, cutoff 12:10 CT");
		Check(!ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 12, 8, 0), m1, early), "12:08 bar may send (fill 12:09)");
		Check(ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 12, 9, 0), m1, early), "12:09 bar is blocked: its fill would be stamped 12:10");
		Check(ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 55, 0), TimeSpan.Zero, reg) && !ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 54, 0), TimeSpan.Zero, reg), "zero interval (non-time bars) falls back to barClose >= cutoff");
		Check(ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 50, 0), TimeSpan.FromMinutes(5), reg) && !ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 45, 0), TimeSpan.FromMinutes(5), reg), "5-minute bars: the 14:50 bar is blocked, 14:45 may send");
	}

	// D-10 follow-up (Analyst native check, 10-min POC pullback): the exit order goes at a bar's close and fills on the next bar's open, so the flat-by
	// exit belongs on the last bar that closes at or before the cutoff, not on the first bar that closes after it.
	static void FlatByLastBarBeforeCutoff()
	{
		foreach (bool lng in new[] { true, false })
		{
			string side = lng ? "L" : "S";
			Func<int, int, DateTime, string> at = (barMinutes, flatBy, t) =>
			{
				var e = Eng(c => c.FlatByHHMM = flatBy);
				var p = new ExitPosition();
				e.Open(p, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
				var b = Quiet(lng, t);
				b.BarMinutes = barMinutes;
				return e.Manage(p, b).Reason;
			};
			DateTime d = new DateTime(2024, 6, 3);
			// 10-min bars close at :x0 (RTH 08:30 CT start): the 14:55 cutoff is inside the 14:50-15:00 bar, so 14:50 is the last bar that can flatten
			Check(at(10, 1455, d.AddHours(14).AddMinutes(40)) == null, side + " 10-min: the 14:40 bar holds");
			Check(at(10, 1455, d.AddHours(14).AddMinutes(50)) == "FLATBY", side + " 10-min: the 14:50 bar flattens (the 15:00 bar would send the order after the close)");
			Check(at(10, 1450, d.AddHours(14).AddMinutes(40)) == null && at(10, 1450, d.AddHours(14).AddMinutes(50)) == "FLATBY", side + " 10-min: a cutoff on a bar close fires on that bar, not the one before");
			// bars that end exactly on the cutoff behave as before
			Check(at(5, 1455, d.AddHours(14).AddMinutes(50)) == null && at(5, 1455, d.AddHours(14).AddMinutes(55)) == "FLATBY", side + " 5-min: 14:50 holds, 14:55 flattens");
			Check(at(1, 1455, d.AddHours(14).AddMinutes(54)) == null && at(1, 1455, d.AddHours(14).AddMinutes(55)) == "FLATBY", side + " 1-min: 14:54 holds, 14:55 flattens");
			Check(at(15, 1455, d.AddHours(14).AddMinutes(30)) == null && at(15, 1455, d.AddHours(14).AddMinutes(45)) == "FLATBY", side + " 15-min: 14:30 holds, 14:45 flattens");
			Check(at(0, 1455, d.AddHours(14).AddMinutes(50)) == null && at(0, 1455, d.AddHours(14).AddMinutes(55)) == "FLATBY", side + " non-time bars (BarMinutes 0): no look-ahead");
			// early close (cutoff 13:10 = close 13:15 - 5): the same rule
			var ee = Eng(c => c.FlatByHHMM = 1455);
			var pe = new ExitPosition();
			ee.Open(pe, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			var eb = Quiet(lng, d.AddHours(13)); eb.EarlyClose = true; eb.RthCloseHHMM = 1315; eb.BarMinutes = 10;
			Check(ee.Manage(pe, eb).Reason == null, side + " early close, 10-min: the 13:00 bar holds (the next bar ends exactly at the cutoff)");
			eb.BarMinutes = 15;
			Check(ee.Manage(pe, eb).Reason == "FLATBY", side + " early close, 15-min: the 13:00 bar is the last before the 13:10 cutoff");
		}
	}

	// D-10 follow-up (2024-09-06 PPBLE): EXIT CLOSE said TARGET with R=-1.00 while the journal (from the order name) said STOP
	static void ReconcileCloseReason()
	{
		Check(ExitSession.ReconcileFillReason("TARGET", "PPBLELS") == "STOP" && ExitSession.ReconcileFillReason("TARGET", "PPBSESS") == "STOP", "a stale TARGET decision does not hide the stop fill (LS / SS)");
		Check(ExitSession.ReconcileFillReason("T1", "PPBLELS") == "STOP" && ExitSession.ReconcileFillReason("TARGET", "Stop Loss") == "STOP" && ExitSession.ReconcileFillReason("FLATBY", "PPBLELF") == "STOP", "T1 / TARGET / FLATBY decisions give way to a stop fill (LS, Stop Loss, LF)");
		Check(ExitSession.ReconcileFillReason("STOP", "PPBLELT") == "TARGET" && ExitSession.ReconcileFillReason("TARGET", "PPBLELT1") == "T1", "a limit fill names the limit that filled");
		Check(ExitSession.ReconcileFillReason("STOP", "PPBLELS") == "STOP" && ExitSession.ReconcileFillReason("TRAIL-THROUGH", "PPBLELS") == "TRAIL-THROUGH" && ExitSession.ReconcileFillReason("TARGET", "PPBLELT") == "TARGET", "a decision that matches the fill is kept (TRAIL-THROUGH fills on the working stop)");
		Check(ExitSession.ReconcileFillReason("FLATBY", "PPBLELX") == "FLATBY" && ExitSession.ReconcileFillReason("TARGET", "") == "TARGET" && ExitSession.ReconcileFillReason("NEWS", "PPBLESX") == "NEWS", "market exits and unknown names keep the decided reason");
		Check(ExitSession.ReconcileFillReason("", "PPBLELT1") == "T1" && ExitSession.ReconcileFillReason("", "PPBLELX") == null && ExitSession.ReconcileFillReason(null, "") == null, "no decision: the order name decides (as UnloggedFillReason), market names log nothing");
	}

	static void FlatByEarlyClose()
	{
		Func<DateTime, ExitSession.FlatDay> cme = CmeEquityCt, nyse = NyseEt;
		// cutoff arithmetic
		var gf = ExitSession.FlatByCutoff(new DateTime(2023, 4, 6, 10, 0, 0), 1455, cme);
		Check(gf.At == new DateTime(2023, 4, 6, 14, 55, 0) && gf.EarlyReason == null, "the Thursday before Good Friday 2023 keeps 14:55 CT");
		gf = ExitSession.FlatByCutoff(new DateTime(2023, 4, 6, 15, 0, 0), 1455, cme);
		Check(gf.At == new DateTime(2023, 4, 7, 8, 10, 0) && gf.EarlyReason.StartsWith("Good Friday"), "an entry after Thursday's cutoff is due 08:10 CT on Good Friday 2023");
		gf = ExitSession.FlatByCutoff(new DateTime(2023, 4, 6, 17, 30, 0), 1455, cme);
		Check(gf.At == new DateTime(2023, 4, 7, 8, 10, 0), "a Thursday-evening Globex entry is due 08:10 CT on Good Friday 2023");
		var mlk = ExitSession.FlatByCutoff(new DateTime(2024, 1, 12, 15, 0, 0), 1455, cme);
		Check(mlk.At == new DateTime(2024, 1, 15, 11, 55, 0) && mlk.EarlyReason.StartsWith("Martin Luther King"), "a Friday after-cutoff entry is due 11:55 CT on MLK 2024 (12:00 CT halt), not on the weekend");
		var mlkEve = ExitSession.FlatByCutoff(new DateTime(2024, 1, 14, 17, 0, 0), 1455, cme);
		Check(mlkEve.At == new DateTime(2024, 1, 15, 11, 55, 0), "a Sunday-evening entry is due 11:55 CT on MLK 2024");
		var mlkLate = ExitSession.FlatByCutoff(new DateTime(2024, 1, 15, 11, 55, 0), 1455, cme);
		Check(mlkLate.At == new DateTime(2024, 1, 16, 14, 55, 0) && mlkLate.EarlyReason == null, "an entry at the MLK cutoff waits for Tuesday 14:55 CT");
		var tg = ExitSession.FlatByCutoff(new DateTime(2024, 11, 27, 15, 0, 0), 1455, cme);
		Check(tg.At == new DateTime(2024, 11, 28, 11, 55, 0), "a Wednesday after-cutoff entry is due 11:55 CT on Thanksgiving 2024 (12:00 CT halt)");
		var tg1 = ExitSession.FlatByCutoff(new DateTime(2024, 11, 29, 9, 0, 0), 1455, cme);
		Check(tg1.At == new DateTime(2024, 11, 29, 12, 10, 0) && tg1.EarlyReason.StartsWith("Day after Thanksgiving"), "ES on the day after Thanksgiving 2024 is due 12:10 CT");
		var reg = ExitSession.FlatByCutoff(new DateTime(2024, 6, 3, 10, 0, 0), 1455, cme);
		Check(reg.At == new DateTime(2024, 6, 3, 14, 55, 0) && reg.EarlyReason == null && reg.At == ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 10, 0, 0), 1455), "a regular day is unchanged");
		var regLate = ExitSession.FlatByCutoff(new DateTime(2024, 6, 3, 15, 0, 0), 1455, cme);
		Check(regLate.At == new DateTime(2024, 6, 4, 14, 55, 0) && regLate.At == ExitSession.FlatByDeadline(new DateTime(2024, 6, 3, 15, 0, 0), 1455), "a regular weekday after-cutoff entry is unchanged");
		var closed = ExitSession.FlatByCutoff(new DateTime(2024, 3, 28, 15, 0, 0), 1455, cme);
		Check(closed.At == new DateTime(2024, 4, 1, 14, 55, 0), "a full Good Friday close (2024) is skipped: Thursday after-cutoff entry is due Monday 14:55 CT");
		Check(ExitSession.FlatByCutoff(new DateTime(2024, 6, 3, 10, 0, 0), 1455, null).At == new DateTime(2024, 6, 3, 14, 55, 0), "no calendar is the old one-clock deadline");
		// explicit override: the earlier time wins
		Check(ExitSession.FlatByCutoff(new DateTime(2024, 11, 29, 9, 0, 0), 1000, cme).At == new DateTime(2024, 11, 29, 10, 0, 0), "an explicit FlatByHHMM 10:00 before the early close is kept");
		var ovr = ExitSession.FlatByCutoff(new DateTime(2024, 11, 29, 9, 0, 0), 1400, cme);
		Check(ovr.At == new DateTime(2024, 11, 29, 12, 10, 0) && ovr.EarlyReason != null, "an explicit FlatByHHMM 14:00 after the early close gives way to 12:10 CT");
		// stocks: NYSE half day in Eastern
		var spy = ExitSession.FlatByCutoff(new DateTime(2024, 11, 29, 10, 0, 0), 1555, nyse);
		Check(spy.At == new DateTime(2024, 11, 29, 12, 55, 0) && spy.EarlyReason.StartsWith("Day after Thanksgiving"), "a stock on the day after Thanksgiving 2024 is due 12:55 ET");
		var spyTg = ExitSession.FlatByCutoff(new DateTime(2024, 11, 27, 15, 56, 0), 1555, nyse);
		Check(spyTg.At == new DateTime(2024, 11, 29, 12, 55, 0), "a stock entry after Wednesday's cutoff skips Thanksgiving and is due 12:55 ET Friday");
		var spyLate = ExitSession.FlatByCutoff(new DateTime(2024, 11, 29, 12, 58, 0), 1555, nyse);
		Check(spyLate.At == new DateTime(2024, 12, 2, 15, 55, 0) && spyLate.EarlyReason == null, "a stock entry after the half-day cutoff is held to Monday 15:55 ET");
		var j3 = ExitSession.FlatByCutoff(new DateTime(2024, 7, 3, 13, 30, 0), 1555, nyse);
		Check(j3.At == new DateTime(2024, 7, 5, 15, 55, 0), "a stock entry after the Jul 3 2024 half day skips Jul 4 and is due Friday 15:55 ET");

		foreach (bool lng in new[] { true, false })
		{
			string side = lng ? "L" : "S";
			// Good Friday 2023 ES: held from Thursday evening, flattened at 08:10 CT, not carried over the weekend.
			var e = CalEng(1455, cme);
			var p = new ExitPosition();
			e.Open(p, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2023, 4, 6, 15, 30, 0), 0);
			Check(e.Manage(p, Quiet(lng, new DateTime(2023, 4, 6, 18, 0, 0))).Reason == null, side + " Good Friday: Thursday evening holds");
			Check(e.Manage(p, Quiet(lng, new DateTime(2023, 4, 7, 8, 9, 0))).Reason == null, side + " Good Friday: 08:09 CT holds");
			ExitDecision d = e.Manage(p, Quiet(lng, new DateTime(2023, 4, 7, 8, 10, 0)));
			Check(d.Reason == "FLATBY" && p.FlatNote != null && p.FlatNote.StartsWith("Good Friday"), side + " Good Friday: 08:10 CT is FLATBY with the early-close note");
			string line = e.CloseLine(p, "FLATBY", 5000, 50, 0, "bar");
			Check(line.StartsWith("EXIT CLOSE ") && line.EndsWith(" - flat-by early close: Good Friday (abbreviated), session ends 08:15 CT"), side + " EXIT CLOSE names the early close");
			// The session's last bar is before the cutoff: the first bar at or after it (Sunday's open) exits.
			var e2 = CalEng(1455, cme);
			var p2 = new ExitPosition();
			e2.Open(p2, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2023, 4, 6, 15, 30, 0), 0);
			Check(e2.Manage(p2, Quiet(lng, new DateTime(2023, 4, 7, 8, 0, 0))).Reason == null, side + " Good Friday 30-min: the 08:00 bar is before the cutoff");
			Check(e2.Manage(p2, Quiet(lng, new DateTime(2023, 4, 9, 17, 30, 0))).Reason == "FLATBY", side + " Good Friday 30-min: the next bar at or after the cutoff exits");
			// MLK 2024 holiday halt.
			var e3 = CalEng(1455, cme);
			var p3 = new ExitPosition();
			e3.Open(p3, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 1, 14, 17, 5, 0), 0);
			Check(e3.Manage(p3, Quiet(lng, new DateTime(2024, 1, 15, 11, 54, 0))).Reason == null, side + " MLK: 11:54 CT holds");
			Check(e3.Manage(p3, Quiet(lng, new DateTime(2024, 1, 15, 11, 55, 0))).Reason == "FLATBY" && p3.FlatNote.StartsWith("Martin Luther King"), side + " MLK: 11:55 CT is FLATBY");
			// Day after Thanksgiving 2024 ES.
			var e4 = CalEng(1455, cme);
			var p4 = new ExitPosition();
			e4.Open(p4, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 11, 29, 9, 0, 0), 0);
			Check(e4.Manage(p4, Quiet(lng, new DateTime(2024, 11, 29, 12, 9, 0))).Reason == null, side + " TG+1 ES: 12:09 CT holds");
			Check(e4.Manage(p4, Quiet(lng, new DateTime(2024, 11, 29, 12, 10, 0))).Reason == "FLATBY", side + " TG+1 ES: 12:10 CT is FLATBY");
			// A regular day is unchanged and carries no note.
			var e5 = CalEng(1455, cme);
			var p5 = new ExitPosition();
			e5.Open(p5, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(e5.Manage(p5, Quiet(lng, new DateTime(2024, 6, 3, 14, 54, 0))).Reason == null, side + " regular: 14:54 CT holds");
			Check(e5.Manage(p5, Quiet(lng, new DateTime(2024, 6, 3, 14, 55, 0))).Reason == "FLATBY" && p5.FlatNote == null, side + " regular: 14:55 CT is FLATBY without a note");
			Check(e5.CloseLine(p5, "FLATBY", 5000, 50, 0, "bar").IndexOf("early close", StringComparison.Ordinal) < 0, side + " regular EXIT CLOSE has no early-close text");
			// Stock early close (SPY 2024-11-29).
			var e6 = CalEng(1555, nyse);
			var p6 = new ExitPosition();
			e6.Open(p6, lng, 5000, 5000, lng ? 4900 : 5100, 10, 0.01, 1, 100000, "LE", new DateTime(2024, 11, 29, 9, 45, 0), 0);
			Check(e6.Manage(p6, Quiet(lng, new DateTime(2024, 11, 29, 12, 54, 0))).Reason == null, side + " SPY TG+1: 12:54 ET holds");
			Check(e6.Manage(p6, Quiet(lng, new DateTime(2024, 11, 29, 12, 55, 0))).Reason == "FLATBY" && p6.FlatNote.StartsWith("Day after Thanksgiving"), side + " SPY TG+1: 12:55 ET is FLATBY");
			// After-cutoff entry on an early day stays open to the next session's cutoff.
			var e7 = CalEng(1555, nyse);
			var p7 = new ExitPosition();
			e7.Open(p7, lng, 5000, 5000, lng ? 4900 : 5100, 10, 0.01, 1, 100000, "LE", new DateTime(2024, 11, 29, 12, 58, 0), 0);
			Check(e7.Manage(p7, Quiet(lng, new DateTime(2024, 11, 29, 12, 59, 0))).Reason == null, side + " after-cutoff entry on the half day is held");
			Check(e7.Manage(p7, Quiet(lng, new DateTime(2024, 12, 2, 9, 31, 0))).Reason == null, side + " ... through Monday's open");
			Check(e7.Manage(p7, Quiet(lng, new DateTime(2024, 12, 2, 15, 55, 0))).Reason == "FLATBY" && p7.FlatNote == null, side + " ... to Monday 15:55 ET");
			// A new position on the same ExitPosition clears the note.
			e.Open(p, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(p.FlatNote == null, side + " Open clears the flat-by note");
		}
		// Daily bars stay unchanged on an early day.
		var daily = Mkt();
		daily.BarKind = EGxBarKind.Day; daily.DailyOrLonger = true; daily.ResolutionLabel = "1 day"; daily.BarMinutes = 1440;
		var ed = Eng(c => c.FlatByHHMM = 1455, daily);
		ed.FlatCalendar = cme;
		var pd = new ExitPosition();
		ed.Open(pd, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2023, 4, 6, 15, 0, 0), 0);
		Check(ed.Manage(pd, Quiet(true, new DateTime(2023, 4, 7, 15, 0, 0))).Reason == null, "daily bars ignore the early close");
	}

	// Owner 2026-11-22 11:53 CT, about MaxHoldDays: "I mean hold till next session close". The Globex trading date opens at 17:00 CT.
	static DateTime GlobexCt(DateTime t) { return ExitSession.RolloverTradingDate(t, 1700); }

	static ExitSession HoldEng(int n, int flatBy, Func<DateTime, ExitSession.FlatDay> cal, Func<DateTime, DateTime> td, ExitMarket? mkt = null)
	{
		var e = Eng(c => { c.SessionExit = ESessionExit.HoldOvernight; c.MaxHoldDays = n; c.FlatByHHMM = flatBy; }, mkt);
		e.FlatCalendar = cal; e.TradingDate = td;
		return e;
	}

	static void MaxHoldSessions()
	{
		Func<DateTime, ExitSession.FlatDay> cme = CmeEquityCt, nyse = NyseEt;
		Func<DateTime, DateTime> gx = GlobexCt;
		// trading dates
		Check(GlobexCt(new DateTime(2024, 6, 3, 10, 0, 0)) == new DateTime(2024, 6, 3), "an RTH bar is its own trading date");
		Check(GlobexCt(new DateTime(2024, 6, 3, 16, 0, 0)) == new DateTime(2024, 6, 3), "the 16:00 CT close is still today's date");
		Check(GlobexCt(new DateTime(2024, 6, 3, 17, 1, 0)) == new DateTime(2024, 6, 4), "a 17:01 CT evening bar is the next trading date");
		Check(GlobexCt(new DateTime(2024, 6, 2, 17, 1, 0)) == new DateTime(2024, 6, 3) && GlobexCt(new DateTime(2024, 6, 7, 17, 30, 0)) == new DateTime(2024, 6, 10), "Sunday evening is Monday; a Friday evening time rolls to Monday");
		Check(ExitSession.RolloverTradingDate(new DateTime(2024, 6, 3, 17, 30, 0), -1) == new DateTime(2024, 6, 3), "no rollover is the calendar date");
		// deadline arithmetic
		var h = ExitSession.HoldDeadline(new DateTime(2024, 6, 3, 10, 0, 0), 1, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 6, 4, 14, 55, 0) && h.EntrySession == new DateTime(2024, 6, 3), "ES N=1 Monday 10:00 closes Tuesday 14:55 CT");
		h = ExitSession.HoldDeadline(new DateTime(2024, 6, 3, 17, 30, 0), 1, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 6, 5, 14, 55, 0) && h.EntrySession == new DateTime(2024, 6, 4), "ES N=1 Monday-evening entry (Tuesday's session) closes Wednesday 14:55 CT, not Tuesday");
		Check(ExitSession.HoldDeadline(new DateTime(2024, 6, 3, 10, 0, 0), 1, 1455, cme, null).At == new DateTime(2024, 6, 4, 14, 55, 0), "no trading-date rule uses the calendar date");
		// weekend
		h = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 10, 0, 0), 1, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 6, 10, 14, 55, 0), "ES N=1 Friday entry closes Monday 14:55 CT");
		h = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 10, 0, 0), 3, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 6, 12, 14, 55, 0), "ES N=3 Friday entry closes Wednesday 14:55 CT");
		h = ExitSession.HoldDeadline(new DateTime(2024, 6, 9, 17, 5, 0), 1, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 6, 11, 14, 55, 0) && h.EntrySession == new DateTime(2024, 6, 10), "ES N=1 Sunday-evening entry (Monday's session) closes Tuesday 14:55 CT");
		// Good Friday 2023 (abbreviated, 08:15 CT) and Good Friday 2024 (closed)
		h = ExitSession.HoldDeadline(new DateTime(2023, 4, 6, 10, 0, 0), 1, 1455, cme, gx);
		Check(h.At == new DateTime(2023, 4, 7, 8, 10, 0) && h.EarlyReason.StartsWith("Good Friday"), "ES N=1 Thursday entry closes Good Friday 2023 08:10 CT");
		h = ExitSession.HoldDeadline(new DateTime(2023, 4, 6, 10, 0, 0), 3, 1455, cme, gx);
		Check(h.At == new DateTime(2023, 4, 11, 14, 55, 0), "ES N=3 Thursday entry counts Good Friday 2023 and closes Tuesday 14:55 CT");
		h = ExitSession.HoldDeadline(new DateTime(2024, 3, 28, 10, 0, 0), 1, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 4, 1, 14, 55, 0), "ES N=1 skips the closed Good Friday 2024: Monday 14:55 CT");
		h = ExitSession.HoldDeadline(new DateTime(2024, 3, 27, 10, 0, 0), 3, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 4, 2, 14, 55, 0), "ES N=3 Wednesday entry: Thu, Mon, Tue (Good Friday 2024 skipped)");
		// MLK 2024 (12:00 CT halt)
		h = ExitSession.HoldDeadline(new DateTime(2024, 1, 12, 10, 0, 0), 1, 1455, cme, gx);
		Check(h.At == new DateTime(2024, 1, 15, 11, 55, 0) && h.EarlyReason.StartsWith("Martin Luther King"), "ES N=1 Friday entry closes MLK 2024 11:55 CT");
		h = ExitSession.HoldDeadline(new DateTime(2024, 1, 11, 17, 30, 0), 3, 1455, cme, gx);
		Check(h.EntrySession == new DateTime(2024, 1, 12) && h.At == new DateTime(2024, 1, 17, 14, 55, 0), "ES N=3 Thursday-evening entry (Friday's session): MLK, Tue, Wed 14:55 CT");
		// SPY (no evening session, Eastern)
		h = ExitSession.HoldDeadline(new DateTime(2024, 11, 27, 10, 0, 0), 1, 1555, nyse, null);
		Check(h.At == new DateTime(2024, 11, 29, 12, 55, 0) && h.EarlyReason.StartsWith("Day after Thanksgiving"), "SPY N=1 Wednesday entry skips Thanksgiving and closes the half day 12:55 ET");
		h = ExitSession.HoldDeadline(new DateTime(2024, 11, 27, 10, 0, 0), 3, 1555, nyse, null);
		Check(h.At == new DateTime(2024, 12, 3, 15, 55, 0), "SPY N=3 Wednesday entry: Fri, Mon, Tue 15:55 ET");

		foreach (bool lng in new[] { true, false })
		{
			string side = lng ? "L" : "S";
			// ES N=1 across a weekend, through Manage: the overnight and Monday's midnight bars hold.
			var e = HoldEng(1, 1455, cme, gx);
			var p = new ExitPosition();
			e.Open(p, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 7, 10, 0, 0), 0);
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 7, 14, 55, 0))).Reason == null, side + " N=1 HoldOvernight does not flatten the entry day");
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 9, 17, 1, 0))).Reason == null, side + " N=1 Sunday evening holds");
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 10, 0, 1, 0))).Reason == null, side + " N=1 just after midnight holds (the old rule closed here)");
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 10, 14, 54, 0))).Reason == null, side + " N=1 Monday 14:54 CT holds");
			ExitDecision d = e.Manage(p, Quiet(lng, new DateTime(2024, 6, 10, 14, 55, 0)));
			Check(d.Reason == "TIME" && p.HoldNote != null, side + " N=1 Monday 14:55 CT is TIME");
			string line = e.CloseLine(p, "TIME", 5000, 50, 0, "bar");
			Check(line.EndsWith(" - max hold: 1 session after 2024-06-07, cutoff 2024-06-10 14:55"), side + " EXIT CLOSE names the hold: " + line.Substring(Math.Max(0, line.Length - 70)));
			// ES N=1 evening entry
			var ev = HoldEng(1, 1455, cme, gx);
			var pv = new ExitPosition();
			ev.Open(pv, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 17, 30, 0), 0);
			Check(ev.Manage(pv, Quiet(lng, new DateTime(2024, 6, 4, 14, 55, 0))).Reason == null, side + " N=1 evening entry holds through its own session's cutoff");
			Check(ev.Manage(pv, Quiet(lng, new DateTime(2024, 6, 5, 14, 55, 0))).Reason == "TIME", side + " N=1 evening entry closes the following date's cutoff");
			// ES N=3 across Good Friday 2023
			var g3 = HoldEng(3, 1455, cme, gx);
			var pg = new ExitPosition();
			g3.Open(pg, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2023, 4, 6, 10, 0, 0), 0);
			Check(g3.Manage(pg, Quiet(lng, new DateTime(2023, 4, 7, 8, 10, 0))).Reason == null, side + " N=3 holds through Good Friday's cutoff");
			Check(g3.Manage(pg, Quiet(lng, new DateTime(2023, 4, 11, 14, 54, 0))).Reason == null, side + " N=3 Tuesday 14:54 holds");
			Check(g3.Manage(pg, Quiet(lng, new DateTime(2023, 4, 11, 14, 55, 0))).Reason == "TIME", side + " N=3 Tuesday 14:55 CT is TIME");
			// ES N=1 into Good Friday 2023 / MLK 2024: the early cutoff, and the first bar at or after it
			var gf = HoldEng(1, 1455, cme, gx);
			var pf = new ExitPosition();
			gf.Open(pf, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2023, 4, 6, 10, 0, 0), 0);
			Check(gf.Manage(pf, Quiet(lng, new DateTime(2023, 4, 7, 8, 0, 0))).Reason == null, side + " N=1 Good Friday 08:00 holds");
			Check(gf.Manage(pf, Quiet(lng, new DateTime(2023, 4, 9, 17, 30, 0))).Reason == "TIME" && pf.HoldNote.Contains("Good Friday"), side + " N=1 Good Friday: the next bar after 08:10 CT exits");
			var ml = HoldEng(1, 1455, cme, gx);
			var pm = new ExitPosition();
			ml.Open(pm, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 1, 12, 10, 0, 0), 0);
			Check(ml.Manage(pm, Quiet(lng, new DateTime(2024, 1, 15, 11, 54, 0))).Reason == null && ml.Manage(pm, Quiet(lng, new DateTime(2024, 1, 15, 11, 55, 0))).Reason == "TIME", side + " N=1 MLK 2024 closes 11:55 CT");
			// SPY N=1
			var sp = HoldEng(1, 1555, nyse, null);
			var ps = new ExitPosition();
			sp.Open(ps, lng, 5000, 5000, lng ? 4900 : 5100, 10, 0.01, 1, 100000, "LE", new DateTime(2024, 6, 3, 15, 0, 0), 0);
			Check(sp.Manage(ps, Quiet(lng, new DateTime(2024, 6, 4, 9, 31, 0))).Reason == null, side + " SPY N=1 next open holds (the old rule closed here)");
			Check(sp.Manage(ps, Quiet(lng, new DateTime(2024, 6, 4, 15, 55, 0))).Reason == "TIME", side + " SPY N=1 closes the next session at 15:55 ET");
		}
		// Daily bars: N bars of the chart, the fill bar counted.
		var daily = Mkt();
		daily.BarKind = EGxBarKind.Day; daily.DailyOrLonger = true; daily.ResolutionLabel = "1 day"; daily.BarMinutes = 1440;
		var ed = HoldEng(3, 1455, cme, gx, daily);
		var pd = new ExitPosition();
		ed.Open(pd, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 6, 0, 0, 0), 0);
		Check(ed.Manage(pd, Quiet(true, new DateTime(2024, 6, 6, 0, 0, 0))).Reason == null && ed.Manage(pd, Quiet(true, new DateTime(2024, 6, 7, 0, 0, 0))).Reason == null, "daily N=3 holds bars 1 and 2");
		Check(ed.Manage(pd, Quiet(true, new DateTime(2024, 6, 10, 0, 0, 0))).Reason == "TIME" && pd.HoldNote == "3 bars", "daily N=3 exits on bar 3 across the weekend");
	}

	static void EmbeddedFillAnchorsStop()
	{
		var cfg = new ExitConfig { InitialStop = EInitialStop.AtrMultiple, StopAtrMult = 1.5, Id = "TH" };
		var m = Mkt(0.25, 20, 19, 2.0);
		double signal = 20000;
		double planned = _ExitEngine.InitialStop(EInitialStop.AtrMultiple, true, signal, m, cfg, true);
		double dist = Math.Abs(signal - planned);
		Check(Near(dist, 4.75), "the planned NQ distance is the 19-tick floor, wider than 1.5 x 8 ticks");
		Check(Near(dist * m.Bpv, 95), "the fill-bar stop amount is that distance times the point value");
		double fill = 20010;
		double live = ExitSession.HandoverStop(true, fill, dist, m.Tick);
		Check(Near(live, fill - dist) && Math.Abs(live - (signal - dist)) > 1, "a long fill that gaps up is stopped at the fill minus the distance");
		double splan = _ExitEngine.InitialStop(EInitialStop.AtrMultiple, false, signal, m, cfg, true);
		double sdist = Math.Abs(signal - splan);
		double sfill = 19990;
		double slive = ExitSession.HandoverStop(false, sfill, sdist, m.Tick);
		Check(Near(sdist, dist) && Near(slive, sfill + sdist) && Math.Abs(slive - (signal + sdist)) > 1, "a short fill that gaps down is stopped at the fill plus the distance");
	}

	static ExitBar Quiet(bool lng, DateTime t)
	{
		var b = Bar(lng, 5000.25, lng ? 4990 : 5010, 5000);
		b.High = lng ? 5000.25 : 5000;
		b.Low = lng ? 5000 : 4999.75;
		b.Close = 5000;
		b.TimeEt = t;
		b.MinutesToNews = double.NaN;
		return b;
	}

	static void Control()
	{
		Check(Map(1, EGxBarKind.Minute, false) == 30, "1 min => 30");
		Check(Map(5, EGxBarKind.Minute, false) == 12, "5 min => 12");
		Check(Map(15, EGxBarKind.Minute, false) == 8, "15 min => 8");
		Check(Map(60, EGxBarKind.Minute, false) == 6, "60 min => 6");
		var day = Mkt(); day.BarKind = EGxBarKind.Day; day.BarMinutes = 1440; day.DailyOrLonger = true;
		string tf; bool warn;
		Check(ExitSession.ControlBars(new ExitConfig(), day, out tf, out warn) == 5 && tf == "D1" && !warn, "daily => 5");
		Check(Map(2, EGxBarKind.Minute, false) == 30, "2 min => 30");
		Check(Map(10, EGxBarKind.Minute, false) == 12, "10 min => 12");
		Check(Map(30, EGxBarKind.Minute, false) == 8, "30 min => 8");
		Check(Map(240, EGxBarKind.Minute, false) == 6, "240 min => 6");
		var week = Mkt(); week.BarKind = EGxBarKind.Week; week.DailyOrLonger = true;
		Check(ExitSession.ControlBars(new ExitConfig(), week, out tf, out warn) == 5 && tf == "D1", "weekly => 5");
		var sec = Mkt(); sec.BarKind = EGxBarKind.Second; sec.ResolutionLabel = "10 sec";
		var tick = Mkt(); tick.BarKind = EGxBarKind.Tick; tick.ResolutionLabel = "100 tick";
		var range = Mkt(); range.BarKind = EGxBarKind.Range; range.ResolutionLabel = "4 range";
		var es = Eng(null, sec);
		Check(es.MappedBars == 30 && Has(es.Log, "Warning: CONTROL-BARS no listed timeframe at or below 10 sec: using ControlExitBarsM1"), "seconds => 30 + Warning");
		Check(Eng(null, tick).MappedBars == 30 && Eng(null, range).MappedBars == 30, "tick and range => 30");
		var over = new ExitConfig(); over.ControlExitBarsM5 = 20;
		var m5 = Mkt(); m5.BarMinutes = 5;
		Check(ExitSession.ControlBars(over, m5, out tf, out warn) == 20 && tf == "M5", "ControlExitBarsM5 override wins");
		var m10 = Mkt(); m10.BarMinutes = 10;
		Check(ExitSession.ControlBars(over, m10, out tf, out warn) == 20, "10 min uses the 5 min override");
		var zero = new ExitConfig(); zero.ControlExitBarsM1 = 0;
		var m1 = Mkt();
		Check(ExitSession.ControlBars(zero, m1, out tf, out warn) == 0, "0 turns that timeframe off");

		foreach (bool lng in new[] { true, false })
		{
			var e = Eng(c => { c.ExitControl = EExitControl.FixedBars; });
			e.MappedBars = 3;
			var p = new ExitPosition();
			e.Open(p, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			p.ControlN = 3;
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 3, 10, 1, 0))).Reason == null, (lng ? "L" : "S") + " FixedBars holds before N");
			Check(e.Manage(p, Quiet(lng, new DateTime(2024, 6, 3, 10, 2, 0))).Reason == null, (lng ? "L" : "S") + " FixedBars holds at N-1");
			var both = Quiet(lng, new DateTime(2024, 6, 3, 10, 3, 0));
			both.Low = lng ? 4800 : 4990;
			both.High = lng ? 5010 : 5200;
			Check(e.Manage(p, both).Reason == "STOP", (lng ? "L" : "S") + " disaster stop still beats FixedBars");

			var e2 = Eng(c => c.ExitControl = EExitControl.FixedBars);
			var p2 = new ExitPosition();
			e2.Open(p2, lng, 5000, 5000, lng ? 4900 : 5100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			p2.ControlN = 2;
			e2.Manage(p2, Quiet(lng, new DateTime(2024, 6, 3, 10, 1, 0)));
			Check(e2.Manage(p2, Quiet(lng, new DateTime(2024, 6, 3, 10, 2, 0))).Reason == "CONTROL", (lng ? "L" : "S") + " FixedBars exits after exactly N closed bars");
		}
		int a = ExitSession.RandomHold(12345, 12, 0);
		int b = ExitSession.RandomHold(12345, 12, 0);
		int other = ExitSession.RandomHold(12345, 12, 1);
		Check(a == b && a >= 1 && a <= 12, "RandomBars repeats for a seed");
		Check(a != other || ExitSession.RandomHold(12345, 12, 2) != a, "RandomBars moves with the trade index");
		var er = Eng(c => c.ExitControl = EExitControl.RandomBars);
		var pr = new ExitPosition();
		er.MappedBars = 12;
		er.Open(pr, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		var pr2 = new ExitPosition();
		er.Open(pr2, true, 5000, 5000, 4900, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		Check(pr.RandomHold == pr2.RandomHold && pr.RandomHold == a, "RandomBars on the engine matches the seed");
		Check(Has(er.Log, "CONTROL-BARS tf(1 min) mapped(M1) bars(30)"), "CONTROL-BARS line");
	}

	static int Map(int minutes, EGxBarKind kind, bool daily)
	{
		var m = Mkt(); m.BarMinutes = minutes; m.BarKind = kind; m.DailyOrLonger = daily;
		string tf; bool warn;
		return ExitSession.ControlBars(new ExitConfig(), m, out tf, out warn);
	}

	static void Idx()
	{
		Check((int)EInitialStop.EntryProvided == 0 && (int)EInitialStop.AtrMultiple == 1 && (int)EInitialStop.FixedTicks == 2 && (int)EInitialStop.SignalBarExtreme == 3 && (int)EInitialStop.SwingExtreme == 4 && (int)EInitialStop.Percent == 5, "EInitialStop order");
		Check((int)ETriggerUnit.RMultiple == 0 && (int)ETriggerUnit.PercentOfEntry == 1 && (int)ETriggerUnit.Ticks == 2 && (int)ETriggerUnit.Points == 3 && (int)ETriggerUnit.CurrencyPerContract == 4, "ETriggerUnit order");
		Check((int)EBreakEven.AfterT1 == 0 && (int)EBreakEven.AtTrigger == 1 && (int)EBreakEven.Off == 2, "EBreakEven order");
		Check((int)ETrailMode.Chandelier == 0 && (int)ETrailMode.Atr == 1 && (int)ETrailMode.BarExtreme == 2 && (int)ETrailMode.Ema == 3 && (int)ETrailMode.RollLevel == 4 && (int)ETrailMode.None == 5, "ETrailMode order");
		Check((int)ETrailStart.AfterT1 == 0 && (int)ETrailStart.AtTrigger == 1 && (int)ETrailStart.Immediately == 2, "ETrailStart order");

		var keep = Eng(c => c.T1Unit = ETriggerUnit.Ticks);
		Check(keep.Effective.T1Unit == ETriggerUnit.Ticks, "idx -1 keeps the enum");
		for (int i = 0; i < ExitEffective.InitialStops.Length; i++)
		{
			int n = i;
			var e = Eng(c => { c.Embedded = true; c.InitialStopIdx = n; c.StopTicks = 20; c.StopPct = 0.01; });
			Check(e.Effective.InitialStop == ExitEffective.InitialStops[n], "InitialStopIdx " + n);
		}
		for (int i = 0; i < ExitEffective.Units.Length; i++)
		{
			int n = i;
			var e = Eng(c => c.T1UnitIdx = n);
			Check(e.Effective.T1Unit == ExitEffective.Units[n], "T1UnitIdx " + n);
		}
		var lo = Eng(c => c.TrailModeIdx = -2);
		Check(lo.Effective.TrailMode == ETrailMode.Chandelier && Has(lo.Log, "Error: GX IDX-RANGE TrailModeIdx(-2) valid(-1..5) using TrailMode(Chandelier)"), "idx -2 uses the enum");
		var hi = Eng(c => c.BreakEvenIdx = 3);
		Check(hi.Effective.BreakEven == EBreakEven.AfterT1 && Has(hi.Log, "Error: GX IDX-RANGE BreakEvenIdx(3) valid(-1..2) using BreakEven(AfterT1)"), "idx N uses the enum");
		var badStop = Eng(c => c.InitialStopIdx = 0);
		Check(badStop.Effective.InitialStop == EInitialStop.AtrMultiple && Has(badStop.Log, "INITIAL-STOP invalid(EntryProvided"), "idx 0 EntryProvided in the wrapper falls back");

		string start = badStop.Log.First(s => s.Contains("GX START"));
		foreach (string name in new[] { "InitialStop", "T1Unit", "FinalTargetUnit", "BreakEven", "BreakEvenUnit", "TrailMode", "TrailStart", "TrailStartUnit" })
			Check(start.Contains(name + "(") && start.Contains(name + "Idx(") && start.Contains(name + "Eff("), "START prints " + name);
		Check(start.Contains("seed(12345)"), "START prints the seed");

		var swept = Eng(c => { c.T1Unit = ETriggerUnit.RMultiple; c.T1UnitIdx = 2; });
		var named = Eng(c => { c.T1Unit = ETriggerUnit.Ticks; c.T1UnitIdx = -1; });
		Check(swept.Effective.T1Unit == ETriggerUnit.Ticks && swept.Package == named.Package, "gxPackage matches a swept run and an enum-set run");
	}

	static void RAccount()
	{
		foreach (bool lng in new[] { true, false })
		{
			var e = Eng(c => c.AddStopMode = EAddStopMode.KeepCurrent);
			var p = new ExitPosition();
			double fill = 100, stop = lng ? 96 : 104;
			e.Open(p, lng, fill, fill, stop, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(Near(p.InitialRDollars, 400) && Near(p.InitialRPrice, 4), (lng ? "L" : "S") + " initial R from the widened stop");
			double mark = lng ? 104 : 96;
			Check(Near(e.R(p, mark, 50), 1) && Near(e.ROrig(p, lng ? 400 : 400), 1), (lng ? "L" : "S") + " R and Rorig at +1R");

			double close = lng ? 104 : 96;
			double add = lng ? 105 : 95;
			double extreme = lng ? 103 : 97;
			e.OnAdd(p, add, 1, extreme, close, 50, 0.25);
			Check(p.AddCount == 1 && Near(p.ClosedSegmentR, 1), (lng ? "L" : "S") + " first segment closes at +1R");
			Check(Near(p.Stop, stop), (lng ? "L" : "S") + " KeepCurrent leaves the stop");
			double oneR = Math.Abs(close - stop) * 50 * 3;
			Check(Near(p.SegmentOneR, oneR), (lng ? "L" : "S") + " AddMinR uses the current segment 1R");
			Check(Near(p.InitialRPrice, 4), (lng ? "L" : "S") + " triggers stay on the initial R");

			var raised = Eng();
			var pr = new ExitPosition();
			raised.Open(pr, lng, fill, fill, stop, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			raised.OnAdd(pr, add, 1, extreme, close, 50, 0.25);
			double want = lng ? 103 - 0.25 : 97 + 0.25;
			Check(Near(pr.Stop, want), (lng ? "L" : "S") + " RaiseToAddLow tightens to the add extreme ± 1 tick");
			Check(Near(pr.SegmentOneR, Math.Abs(close - want) * 50 * 3), (lng ? "L" : "S") + " new segment 1R at the raised stop");
			var loose = Eng();
			var pl = new ExitPosition();
			loose.Open(pl, lng, fill, fill, lng ? 102 : 98, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			loose.OnAdd(pl, add, 1, lng ? 90 : 110, close, 50, 0.25);
			Check(Near(pl.Stop, lng ? 102 : 98), (lng ? "L" : "S") + " an add does not loosen the stop");
		}
	}

	static void RiskFields()
	{
		foreach (bool lng in new[] { true, false })
		{
			var e = Eng();
			var p = new ExitPosition();
			e.Open(p, lng, 100, 100, lng ? 96 : 104, 2, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			var bar = Quiet(lng, new DateTime(2024, 6, 3, 10, 1, 0));
			bar.Low = lng ? 99 : 99;
			bar.High = lng ? 101 : 101;
			bar.Close = 100;
			e.Manage(p, bar);
			Check(Near(p.MaeTradeDollars, 100) && Near(p.MaeOpenDollars, 100), (lng ? "L" : "S") + " MAE 1 point on 2 contracts");
			e.ScaleOut(p, 1, lng ? 102 : 98, 50);
			var later = Quiet(lng, new DateTime(2024, 6, 3, 10, 2, 0));
			later.Low = lng ? 98 : 98;
			later.High = lng ? 102 : 102;
			later.Close = lng ? 99 : 101;
			e.Manage(p, later);
			Check(Near(p.MaeTradeDollars, 100), (lng ? "L" : "S") + " locked T1 profit offsets a later adverse mark");
			Check(p.MaeOpenDollars >= 100, (lng ? "L" : "S") + " open-only MAE ignores the partial");
			var exit = Quiet(lng, new DateTime(2024, 6, 3, 10, 3, 0));
			exit.IsExitBar = true;
			exit.ExitPrice = lng ? 99 : 101;
			exit.Low = lng ? 90 : 98;
			exit.High = lng ? 102 : 110;
			double before = p.MaeTradeDollars;
			e.MarkMae(p, lng ? 90 : 110, 50, true, exit.ExitPrice);
			Check(Near(p.MaeTradeDollars, before), (lng ? "L" : "S") + " exit bar is capped at the exit price");

			double plannedPct = ExitSession.PlannedRiskPct(p.InitialRDollars, p.EquityAtEntry);
			Check(Near(plannedPct, 0.4), (lng ? "L" : "S") + " plannedRiskPct 0.400");
			string line = e.CloseLine(p, "T1", lng ? 99 : 101, 50, 50, "bar");
			Check(line.Contains("plannedRiskPct=0.400") && line.Contains("plannedRiskPctPeak=0.400") && line.Contains("mae=$100.00") && line.Contains("maeScope=bar"), (lng ? "L" : "S") + " close line rounds at write time");
			Check(line.StartsWith("EXIT CLOSE "), "chart prefix");
		}
		var none = Eng();
		var pn = new ExitPosition();
		none.Open(pn, true, 100, 100, 100, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		pn.InitialRDollars = 0; pn.PeakRiskDollars = 0;
		string empty = none.CloseLine(pn, "STOP", 100, 50, 0, "bar");
		Check(empty.Contains("plannedRiskPct=") && empty.Contains("actualToPlanned=") && empty.Contains("riskFlag=NO-PLANNED-RISK"), "no planned risk leaves the percents empty");
		pn.EquityAtEntry = 0; pn.InitialRDollars = 100; pn.RiskFlag = "";
		string noEq = none.CloseLine(pn, "STOP", 100, 50, 10, "magnifier");
		Check(noEq.Contains("plannedRiskPct= plannedRiskPctPeak=") && noEq.Contains("realizedPnlPct=") && noEq.Contains("maeScope=magnifier"), "equity <= 0 leaves every percent empty");
		var pt = Eng(c => c.InPortfolio = true);
		var pp = new ExitPosition();
		pt.Open(pp, false, 100, 100, 104, 1, 0.25, 50, 50000, "SE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		Check(pt.CloseLine(pp, "STOP", 100, 50, -200, "bar").StartsWith("EXIT CLOSE "), "PT close line keeps the EXIT prefix");
	}

	static void OverBudget()
	{
		foreach (bool lng in new[] { true, false })
		{
			var e = Eng();
			var p = new ExitPosition();
			e.Open(p, lng, 100, 100, lng ? 96 : 104, 2, 0.25, 50, 10000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(p.RiskFlag == "OVER-BUDGET" && Has(e.Log, "EXIT Warning: GX RISK-OVER-BUDGET " + e.Config.Id + " side=" + (lng ? "long" : "short")), (lng ? "L" : "S") + " over-budget warning");
			int n = e.Log.Count(s => s.Contains("RISK-OVER-BUDGET"));
			e.WarnOverBudget(p, 50);
			Check(e.Log.Count(s => s.Contains("RISK-OVER-BUDGET")) == n, (lng ? "L" : "S") + " same fill time and order name is deduped");
			p.EntryOrder = "LE2";
			Check(e.WarnOverBudget(p, 50), (lng ? "L" : "S") + " a different order name warns again");
			var quiet = Eng();
			var ok = new ExitPosition();
			quiet.Open(ok, lng, 100, 100, lng ? 99 : 101, 1, 0.25, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			Check(ok.RiskFlag == "" && !Has(quiet.Log, "RISK-OVER-BUDGET"), (lng ? "L" : "S") + " inside the budget stays quiet and is still open");
			Check(ok.Open, (lng ? "L" : "S") + " over-budget rule does not close an in-budget trade");
		}
		var pt = Eng(c => c.InPortfolio = true);
		var p2 = new ExitPosition();
		pt.Open(p2, true, 100, 100, 96, 2, 0.25, 50, 10000, "LE", new DateTime(2024, 6, 3, 11, 0, 0), 0);
		Check(Has(pt.Log, "PORT Warning: GX RISK-OVER-BUDGET"), "PT prefix");
		Check(p2.Open, "the position is kept");
	}

	static void LogOnce()
	{
		var e = Eng();
		int emitted = 0;
		for (int i = 0; i < 4; i++)
		{
			var p = new ExitPosition();
			e.Open(p, true, 100, 100, 90, 2, 0.25, 50, 1000, "LE" + i.ToString(CultureInfo.InvariantCulture), new DateTime(2024, 6, 3, 10, i, 0), i);
			var lines = e.DrainLog();
			int warnings = 0;
			for (int k = 0; k < lines.Count; k++) if (lines[k].IndexOf("RISK-OVER-BUDGET", StringComparison.Ordinal) >= 0) warnings++;
			Check(warnings == 1 && e.Log.Count == 0, "trade " + i.ToString(CultureInfo.InvariantCulture) + " emits one over-budget line and the queue is empty");
			emitted += warnings;
		}
		Check(emitted == 4, "four trades emit four warnings, not a replay of the earlier ones");
	}

	static void ConsecutivePositions()
	{
		var e = Eng(c => { c.Embedded = true; c.FinalTargetValue = 2; c.Id = "TH"; });
		var start = e.DrainLog();
		int starts = 0;
		for (int s = 0; s < start.Count; s++) if (start[s].IndexOf("GX START", StringComparison.Ordinal) >= 0) starts++;
		Check(starts == 1, "one START for the run");
		DateTime[] fills = {
			new DateTime(2024, 11, 17, 18, 20, 0),
			new DateTime(2024, 11, 18, 10, 0, 0),
			new DateTime(2024, 11, 18, 14, 0, 0)
		};
		var gate = new ExitOpenGate();
		for (int i = 0; i < fills.Length; i++)
		{
			gate.OnFlat();
			Check(!gate.EngineOpen, "flat closes session " + i.ToString(CultureInfo.InvariantCulture));
			bool first = gate.BeginPosition(fills[i]);
			bool again = gate.BeginPosition(fills[i]);
			Check(first && !again, "position " + i.ToString(CultureInfo.InvariantCulture) + " opens once");
			var p = new ExitPosition();
			e.Open(p, true, 5000, 4990, 5000, 4990, 1, 0.25, 50, 10000, "THLE" + i.ToString(CultureInfo.InvariantCulture), fills[i], i);
			Check(!double.IsNaN(p.T1Level) && p.T1Level > 5000, "T1 placed on position " + i.ToString(CultureInfo.InvariantCulture));
			Check(!double.IsNaN(p.FinalLevel) && p.FinalLevel > p.T1Level, "target placed on position " + i.ToString(CultureInfo.InvariantCulture));
			var lines = e.DrainLog();
			int warnings = 0;
			for (int k = 0; k < lines.Count; k++) if (lines[k].IndexOf("RISK-OVER-BUDGET", StringComparison.Ordinal) >= 0) warnings++;
			Check(warnings == 1 && e.Log.Count == 0, "position " + i.ToString(CultureInfo.InvariantCulture) + " emits one over-budget line");
			Check(!gate.BeginPosition(fills[i]), "a later bar of position " + i.ToString(CultureInfo.InvariantCulture) + " does not open");
			if (fills[i].Hour < 15)
			{
				var d = e.Manage(p, Quiet(true, fills[i].AddMinutes(1)));
				Check(d.Reason == null && d.SendT1 && d.T1Qty > 0, "daytime position " + i.ToString(CultureInfo.InvariantCulture) + " keeps T1 working");
			}
			p.Open = false;
		}
		var stale = new ExitOpenGate();
		Check(stale.BeginPosition(fills[0]) && !stale.BeginPosition(fills[0]), "same entry time stays on the first session");
		Check(stale.BeginPosition(fills[1]), "a new entry time opens even when flat was not observed");
	}

	static void FillBarT1Resumes()
	{
		var e = Eng(c => { c.Embedded = true; c.Id = "TH"; c.SingleLotMode = ESingleLotMode.ExitAtT1; });
		var gate = new ExitOpenGate();
		int opens = 0, journals = 0;
		for (int trade = 0; trade < 3; trade++)
		{
			DateTime entry = new DateTime(2024, 11, 18, 3, trade, 0);
			gate.OnFlat();
			bool lng = trade != 0;
			Check(gate.BeginPosition(entry), "trade " + trade.ToString(CultureInfo.InvariantCulture) + " opens");
			opens++;
			var p = new ExitPosition();
			double fill = 5000;
			double stop = lng ? 4990 : 5010;
			e.Open(p, lng, fill, stop, fill, stop, 1, 0.25, 50, 100000, lng ? "THLE" : "THSE", entry, trade);
			Check(p.T1Qty == 1 && !double.IsNaN(p.T1Level), "1-lot ExitAtT1 places T1 on trade " + trade.ToString(CultureInfo.InvariantCulture));
			var bar = Quiet(lng, entry);
			if (lng) { bar.High = p.T1Level + 0.25; bar.Low = fill + 0.25; bar.Close = fill + 0.25; }
			else { bar.Low = p.T1Level - 0.25; bar.High = fill - 0.25; bar.Close = fill - 0.25; }
			var d = e.Manage(p, bar);
			Check(d.Reason == "T1" && !p.Open, "trade " + trade.ToString(CultureInfo.InvariantCulture) + " hits T1 on its fill bar");
			ExitOrder sent = ExitSession.OrderFor(d.Reason, p.GapThroughStop, p, 1);
			Check(sent.Kind == "t1" && sent.Qty == 1 && Near(sent.Price, p.T1Level), "the T1 limit is sent on the fill bar");
			Check(!gate.BeginPosition(entry), "the same position does not open again");
			ExitOrder again = ExitSession.OrderFor(d.Reason, p.GapThroughStop, p, 1);
			Check(again.Kind == "t1" && again.Qty == 1, "the T1 limit is resent while MC is still in the position");
			journals++;
		}
		Check(opens == 3 && journals == 3, "each fill-bar T1 is followed by further positions that trade and journal");
		var held = new ExitPosition { Stop = 4990, T1Level = 5010, T1Qty = 1, FinalLevel = 5020 };
		Check(ExitSession.OrderFor("FLATBY", false, held, 1).Kind == "market", "FLATBY stays a market exit");
		Check(ExitSession.OrderFor("STOP", false, held, 1).Kind == "stop", "STOP stays the stop order");
		Check(ExitSession.OrderFor("TARGET", false, held, 1).Kind == "target", "TARGET stays the final limit");
		Check(ExitSession.OrderFor("T1", true, held, 1).Kind == "market", "a gap through the stop is a market exit");
	}

	static void WrapperProtectedT1()
	{
		var pos = new ExitPosition { Stop = 5010, T1Level = 4990, T1Qty = 1, Open = true };
		var w = new WrapperRun();
		var flat = w.OnBar(0, true);
		Check(flat.Disaster && !flat.WorkingStop && !flat.RestingT1, "flat bar with protection is the disaster stop only");
		var fill = w.OnBar(-1, true);
		Check(fill.OpenTrade && fill.SkipFillBarStop && !fill.WorkingStop && fill.RestingT1, "protected fill bar rests T1 and does not send the explicit stop");
		Check(WrapperRun.ExitToSend(fill, "STOP", false, pos, 1) == "", "fill-bar stop is left to the disaster stop");
		Check(WrapperRun.ExitToSend(fill, "T1", false, pos, 1) == "t1", "a T1 decided on the fill bar still sends the limit");
		var next = w.OnBar(-1, true);
		Check(!next.OpenTrade && next.Reopen && next.WorkingStop && !next.SkipFillBarStop, "the bar after the fill keeps managing");
		Check(WrapperRun.ExitToSend(next, "T1", false, pos, 1) == "t1", "T1 on the next bar sends the limit");
		Check(WrapperRun.ExitToSend(next, null, false, pos, 1) == "stop+t1", "no new decision keeps the stop and the resting T1");
		var later = w.OnBar(-1, true);
		Check(WrapperRun.ExitToSend(later, "FLATBY", false, pos, 1) == "market", "flat-by replaces an unfilled T1");
		var done = w.OnBar(0, true);
		Check(done.Disaster && w.Journals == 1 && !w.InTrade, "flat journals the trade and arms the disaster stop");
		var again = w.OnBar(1, true);
		Check(again.OpenTrade && w.Opens == 2, "the next position opens");

		var off = new WrapperRun();
		Check(!off.OnBar(0, false).Disaster, "FillBarDisasterStop false sends no disaster stop");
		var offFill = off.OnBar(1, false);
		Check(WrapperRun.ExitToSend(offFill, "T1", false, pos, 1) == "t1", "fill-bar T1 with the disaster stop off");
		Check(WrapperRun.ExitToSend(off.OnBar(1, false), "T1", false, pos, 1) == "t1", "the limit is resent while MC is still in the position");
		off.OnBar(0, false);
		off.OnBar(-1, false);
		Check(off.Opens == 2 && off.Journals == 1, "a later position trades and journals");
	}

	static string HostTrades(GxRunMemory s, int bars)
	{
		int wait = s.Wait;
		bool next = s.NextLong;
		var sb = new StringBuilder();
		for (int bar = 0; bar < bars; bar++)
		{
			wait++;
			if (wait < 30) continue;
			wait = 0;
			sb.Append(next ? 'L' : 'S');
			next = !next;
		}
		return sb.ToString();
	}

	static void RecalcClearsGx()
	{
		var fresh = new GxRunMemory();
		string trades = HostTrades(fresh, 120);
		var again = new GxRunMemory();
		again.Used = again.PlacesT1 = again.PlanLive = again.JournalGx = true;
		again.PlanSource = "plan";
		again.ExitReason = "T1";
		again.Package = "906176546f6158f5";
		again.Equity = 13725;
		again.PlannedRisk = 162.50;
		again.Gate.BeginPosition(new DateTime(2024, 11, 18, 18, 20, 0));
		again.Wait = 12;
		again.NextLong = false;
		Check(HostTrades(again, 120) != trades, "leftover wait and side change the next run's entries");
		Check(again.JournalSource() == "plan" && again.JournalEquity() == "13725.00" && again.Package == "906176546f6158f5", "without a reset the journal keeps the embedded run");
		again.Reset();
		Check(HostTrades(again, 120) == trades, "after StartCalc the second run matches a fresh instance");
		Check(again.JournalSource() == "" && again.JournalReason("GXST1") == "" && again.JournalReason("GXLX") == "" && again.JournalEquity() == "" && again.JournalRisk() == "" && again.Package == "" && !again.Gate.EngineOpen, "the second run's GX journal fields are blank");
		var other = new GxRunMemory();
		Check(HostTrades(other, 120) == trades && other.JournalSource() == "", "a new instance matches the reset instance");
	}

	static void PtFillScalesT1()
	{
		var e = Eng(c => { c.Embedded = true; c.Id = "TH"; c.T1ScalePct = 0.5; c.SingleLotMode = ESingleLotMode.ExitAtT1; });
		var p = new ExitPosition();
		int planQty = 1;
		int filled = 100;
		e.Open(p, true, 5000, 4990, 5000, 4990, filled, 0.25, 50, 10000000, "THLE", new DateTime(2024, 11, 17, 18, 21, 0), 0);
		double per = Math.Abs(5000 - 4990) * 50;
		Check(p.Qty == filled && p.T1Qty == 50 && p.OpenQty == filled, "plan qty " + planQty + ", MC fill 100, T1 closes 50");
		Check(Near(p.InitialRDollars, per * filled), "actual R uses the filled contracts");
		Check(Near(per * filled, per * filled) && Near(per * planQty, 500), "planned R per contract times the fill is not the 1-lot plan");
		var bar = Quiet(true, new DateTime(2024, 11, 17, 18, 21, 0));
		bar.High = p.T1Level + 0.25; bar.Low = 4995; bar.Close = 5005;
		var d = e.Manage(p, bar);
		Check(d.Reason == null && d.SendT1 && d.T1Qty == 50 && d.PartialQty == 50 && p.Open && p.OpenQty == 50 && p.T1Filled, "the 50-lot T1 leaves a 50-lot runner");
		string partial = e.PartialLine(p, d.PartialQty, p.OpenQty);
		Check(partial.IndexOf("EXIT CLOSE", StringComparison.Ordinal) < 0 && partial.IndexOf("closed=50", StringComparison.Ordinal) >= 0 && partial.IndexOf("remaining=50", StringComparison.Ordinal) >= 0, "a partial is not an EXIT CLOSE");
		WorkingExit stillFull = ExitSession.OrdersAfter(d, p, filled);
		Check(stillFull.Stop && stillFull.StopQty == filled && stillFull.T1 && stillFull.T1Qty == 50, "until MC fills the partial, the stop covers the whole position and the T1 stays working");
		Check(ExitSession.UnloggedFillReason("", "GXLT1") == "T1" && ExitSession.UnloggedFillReason("T1", "GXLT1") == null, "a resting T1 fill is logged once when Manage did not see it");
	}

	static void RunnerStopAfterPartial()
	{
		var e = Eng(c => { c.Id = "TH"; c.T1ScalePct = 0.5; c.SingleLotMode = ESingleLotMode.ExitAtT1; c.BreakEven = EBreakEven.AfterT1; c.BreakEvenOffsetTicks = 1; c.TrailMode = ETrailMode.None; });
		var p = new ExitPosition();
		e.Open(p, false, 5000, 5007, 5000, 5007, 2, 0.25, 50, 50000, "THSE", new DateTime(2024, 11, 19, 1, 22, 0), 0);
		Check(p.T1Qty == 1 && p.OpenQty == 2, "a 2-lot T1 closes 1");
		double per = Math.Abs(5000 - 5007) * 50;
		Check(Near(per, 350) && Near(p.InitialRDollars, per * 2), "actual R is $350 per contract times the 2 contracts filled");
		var hit = Bar(false, p.T1Level - 0.25, 5002, p.T1Level);
		hit.High = 5002; hit.Low = p.T1Level - 0.25; hit.Close = p.T1Level;
		hit.TimeEt = new DateTime(2024, 11, 19, 1, 40, 0);
		var d = e.Manage(p, hit);
		double be = ExitSession.BreakEvenStop(false, 5000, 1, 0.25);
		Check(d.Reason == null && p.Open && p.OpenQty == 1 && d.PartialQty == 1, "the T1 leaves the runner open");
		Check(Near(p.Stop, be), "the runner stop moves to breakeven");
		WorkingExit live = ExitSession.OrdersAfter(d, p, 2);
		Check(live.Stop && live.StopQty == 2 && live.T1 && live.T1Qty == 1, "the same bar sends the runner stop and the 1-lot T1");
		WorkingExit caught = ExitSession.OrdersAfter(d, p, 1);
		Check(caught.Stop && caught.StopQty == 1 && !caught.T1, "once MC shows the runner, only its stop stays working");
		var adv = Bar(false, 4996, be + 0.50, be + 0.25);
		adv.Low = 4996; adv.High = be + 0.50; adv.Close = be + 0.25;
		adv.TimeEt = new DateTime(2024, 11, 19, 1, 41, 0);
		var d2 = e.Manage(p, adv);
		Check(d2.Reason == "STOP" && !p.Open, "an adverse bar exits the runner at its stop");
		var held = Eng(c => { c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None; c.T1ScalePct = 0.5; });
		var q = new ExitPosition();
		held.Open(q, true, 5000, 4990, 5000, 4990, 2, 0.25, 50, 50000, "THLE", new DateTime(2024, 11, 17, 18, 21, 0), 0);
		var t1 = Bar(true, q.T1Level + 0.25, 4995, q.T1Level);
		t1.High = q.T1Level + 0.25; t1.Low = 4995; t1.Close = q.T1Level;
		var d3 = held.Manage(q, t1);
		Check(d3.Reason == null && q.Open && Near(q.Stop, 4990), "with breakeven off the runner keeps the initial stop");
		var back = Bar(true, 4996, 4989, 4991);
		back.High = 4996; back.Low = 4989; back.Close = 4991;
		Check(held.Manage(q, back).Reason == "STOP" && !q.Open, "the initial stop still flattens the runner");
	}

	// Coder 2026-11-22 (Analyst #152 recheck, A2-28: 64 trades, 0 T1 fills): an embedded host that changes TargetMode / BreakEven
	// between trades. Start resolved the first trade's SingleTarget; without Reconfigure the next ScaleOutThenRunner plan has no T1.
	static void ReconfigurePerTrade()
	{
		var e = Eng(c => { c.Id = "A228"; c.Embedded = true; c.InitialStop = EInitialStop.EntryProvided; c.TargetMode = ETargetMode.SingleTarget; c.T1Unit = ETriggerUnit.Points; c.T1Value = 0; c.T1ScalePct = 0.5; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 20; c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None; c.SingleLotMode = ESingleLotMode.ExitAtT1; });
		Check(!e.T1On && e.BeDisabled, "the first trade (no valid void) resolves SingleTarget, BreakEven off");
		// Next trade: a valid void 5 points ahead, mu_major 20 points ahead, BreakEven AfterT1 (A2-28's armGx).
		e.Config.TargetMode = ETargetMode.ScaleOutThenRunner; e.Config.T1Value = 5; e.Config.BreakEven = EBreakEven.AfterT1;
		var stale = new ExitPosition();
		e.Open(stale, true, 5000, 4990, 5000, 4990, 2, 0.25, 50, 100000, "A228LE", new DateTime(2024, 3, 11, 10, 0, 0), 1);
		Check(double.IsNaN(stale.T1Level) && stale.T1Qty == 0, "without Reconfigure the second trade keeps the first trade's modes: no T1 (the A2-28 bug)");
		Check(e.Reconfigure() && e.T1On && !e.BeDisabled && e.Effective.TargetMode == ETargetMode.ScaleOutThenRunner, "Reconfigure while flat picks up ScaleOutThenRunner and BreakEven AfterT1");
		Check(!e.Reconfigure(), "Reconfigure is a no-op when nothing changed");
		var p = new ExitPosition();
		var when = new DateTime(2024, 3, 11, 10, 0, 0);
		e.Open(p, true, 5000, 4990, 5000, 4990, 2, 0.25, 50, 100000, "A228LE", when, 2);
		Check(Near(p.T1Level, 5005) && p.T1Qty == 1 && Near(p.FinalLevel, 5020) && p.OpenQty == 2, "2 lots: T1 1 lot at the void (entry + 5), the runner at mu_major (entry + 20)");
		var touch = Bar(true, 5005.25, 4999, 5004);
		touch.High = 5005.25; touch.Low = 4999; touch.Close = 5004; touch.DeferPartial = true; touch.TimeEt = when.AddMinutes(5);
		var d = e.Manage(p, touch);
		WorkingExit w = ExitSession.OrdersAfter(d, p, 2);
		Check(d.Reason == null && d.SendT1 && d.T1Qty == 1 && w.T1 && w.T1Qty == 1 && w.Stop && w.StopQty == 2, "a touch at the void sends a 1-lot T1 limit; the stop still covers 2");
		int closed = e.ConfirmReduced(p, 1, 50);
		Check(closed == 1 && p.T1Filled && p.OpenQty == 1, "MC filling the T1 limit leaves a 1-lot runner");
		var next = Bar(true, 5009, 5003, 5008);
		next.High = 5009; next.Low = 5003; next.Close = 5008; next.DeferPartial = true; next.TimeEt = when.AddMinutes(6);
		e.Manage(p, next);
		double be = ExitSession.BreakEvenStop(true, 5000, e.Config.BreakEvenOffsetTicks, 0.25);
		Check(Near(p.Stop, be) && p.Open, "after T1 the runner's stop moves to break-even (entry)");
		var back = Bar(true, 5004, be - 0.5, be - 0.25);
		back.High = 5004; back.Low = be - 0.5; back.Close = be - 0.25; back.DeferPartial = true; back.TimeEt = when.AddMinutes(7);
		Check(e.Manage(p, back).Reason == "STOP" && !p.Open, "the runner exits at break-even, not at the initial stop");
	}

	static void EmbeddedFillDefersT1()
	{
		var e = Eng(c => { c.Id = "TH"; c.Embedded = true; c.T1ScalePct = 0.5; c.SingleLotMode = ESingleLotMode.ExitAtT1; c.BreakEven = EBreakEven.AfterT1; c.BreakEvenOffsetTicks = 1; c.TrailMode = ETrailMode.None; });
		var p = new ExitPosition();
		e.Open(p, true, 5000, 4990, 5000, 4990, 1, 0.25, 20, 50000, "THLE", new DateTime(2024, 11, 17, 18, 52, 0), 0);
		Check(p.T1Qty == 1 && p.OpenQty == 1, "a recorded 1-lot would exit all at T1");
		e.CoverContracts(p, 2, 20);
		Check(p.OpenQty == 2 && p.Qty == 2 && p.T1Qty == 1, "MC holding 2 contracts retargets T1 to one contract, not the whole position");
		var touch = Bar(true, p.T1Level + 0.25, 4995, 5005);
		touch.High = p.T1Level + 0.25; touch.Low = 4995; touch.Close = 5005;
		touch.DeferPartial = true;
		touch.TimeEt = new DateTime(2024, 11, 17, 18, 52, 0);
		var d = e.Manage(p, touch);
		Check(d.Reason == null && p.Open && p.OpenQty == 2 && !p.T1Filled && Near(p.Stop, 4990) && d.SendT1 && d.T1Qty == 1 && d.PartialQty == 0, "a fill-bar T1 touch sends the limit and does not move the stop");
		WorkingExit live = ExitSession.OrdersAfter(d, p, 2);
		Check(live.Stop && live.StopQty == 2 && live.T1 && live.T1Qty == 1, "the stop covers MC's 2 contracts while the T1 limit works");
		var still = Bar(true, 5008, 4996, 5002);
		still.High = 5008; still.Low = 4996; still.Close = 5002; still.DeferPartial = true;
		var d2 = e.Manage(p, still);
		Check(d2.Reason == null && Near(p.Stop, 4990) && p.OpenQty == 2, "without an MC fill the stop stays at the initial stop");
		int closed = e.ConfirmReduced(p, 1, 20);
		Check(closed == 1 && p.T1Filled && p.OpenQty == 1 && p.Open, "the partial counts only once MC's quantity drops");
		var beBar = Bar(true, 5012, 5004, 5008);
		beBar.High = 5012; beBar.Low = 5004; beBar.Close = 5008; beBar.DeferPartial = true;
		e.Manage(p, beBar);
		double be = ExitSession.BreakEvenStop(true, 5000, 1, 0.25);
		Check(Near(p.Stop, be) && p.Open, "breakeven waits until the partial has filled");
		var adv = Bar(true, 5002, be - 0.50, be - 0.25);
		adv.High = 5002; adv.Low = be - 0.50; adv.Close = be - 0.25; adv.DeferPartial = true;
		Check(e.Manage(p, adv).Reason == "STOP" && !p.Open, "the runner then exits at the breakeven stop");
	}

	static void FillBarPartialStopKeepsRemainder()
	{
		var e = Eng(c => { c.Id = "TH"; c.Embedded = true; c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None; });
		var p = new ExitPosition();
		var when = new DateTime(2024, 11, 18, 3, 18, 0);
		e.Open(p, true, 5000, 4990, 5000, 4990, 2, 0.25, 20, 50000, "THLE", when, 0);
		Check(p.Qty == 2 && p.OpenQty == 2, "a 2-lot fill is recorded as 2, not the plan qty of 1");
		var fill = Bar(true, 5004, 4988, 4992);
		fill.High = 5004; fill.Low = 4988; fill.Close = 4992; fill.DeferPartial = true; fill.TimeEt = when;
		var d = e.Manage(p, fill);
		Check(d.Reason == "STOP" && !p.Open, "the fill bar trades through the stop");
		e.ReopenRemainder(p, 1, p.Stop, 20);
		Check(p.Open && p.OpenQty == 1 && !p.T1Filled && Near(p.Stop, 4990), "the contract MC still holds reopens at the same stop");
		ExitSession.RemainderBook live = ExitSession.Protection(1, false, "STOP");
		Check(!live.LogClose && live.SendSized && live.StopQty == 1 && !live.SendFull, "the next order is a 1-lot stop, and the fill bar is not EXIT CLOSE");
		var later = Bar(true, 4994, 4970, 4975);
		later.High = 4994; later.Low = 4970; later.Close = 4975; later.DeferPartial = true;
		later.TimeEt = when.AddMinutes(1);
		var d2 = e.Manage(p, later);
		Check(d2.Reason == "STOP" && !p.Open, "the next bar is still through the stop");
		e.ReopenRemainder(p, 1, p.Stop, 20);
		ExitSession.RemainderBook again = ExitSession.Protection(1, false, "STOP");
		Check(p.Open && p.OpenQty == 1 && !again.LogClose && again.SendSized && again.StopQty == 1, "every later bar resends the 1-lot stop until MC is flat");
		ExitSession.RemainderBook flat = ExitSession.Protection(0, false, "STOP");
		Check(flat.LogClose && !flat.SendSized && !flat.SendFull && flat.CloseReason == "STOP", "EXIT CLOSE is logged once, when MC is flat");
		ExitSession.RemainderBook twice = ExitSession.Protection(0, true, "STOP");
		Check(!twice.LogClose, "a second flat bar does not log EXIT CLOSE again");
		ExitSession.RemainderBook cover = ExitSession.Protection(2, false, "");
		Check(!cover.SendFull && cover.SendSized && cover.StopQty == 2 && !cover.LogClose, "once MC holds 2, the working stop is 2 rather than the plan qty");
	}

	static void ExitReasonMap()
	{
		Check(ExitSession.ReasonFromExitOrder("THLS", "") == "STOP" && ExitSession.ReasonFromExitOrder("GXSS", "") == "STOP", "stop order names");
		Check(ExitSession.ReasonFromExitOrder("THLF", "") == "STOP" && ExitSession.ReasonFromExitOrder("GXSF", "") == "STOP", "the FromAll fill-bar stop is a stop");
		Check(ExitSession.ReasonFromExitOrder("THLT1", "") == "T1" && ExitSession.ReasonFromExitOrder("GXST1", "STOP") == "T1", "T1 order names win over a pending market reason");
		Check(ExitSession.ReasonFromExitOrder("THLT", "") == "TARGET" && ExitSession.ReasonFromExitOrder("GXST", "") == "TARGET", "final target order names");
		Check(ExitSession.ReasonFromExitOrder("THLX", "FLATBY") == "FLATBY" && ExitSession.ReasonFromExitOrder("Stop Loss", "FLATBY") == "STOP", "market exit keeps the stored reason; MC Stop Loss is STOP");
		Check(ExitSession.ReasonFromExitOrder("", "TIME") == "TIME", "a missing order name keeps the stored reason");
	}

	static void Gx2Source()
	{
		string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "_CustomSignal.Strategy.CS"));
		string src = File.ReadAllText(path);
		int create = src.IndexOf("protected override void Create()", StringComparison.Ordinal);
		int createEnd = src.IndexOf("protected override void Destroy()", StringComparison.Ordinal);
		string createBody = create >= 0 && createEnd > create ? src.Substring(create, createEnd - create) : "";
		Check(createBody.IndexOf("createGxOrders", StringComparison.Ordinal) < 0, "base Create does not create GX orders");
		Check(src.IndexOf("protected double exitPlan(", StringComparison.Ordinal) >= 0 && src.IndexOf("protected void exitBar()", StringComparison.Ordinal) >= 0, "exitPlan and exitBar exist");
		Check(src.IndexOf("if (m_gxPlanLive && pos == 0 && m_portArmBar != Bars.CurrentBar) gxClearPlan();", StringComparison.Ordinal) >= 0, "plan keys clear only after gxPublishPlan");
		int calc = src.IndexOf("protected override void CalcBar()", StringComparison.Ordinal);
		int calcEnd = src.IndexOf("private const string EVENT_JOURNAL_COLS", StringComparison.Ordinal);
		string calcBody = calc >= 0 && calcEnd > calc ? src.Substring(calc, calcEnd - calc) : "";
		Check(calcBody.IndexOf("exitBar()", StringComparison.Ordinal) < 0, "CalcBar does not call exitBar");
		Check(src.IndexOf("if (m_journalGx) header += \",\" + GX_JOURNAL_COLS;", StringComparison.Ordinal) >= 0, "GX journal columns are appended only after exitPlan");
		int gx = src.IndexOf("// ---- GX-2", StringComparison.Ordinal);
		string gxBody = gx >= 0 ? src.Substring(gx) : "";
		int planAt = src.IndexOf("protected double exitPlan(", StringComparison.Ordinal);
		int planEnd = src.IndexOf("protected DateTime gxExchangeTime(", StringComparison.Ordinal);
		string planBody = planAt >= 0 && planEnd > planAt ? src.Substring(planAt, planEnd - planAt) : "";
		Check(planBody.IndexOf("gxSendFillBarStop()", StringComparison.Ordinal) >= 0
			&& planBody.IndexOf("gxSendFullStop(", StringComparison.Ordinal) < 0
			&& gxBody.IndexOf("GenerateStopLoss(m_gxFillStopDl)", StringComparison.Ordinal) >= 0
			&& gxBody.IndexOf("HandoverStop(", StringComparison.Ordinal) >= 0
			&& gxBody.IndexOf("m_gxLS.Send(stop, qty)", StringComparison.Ordinal) < 0
			&& gxBody.IndexOf("EOrderAction.Buy,", StringComparison.Ordinal) < 0
			&& gxBody.IndexOf("EOrderAction.SellShort", StringComparison.Ordinal) < 0, "the embedded fill-bar stop is GenerateStopLoss from the fill, and GX orders are exits");
		Check(gxBody.IndexOf("bar.TimeEt = gxExchangeTime(Bars.Time[0])", StringComparison.Ordinal) >= 0
			&& gxBody.IndexOf("gxExchangeTime(Bars.Time[0]), 0)", StringComparison.Ordinal) >= 0, "embedded FlatBy uses the exchange clock");
	}

	static void Gx3Source()
	{
		string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
		string gx = File.ReadAllText(Path.Combine(root, "_GenericExit.Strategy.CS"));
		string csproj = File.ReadAllText(Path.Combine(root, "PLStudies.csproj"));
		string host = File.ReadAllText(Path.Combine(root, "sandbox", "_GX_00_TestHost.Strategy.CS"));
		string src = File.ReadAllText(Path.Combine(root, "_CustomSignal.Strategy.CS"));
		string[] inputs = { "InitialStop", "StopAtrMult", "StopAtrLength", "StopTicks", "StopSwingBars", "StopPct", "FillBarDisasterStop", "TargetMode", "T1Unit", "T1Value", "T1ScalePct", "FinalTargetUnit", "FinalTargetValue", "SingleLotMode", "BreakEven", "BreakEvenUnit", "BreakEvenValue", "BreakEvenOffsetTicks", "TrailMode", "TrailStart", "TrailStartUnit", "TrailStartValue", "TrailAtrMult", "TrailAtrLength", "TrailBars", "TrailEmaLength", "TimeStopBars", "TimeStopMinutes", "SessionExit", "FlatByHHMM", "MaxHoldDays", "NewsExitMinutes", "RollExit", "AddStopMode", "ExitControl", "ControlExitBarsM1", "ControlExitBarsM5", "ControlExitBarsM15", "ControlExitBarsH1", "ControlExitBarsD1", "InitialStopIdx", "T1UnitIdx", "FinalTargetUnitIdx", "BreakEvenIdx", "BreakEvenUnitIdx", "TrailModeIdx", "TrailStartIdx", "TrailStartUnitIdx" };
		foreach (string name in inputs)
			Check(gx.IndexOf("[Input] public ", StringComparison.Ordinal) >= 0 && gx.IndexOf(" " + name + " { get; set; }", StringComparison.Ordinal) >= 0, "wrapper input " + name);
		Check(inputs.Length == 48, "48 inputs");
		int apply = src.IndexOf("void gxApplyFlatBy()", StringComparison.Ordinal);
		Check(apply >= 0 && src.IndexOf("gxAttachFlatCalendar(m_gx);", apply, StringComparison.Ordinal) > apply, "embedded GX attaches the flat-by calendar after resolving");
		Check(src.IndexOf("if (s.TradingDate == null) s.TradingDate = gxTradingDate;", StringComparison.Ordinal) >= 0 && src.IndexOf("ExitSession.RolloverTradingDate(exchangeTime, roll)", StringComparison.Ordinal) >= 0, "the host attaches the Globex trading-date rule for MaxHoldDays sessions");
		Check(gx.IndexOf("gxResolveFlatBy(m_wrap.Config, FlatByHHMM); gxAttachFlatCalendar(m_wrap);", StringComparison.Ordinal) >= 0, "the wrapper attaches the flat-by calendar after resolving");
		Check(src.IndexOf("FlatDayFor(p.calendar, p.exchangeZone, day)", StringComparison.Ordinal) >= 0 && src.IndexOf("InstrumentFlatCalendar.Of(calendar, day)", StringComparison.Ordinal) >= 0 && src.IndexOf("ExitSession.ExchangeHhmm(day, et, findTz(\"Eastern Standard Time\"), exchangeZone)", StringComparison.Ordinal) >= 0, "the host reads the profile calendar and moves its ET end into the exchange zone");
		Check(gx.IndexOf("PortfolioPublish { get { return false; } }", StringComparison.Ordinal) >= 0, "wrapper does not publish pm.ver");
		Check(gx.IndexOf("EOrderAction.Buy,", StringComparison.Ordinal) < 0 && gx.IndexOf("EOrderAction.SellShort", StringComparison.Ordinal) < 0, "wrapper has no entry order");
		Check(csproj.IndexOf("_GX_00_TestHost", StringComparison.Ordinal) < 0 && csproj.IndexOf("sandbox\\", StringComparison.Ordinal) < 0 && csproj.IndexOf("sandbox/", StringComparison.Ordinal) < 0, "test host is not in PLStudies.csproj");
		Check(host.IndexOf("class _GX_00_TestHost", StringComparison.Ordinal) >= 0 && host.IndexOf("EmbedEngine", StringComparison.Ordinal) >= 0, "test host file");
		Check(src.IndexOf("gxEmitLog()", StringComparison.Ordinal) >= 0 && src.IndexOf("DrainLog()", StringComparison.Ordinal) >= 0 && src.IndexOf("m_gxGate.OnFlat()", StringComparison.Ordinal) >= 0 && src.IndexOf("m_gxGate.BeginPosition(", StringComparison.Ordinal) >= 0, "embedded path drains the log and opens once per position");
		Check(src.IndexOf("m_gxPlacesT1", StringComparison.Ordinal) >= 0 && src.IndexOf("if (!m_gxPlacesT1) m_gxPlanSource = \"\";", StringComparison.Ordinal) >= 0, "a host that only publishes does not record t1PlanSource plan");
		Check(src.IndexOf("gxSendExit(", StringComparison.Ordinal) >= 0 && gx.IndexOf("OrderFor(", StringComparison.Ordinal) >= 0, "a decided T1 or target is sent and resent");
		Check(gx.IndexOf("m_life.OnBar(", StringComparison.Ordinal) >= 0 && gx.IndexOf("WrapperRun.ExitToSend(", StringComparison.Ordinal) >= 0 && gx.IndexOf("m_explicitNext", StringComparison.Ordinal) < 0, "wrapper manages before it sends a stop");
		Check(src.IndexOf("if (m_gxPlacesT1)", StringComparison.Ordinal) >= 0, "a host that does not place T1 leaves gxExitReason and t1PlanSource empty");
		Check(src.IndexOf("gxResetRun();", StringComparison.Ordinal) >= 0 && src.IndexOf("m_gxPos = null;", StringComparison.Ordinal) >= 0 && src.IndexOf("m_gxPlacesT1 = false;", StringComparison.Ordinal) >= 0 && src.IndexOf("m_journalGx = false;", StringComparison.Ordinal) >= 0, "StartCalc clears the embedded session");
		Check(gx.IndexOf("m_wrapPos = null;", StringComparison.Ordinal) >= 0 && gx.IndexOf("m_exitReason = \"\";", StringComparison.Ordinal) >= 0, "wrapper StartCalc drops the previous position");
		Check(host.IndexOf("m_wait = 0;", StringComparison.Ordinal) >= 0 && host.IndexOf("m_nextLong = true;", StringComparison.Ordinal) >= 0, "host alternation restarts on recalculation");
		Check(host.IndexOf("gxArmEntry(", StringComparison.Ordinal) >= 0 && src.IndexOf("sizeForRisk(Bars, entry, structuralStop", StringComparison.Ordinal) >= 0, "wrapper mode arms through sizeForRisk before the entry");
		Check(src.IndexOf("portfolioArm(longSide ? 1 : -1, plannedEntry, structuralStop, qty, stop, sized ? m_sizerArmUnit : double.NaN, sized ? m_sizerAllocPct : double.NaN)", StringComparison.Ordinal) >= 0
			&& src.Contains("bool sized = m_sizerOn && m_sizerArmBar == Bars.CurrentBar;"), "embedded exitPlan arms in Portfolio Trader (T-SR2: keeps the sizer's unit cost and AllocationPct when proposeSize armed this bar)");
		Check(src.IndexOf("EXIT Journal: GX STOP-MOVE", StringComparison.Ordinal) >= 0, "portfolioStop logs the stop move and pm.riskOpen");
		Check(src.IndexOf("OrdersAfter(", StringComparison.Ordinal) >= 0 && gx.IndexOf("OrdersAfter(", StringComparison.Ordinal) >= 0, "embedded and the wrapper keep a stop working after a partial T1");
		Check(gx.IndexOf("bar.TimeEt = gxExchangeTime(Bars.Time[0])", StringComparison.Ordinal) >= 0 && gx.IndexOf("gxExchangeTime(Bars.Time[0]), 0)", StringComparison.Ordinal) >= 0, "the wrapper converts the bar and the entry to the exchange clock");
		Check(gx.IndexOf("FlatByHHMM = -1", StringComparison.Ordinal) >= 0 && src.IndexOf("gxResolveFlatBy(", StringComparison.Ordinal) >= 0 && src.IndexOf("case \"NYMEX\": case \"COMEX\": case \"XNYM\": case \"XCEC\":", StringComparison.Ordinal) >= 0, "the default flat-by is the session end minus 5, and NYMEX/COMEX are Central");
		Check(gx.IndexOf("TryRegularCloseEt", StringComparison.Ordinal) < 0 && src.IndexOf("TryRegularCloseEt", StringComparison.Ordinal) < 0 && src.IndexOf("p.exchangeRth.valueEnd", StringComparison.Ordinal) >= 0, "SR-7: GX has no pit table of its own; a 24-hour template's CL / GC / ZN / 6E close is the profile's RthRows row");
		int wrapStart = gx.IndexOf("protected override void StartCalc()", StringComparison.Ordinal);
		int wrapCalc = gx.IndexOf("protected override void CalcBar()", wrapStart, StringComparison.Ordinal);
		string wrapStartBody = wrapStart >= 0 && wrapCalc > wrapStart ? gx.Substring(wrapStart, wrapCalc - wrapStart) : "";
		int copyAt = gx.IndexOf("private void CopyConfig(", StringComparison.Ordinal);
		int copyEnd = gx.IndexOf("private ExitMarket Market()", copyAt, StringComparison.Ordinal);
		string copyBody = copyAt >= 0 && copyEnd > copyAt ? gx.Substring(copyAt, copyEnd - copyAt) : "";
		Check(wrapStartBody.IndexOf("gxResolveFlatBy(", StringComparison.Ordinal) < 0 && wrapStartBody.IndexOf("ChooseFlatBy(", StringComparison.Ordinal) < 0, "wrapper StartCalc does not resolve flat-by");
		Check(copyBody.IndexOf("c.FlatByHHMM = FlatByHHMM;", StringComparison.Ordinal) >= 0 && copyBody.IndexOf("gxResolveFlatBy(", StringComparison.Ordinal) < 0, "CopyConfig keeps the raw FlatByHHMM");
		Check(src.IndexOf("GX FLATBY resolved(", StringComparison.Ordinal) >= 0 && src.IndexOf("source(\" + choice.Source + \")", StringComparison.Ordinal) >= 0, "the first bar logs the resolved flat-by");
		Check(src.IndexOf("EXIT PARTIAL", StringComparison.Ordinal) < 0 && gx.IndexOf("EXIT PARTIAL ", StringComparison.Ordinal) >= 0 && gx.IndexOf("plan.WorkingStop || d.StopChanged || d.PartialQty > 0", StringComparison.Ordinal) >= 0, "a partial is its own line and the wrapper still sends the runner stop");
		Check(src.IndexOf("gxPublishFillR()", StringComparison.Ordinal) >= 0 && src.IndexOf("m_gxPos.InitialRPrice * m_gxMkt.Bpv", StringComparison.Ordinal) >= 0, "pm.R$ is the actual initial-stop dollars per contract");
		Check(host.IndexOf("exitPlan(longSide, entry, structural, 1,", StringComparison.Ordinal) >= 0, "the embedded host arms qtyCode 1 and lets the MM size");
		Check(host.IndexOf("gxConfigure(cfg)", StringComparison.Ordinal) >= 0 && host.IndexOf("InitialStop = EInitialStop.AtrMultiple", StringComparison.Ordinal) >= 0, "the embedded host's working stop is the ATR stop, not a one-tick bar extreme");
		Check(src.IndexOf("bar.DeferPartial = true", StringComparison.Ordinal) >= 0 && src.IndexOf("ReopenRemainder(", StringComparison.Ordinal) >= 0 && src.IndexOf("if (lots > 0 && !m_gxPos.Open) m_gxPos.Open = true", StringComparison.Ordinal) >= 0, "embedded T1 waits for MC's quantity, and a closed book reopens while MC still holds contracts");
		Check(src.IndexOf("ExitSession.Protection(", StringComparison.Ordinal) >= 0 && src.IndexOf("m_gxLS.Send(m_gxPos.Stop, guard.StopQty)", StringComparison.Ordinal) >= 0 && src.IndexOf("OrderExit.FromAll", StringComparison.Ordinal) >= 0, "the remainder stop is sized to MC, and the fill-bar stop is FromAll");
		int closeLines = 0;
		for (int at = 0; (at = src.IndexOf("CloseLine(", at, StringComparison.Ordinal)) >= 0; at++) closeLines++;
		Check(closeLines == 1, "EXIT CLOSE is written from the flat bar only");
		Check(host.IndexOf("if (EmbedEngine) exitBar();", StringComparison.Ordinal) >= 0, "the embedded host calls exitBar on the flat bar");
		Check(src.IndexOf("gxLogFlatClose()", StringComparison.Ordinal) >= 0 && gx.IndexOf("trace(ETraceLevel.Journal, m_wrap.PartialLine(", StringComparison.Ordinal) >= 0 && gx.IndexOf("trace(ETraceLevel.Journal, m_wrap.CloseLine(", StringComparison.Ordinal) >= 0 && gx.IndexOf("EXIT Journal: GX STOP-MOVE GX", StringComparison.Ordinal) >= 0, "partial, close and stop-move are Journal lines");
		Check(gx.IndexOf("EXIT Error: _GenericExit must follow the entry signal in the Portfolio Trader signal list", StringComparison.Ordinal) >= 0 && gx.IndexOf("Output.WriteLine(line)", StringComparison.Ordinal) >= 0, "a wrapper listed first logs the order Error on the calc bar");
		Check(src.IndexOf("exitPlan(") >= 0 && File.ReadAllText(Path.Combine(root, "_TestGate0.Strategy.CS")).IndexOf("exitPlan(", StringComparison.Ordinal) < 0 && File.ReadAllText(Path.Combine(root, "_DvpEngineTest.Strategy.CS")).IndexOf("exitPlan(", StringComparison.Ordinal) < 0, "G0 and D9a do not call exitPlan");
		Check(gx.IndexOf("[Input] public bool FillBarDisasterStop { get; set; }", StringComparison.Ordinal) >= 0 && src.IndexOf("inputs[{inputSnapshot()}]", StringComparison.Ordinal) >= 0, "FillBarDisasterStop is an Input on the RUN line");
		Check(gx.IndexOf("gxAttachSession(m_wrap, m_wrapPos)", StringComparison.Ordinal) >= 0 && gx.IndexOf("gxSetPlan(pe, ps, m_wrap.PlanSource)", StringComparison.Ordinal) >= 0, "wrapper journal uses its own plan source");
		Check(src.IndexOf("ReasonFromExitOrder(exitName, m_gxExitReason)", StringComparison.Ordinal) >= 0, "journal writes the exit reason from the order name");
		int n = 0;
		foreach (string f in new[] { "_StopsAndTargets.Strategy.CS", "_Stops_And_Targets.Strategy.CS", "_ExitStatic.Strategy.CS", "_StpOrLim_Exit.Strategy.CS", "_ExitHalfRiskHalfRoll.Strategy.CS" })
			if (File.ReadAllText(Path.Combine(root, f)).IndexOf("SUPERSEDED by GX", StringComparison.Ordinal) >= 0) n++;
		Check(n == 5, "five legacy exit studies marked superseded");
	}
	static string MethodBody(string src, string signature)
	{
		int at = src.IndexOf(signature, StringComparison.Ordinal);
		if (at < 0) return "";
		int brace = src.IndexOf('{', at);
		if (brace < 0) return "";
		int depth = 0;
		for (int i = brace; i < src.Length; i++)
		{
			if (src[i] == '{') depth++;
			else if (src[i] == '}')
			{
				depth--;
				if (depth == 0) return src.Substring(at, i - at + 1);
			}
		}
		return src.Substring(at);
	}

	static void GxFillBarUnarmed()
	{
		string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
		string src = File.ReadAllText(Path.Combine(root, "_CustomSignal.Strategy.CS"));
		string dv11 = File.ReadAllText(Path.Combine(root, "sandbox", "_DV_11_VWAPTrendFailure.Strategy.CS"));
		string rules = File.ReadAllText(Path.Combine(root, "_EntryGates.Function.CS"));

		Check(src.IndexOf("protected bool GxArmed { get { return m_gxArmed; } }", StringComparison.Ordinal) >= 0, "GxArmed is a protected read-only property");
		Check(src.IndexOf("protected bool GxFillBarStopped { get { return m_gxFillStopLogged; } }", StringComparison.Ordinal) >= 0, "GxFillBarStopped is a protected read-only property");
		Check(src.IndexOf("protected void exitDisarm()", StringComparison.Ordinal) >= 0, "exitDisarm exists");

		string snap = MethodBody(src, "private void gxSnapArmMark()");
		Check(snap.IndexOf("this.NetProfit", StringComparison.Ordinal) >= 0 && snap.IndexOf("this.TotalTrades", StringComparison.Ordinal) >= 0, "exitPlan snapshots NetProfit and TotalTrades");
		Check(src.IndexOf("gxSnapArmMark();", StringComparison.Ordinal) >= 0 && src.IndexOf("try { m_gxArmNet = this.NetProfit; m_gxHaveArmNet = true; } catch (Exception) { m_gxHaveArmNet = false; }\n\t\t\tgxSendFillBarStop();", StringComparison.Ordinal) < 0, "exitPlan uses gxSnapArmMark rather than NetProfit alone");

		string closed = MethodBody(src, "private bool gxArmTradeClosed()");
		Check(closed.IndexOf("this.NetProfit != m_gxArmNet", StringComparison.Ordinal) >= 0 && closed.IndexOf("this.TotalTrades != m_gxArmTrades", StringComparison.Ordinal) >= 0, "a 0-dollar fill-bar stop is still detected via TotalTrades");

		string note = MethodBody(src, "private void gxNoteEmbeddedFillStop()");
		Check(note.IndexOf("if (!gxArmTradeClosed()) return;", StringComparison.Ordinal) >= 0 && note.IndexOf("m_gxArmed = false;", StringComparison.Ordinal) >= 0 && note.IndexOf("m_gxFillStopLogged = true;", StringComparison.Ordinal) >= 0, "FILLBAR-STOP sets GxArmed false and GxFillBarStopped true");
		Check(note.IndexOf("if (m_gxFillStopLogged || !m_gxArmed || !m_gxHaveArmNet) return;", StringComparison.Ordinal) < 0, "FILLBAR-STOP no longer requires a NetProfit change");

		string bar = MethodBody(src, "protected void exitBar()");
		Check(bar.IndexOf("if (!m_gxArmed && !m_gxGate.EngineOpen) return;", StringComparison.Ordinal) >= 0, "the original unarmed-flat early return remains for non-embedded paths");
		int silent = bar.IndexOf("if (!m_gxArmed && !m_gxGate.EngineOpen) return;", StringComparison.Ordinal);
		int guard = bar.IndexOf("if (m_gxOrders && !m_gxArmed && !m_gxGate.EngineOpen)", StringComparison.Ordinal);
		Check(guard >= 0 && silent > guard, "the unarmed-position safeguard runs before the silent return");
		Check(bar.IndexOf("gxFlattenUnarmed(pos);", StringComparison.Ordinal) >= 0, "exitBar flattens an unarmed embedded position");
		Check(bar.IndexOf("EXIT Info: GX UNARMED-FLAT", StringComparison.Ordinal) >= 0, "the flat bar after an emergency close is logged");

		string flat = MethodBody(src, "private void gxFlattenUnarmed(int pos)");
		Check(flat.IndexOf("if (!m_gxUnarmedLogged)", StringComparison.Ordinal) >= 0 && flat.IndexOf("EXIT Error: GX UNARMED-POSITION", StringComparison.Ordinal) >= 0, "unarmed flatten logs Error once");
		Check(flat.IndexOf("traceAlways(ETraceLevel.Error", StringComparison.Ordinal) >= 0, "the unarmed Error is written even when TraceLevel is None");
		Check(flat.IndexOf("m_gxLX.Send(qty)", StringComparison.Ordinal) >= 0 && flat.IndexOf("m_gxSX.Send(qty)", StringComparison.Ordinal) >= 0, "emergency flatten covers Long and Short");
		Check(flat.IndexOf("EOrderAction.Buy,", StringComparison.Ordinal) < 0 && flat.IndexOf("EOrderAction.SellShort", StringComparison.Ordinal) < 0 && flat.IndexOf("m_gxLE", StringComparison.Ordinal) < 0 && flat.IndexOf("m_gxSE", StringComparison.Ordinal) < 0, "emergency flatten is close-only and does not flip a side");
		Check(flat.IndexOf("m_gxExitReason = \"UNARMED\";", StringComparison.Ordinal) >= 0, "the emergency flatten records reason UNARMED");

		string disarm = MethodBody(src, "protected void exitDisarm()");
		Check(disarm.IndexOf("StrategyInfo.MarketPosition != 0", StringComparison.Ordinal) >= 0 && disarm.IndexOf("m_gxArmed = false;", StringComparison.Ordinal) >= 0, "exitDisarm is a no-op while a position is open");

		string reset = MethodBody(src, "private void gxResetRun()");
		Check(reset.IndexOf("m_gxHaveArmTrades = false;", StringComparison.Ordinal) >= 0 && reset.IndexOf("m_gxUnarmedLogged = false;", StringComparison.Ordinal) >= 0 && reset.IndexOf("m_gxEmergencyFlat = false;", StringComparison.Ordinal) >= 0, "StartCalc clears the unarmed-safeguard state");

		// Normal trade path is unchanged: a live, armed position still opens the engine and sends GX exits.
		Check(bar.IndexOf("if (m_gxGate.BeginPosition(gxPositionEntryTime()))", StringComparison.Ordinal) >= 0 && bar.IndexOf("gxSendWorkingStop(longSide, guard)", StringComparison.Ordinal) >= 0 && bar.IndexOf("GenerateStopLoss", StringComparison.Ordinal) < 0, "a normal in-position bar still opens the engine and sends working exits");
		string plan = MethodBody(src, "protected double exitPlan(bool longSide, double plannedEntry, double structuralStop, int qty, ExitMarket mkt, string entryOrderName)");
		Check(plan.IndexOf("m_gxArmed = true;", StringComparison.Ordinal) >= 0 && plan.IndexOf("gxSendFillBarStop();", StringComparison.Ordinal) >= 0 && plan.IndexOf("m_gxFillStopLogged = false;", StringComparison.Ordinal) >= 0, "a fresh exitPlan still arms GX and the fill-bar stop");

		// DV-11 resting-limit loop: after exitBar, an unarmed arm is cleared and not resent; fill-bar stop sets m_done.
		string calc = MethodBody(dv11, "protected override void CalcBar()");
		int exitAt = calc.IndexOf("exitBar();", StringComparison.Ordinal);
		int unarmedAt = calc.IndexOf("if (m_arm > 0 && !GxArmed)", StringComparison.Ordinal);
		int sendLoop = calc.IndexOf("if (m_arm > 0)", unarmedAt + 1, StringComparison.Ordinal);
		Check(exitAt >= 0 && unarmedAt > exitAt && sendLoop > unarmedAt, "DV-11 checks !GxArmed after exitBar before the resting resend");
		string unarmed = unarmedAt >= 0 && sendLoop > unarmedAt ? calc.Substring(unarmedAt, sendLoop - unarmedAt) : "";
		Check(unarmed.IndexOf("m_arm = 0;", StringComparison.Ordinal) >= 0 && unarmed.IndexOf("if (GxFillBarStopped) m_done = true;", StringComparison.Ordinal) >= 0 && unarmed.IndexOf("sendLimit()", StringComparison.Ordinal) < 0, "DV-11 clears the arm and ends the session after a fill-bar stop, and does not resend");
		string loop = sendLoop >= 0 ? calc.Substring(sendLoop) : "";
		Check(loop.IndexOf("exitDisarm();", StringComparison.Ordinal) >= 0, "DV-11 disarms GX when the resting limit expires unfilled");

		// Other resting GX strategies already go through RestingEntry.Step, which reads TradesToday and sees a same-bar fill-and-stop.
		Check(rules.IndexOf("a rise in today's entry count is a fill on this anchor", StringComparison.Ordinal) >= 0 && rules.IndexOf("public ERestStep Step(int position, int entriesToday, int anchor, bool windowOpen)", StringComparison.Ordinal) >= 0, "RestingEntryState.Step(TradesToday) already treats a fill-bar stop as a fill");
	}
	// T-SR1 SR-10 (toolkit spec, decision E7): ExitConfig.T1Mode = MidToTarget plans T1 at the tick-rounded midpoint of the planned
	// entry and the final target level, the A2-28 rule (sandbox MidT1Points). The default (Trigger) leaves every package unchanged.
	static void T1MidToTarget()
	{
		var when = new DateTime(2024, 6, 3, 10, 0, 0);
		var def = Eng(); var trig = Eng(c => c.T1Mode = ET1Mode.Trigger); var mid0 = Eng(c => { c.T1Mode = ET1Mode.MidToTarget; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 10; });
		Check(new ExitConfig().T1Mode == ET1Mode.Trigger, "T1Mode defaults to Trigger");
		Check(def.Package == trig.Package && def.Package != mid0.Package, "the pkg hash only changes when T1Mode is MidToTarget");
		Check(!def.Log.Any(l => l.Contains("T1Mode")) && mid0.Log.Any(l => l.Contains("GX START") && l.Contains("T1Mode(MidToTarget)")), "GX START names T1Mode only when it is set");
		foreach (bool lng in new[] { true, false })
		{
			string side = lng ? "L" : "S";
			foreach (double fin in new[] { 10.0, 10.25, 0.5, 37.75 })
			{
				var mid = Eng(c => { c.TargetMode = ETargetMode.ScaleOutThenRunner; c.T1Mode = ET1Mode.MidToTarget; c.T1Value = 0; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = fin; c.TrailMode = ETrailMode.None; });
				var pm = new ExitPosition();
				mid.Open(pm, lng, 5000, lng ? 4996 : 5004, 5000, lng ? 4996 : 5004, 2, 0.25, 50, 100000, "LE", when, 0);
				// the A2-28 host today: T1 in points from MidT1Points, the final target in points
				double d = _ExitEngine.MidT1Points(lng, 5000, lng ? 5000 + fin : 5000 - fin, 0.25);
				var host = Eng(c => { c.TargetMode = ETargetMode.ScaleOutThenRunner; c.T1Unit = ETriggerUnit.Points; c.T1Value = d; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = fin; c.TrailMode = ETrailMode.None; });
				var ph = new ExitPosition();
				host.Open(ph, lng, 5000, lng ? 4996 : 5004, 5000, lng ? 4996 : 5004, 2, 0.25, 50, 100000, "LE", when, 0);
				Check(mid.T1On && Near(pm.T1Level, ph.T1Level) && pm.T1Qty == ph.T1Qty && pm.T1Qty == 1 && Near(pm.FinalLevel, ph.FinalLevel),
					side + " final " + fin + ": MidToTarget T1 " + pm.T1Level + " = the A2-28 points T1 " + ph.T1Level + ", same T1 qty and final");
				Check(!mid.Log.Any(l => l.Contains("T1 value(")) && !mid.Log.Any(l => l.Contains("BE AfterT1 fallback")), side + " final " + fin + ": T1Value is not read and BE AfterT1 keeps T1");
			}
			double expect = lng ? 5005.25 : 4994.75;
			var odd = Eng(c => { c.T1Mode = ET1Mode.MidToTarget; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 10.25; });
			var po = new ExitPosition();
			odd.Open(po, lng, 5000, lng ? 4996 : 5004, 5000, lng ? 4996 : 5004, 2, 0.25, 50, 100000, "LE", when, 0);
			Check(Near(po.T1Level, expect), side + " 41 ticks: T1 rounds the midpoint to the tick (" + po.T1Level + ")");
			var near = Eng(c => { c.T1Mode = ET1Mode.MidToTarget; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 0.25; });
			var pn = new ExitPosition();
			near.Open(pn, lng, 5000, lng ? 4996 : 5004, 5000, lng ? 4996 : 5004, 2, 0.25, 50, 100000, "LE", when, 0);
			Check(double.IsNaN(pn.T1Level) && pn.T1Qty == 0 && !pn.T1Skipped && Near(pn.FinalLevel, lng ? 5000.25 : 4999.75), side + " target 1 tick away: T1 off for the trade, the final target stays");
			Check(Has(near.Log, "GX T1 MidToTarget off"), side + " T1 off is journaled");
			var noFin = Eng(c => { c.T1Mode = ET1Mode.MidToTarget; c.FinalTargetValue = 0; });
			var pz = new ExitPosition();
			noFin.Open(pz, lng, 5000, lng ? 4996 : 5004, 5000, lng ? 4996 : 5004, 2, 0.25, 50, 100000, "LE", when, 0);
			Check(!noFin.T1On && double.IsNaN(pz.T1Level) && Has(noFin.Log, "GX T1 MidToTarget needs a final target"), side + " MidToTarget without a final target: T1 off with an Error");
		}
		var single = Eng(c => { c.TargetMode = ETargetMode.SingleTarget; c.T1Mode = ET1Mode.MidToTarget; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 10; });
		var p1 = new ExitPosition();
		single.Open(p1, true, 5000, 4996, 5000, 4996, 2, 0.25, 50, 100000, "LE", when, 0);
		Check(!single.T1On && double.IsNaN(p1.T1Level) && Near(p1.FinalLevel, 5010), "SingleTarget ignores T1Mode");
	}

	// T-SR1 SR-9: flatByDue's reason text is ExitSession.FlatByDueReason, the flat-by wording of EXIT CLOSE.
	static void FlatByDueReasonText()
	{
		Check(ExitSession.FlatByDueReason(new ExitSession.FlatCutoff()) == "FLATBY", "a regular cutoff reasons FLATBY (EXIT CLOSE has no early-close suffix)");
		Check(ExitSession.FlatByDueReason(new ExitSession.FlatCutoff { EarlyReason = null }) == "FLATBY", "a null EarlyReason is a regular FLATBY");
		Check(ExitSession.FlatByDueReason(new ExitSession.FlatCutoff { EarlyReason = "" }) == "FLATBY", "an empty EarlyReason is a regular FLATBY");
		string gf = "Good Friday (abbreviated), session ends 08:15 CT";
		Check(ExitSession.FlatByDueReason(new ExitSession.FlatCutoff { EarlyReason = gf }) == "flat-by early close: " + gf,
			"an early close uses the same 'flat-by early close: ' + EarlyReason suffix EXIT CLOSE appends");
		Check((" - " + ExitSession.FlatByDueReason(new ExitSession.FlatCutoff { EarlyReason = gf })) == " - flat-by early close: Good Friday (abbreviated), session ends 08:15 CT",
			"EXIT CLOSE's flat-by suffix is ' - ' + FlatByDueReason");
	}

}
