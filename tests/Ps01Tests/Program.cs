using System;
using System.Collections.Generic;
using System.IO;
using PowerLanguage.Function;

// Off-MC spec-assertion and Check D2 tests for PS-01 (specs/strategies/02-ps-01-balance-break-pullback.md Rev 1.7;
// specs/batch1-full-spec-plan.md Check A & Check D2). Tests long and short sides separately across every rule.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	const double Tick = 0.25, Bpv = 50;

	static void Main()
	{
		Delta();
		Counters();
		HoldZoneAndTrigger();
		StopsAndCostFloor();
		TargetsAndDestinations();
		Ex05AndTrailMonotone();
		ScaleOutSplitAndSingleLot();
		BreakEvenAt1R();
		TargetModeVariants();
		T1Skipped();
		SameBarPrecedence();
		NewsExitWindowEdge();
		ClockAndEntryCutoff();
		AcceptFlowAndNodes();
		InputValidation();
		CheckD2BehavioralDiff();
		Ticks();
		Console.WriteLine("Ps01Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}

	static void Delta()
	{
		Check(Near(_Ps01Rules.Delta(Tick, 2.0, 2), 0.5), "delta: tick floor wins (2 ticks = 0.5 > 0.10 * 2.0)");
		Check(Near(_Ps01Rules.Delta(Tick, 8.0, 2), 0.8), "delta: ATR5 term wins (0.10 * 8.0 = 0.8 > 0.5)");
		Check(Near(_Ps01Rules.Delta(Tick, double.NaN, 3), 0.75), "delta: NaN ATR5 falls back to tick floor");
		Check(Near(_Ps01Rules.Delta(Tick, 0.0, 2), 0.5), "delta: 0 ATR5 falls back to tick floor");
	}

	static void Counters()
	{
		double vah = 5010, val = 5000, d = 0.5;
		foreach (int side in new[] { +1, -1 })
		{
			double beyond = side > 0 ? 5010.75 : 4999.25;
			double atEdge = side > 0 ? 5010.5 : 4999.5;
			double inside = 5005;
			int c = 0;
			c = _Ps01Rules.AcceptStep(c, side, beyond, vah, val, d); Check(c == 1, S(side) + " accept: close beyond edge +/- delta -> 1");
			c = _Ps01Rules.AcceptStep(c, side, beyond, vah, val, d); Check(c == 2, S(side) + " accept: consecutive closes -> 2");
			c = _Ps01Rules.AcceptStep(c, side, atEdge, vah, val, d); Check(c == 0, S(side) + " accept: close exactly at edge +/- delta resets");
			c = _Ps01Rules.AcceptStep(1, side, inside, vah, val, d); Check(c == 0, S(side) + " accept: close inside value resets");
			Check(_Ps01Rules.AcceptStep(0, -side, beyond, vah, val, d) == 0, S(side) + " accept: opposite side does not count");

			double back = side > 0 ? 5009.25 : 5000.75;
			double notBack = side > 0 ? 5009.5 : 5000.5;
			int f = _Ps01Rules.FailStep(0, side, back, vah, val, d); Check(f == 1, S(side) + " fail: 1 close back inside edge -/+ delta -> 1 (FailCloses default)");
			f = _Ps01Rules.FailStep(f, side, back, vah, val, d); Check(f == 2, S(side) + " fail: 2 consecutive closes -> 2");
			f = _Ps01Rules.FailStep(f, side, notBack, vah, val, d); Check(f == 0, S(side) + " fail: close at boundary resets");
		}
	}

	static void HoldZoneAndTrigger()
	{
		double vah = 5010, val = 5000; // W = 10
		double holdL = _Ps01Rules.HoldLevel(+1, vah, val, 0.25);
		double holdS = _Ps01Rules.HoldLevel(-1, vah, val, 0.25);
		Check(Near(holdL, 5007.5), "L hold zone: VAH - 0.25 * W = 5007.5");
		Check(Near(holdS, 5002.5), "S hold zone: VAL + 0.25 * W = 5002.5");
		Check(!_Ps01Rules.PullbackTooDeep(+1, 5007.5, 5012, holdL), "L hold zone: low == hold still holds");
		Check(_Ps01Rules.PullbackTooDeep(+1, 5007.25, 5012, holdL), "L hold zone: low < hold cancels (pullback-too-deep)");
		Check(!_Ps01Rules.PullbackTooDeep(-1, 4998, 5002.5, holdS), "S hold zone: high == hold still holds");
		Check(_Ps01Rules.PullbackTooDeep(-1, 4998, 5002.75, holdS), "S hold zone: high > hold cancels (pullback-too-deep)");

		Check(Near(_Ps01Rules.TriggerPrice(+1, 5012.5, 5010.0, Tick), 5012.75), "L trigger: confirming bar high + 1 tick");
		Check(Near(_Ps01Rules.TriggerPrice(-1, 4999.0, 4997.5, Tick), 4997.25), "S trigger: confirming bar low - 1 tick");
	}

	static void StopsAndCostFloor()
	{
		double poc = 5005.0, hl = 5009.0, lh = 5001.0;
		// Primary: BalancePoc
		Check(Near(_Ps01Rules.StructuralStop(+1, EPs01StopMode.BalancePoc, poc, hl, 1, Tick), 5004.75), "L BalancePoc stop: poc - 1 tick");
		Check(Near(_Ps01Rules.StructuralStop(-1, EPs01StopMode.BalancePoc, poc, lh, 1, Tick), 5005.25), "S BalancePoc stop: poc + 1 tick");
		Check(Near(_Ps01Rules.StructuralStop(+1, EPs01StopMode.BalancePoc, poc, hl, 3, Tick), 5004.25), "L BalancePoc stop: custom StopBufferTicksLong = 3");
		Check(Near(_Ps01Rules.StructuralStop(-1, EPs01StopMode.BalancePoc, poc, lh, 2, Tick), 5005.50), "S BalancePoc stop: custom StopBufferTicksShort = 2");
		// Variant: HlPivot
		Check(Near(_Ps01Rules.StructuralStop(+1, EPs01StopMode.HlPivot, poc, hl, 4, Tick), 5008.75), "L HlPivot stop: HL pivot - 1 tick (ignores StopBufferTicks)");
		Check(Near(_Ps01Rules.StructuralStop(-1, EPs01StopMode.HlPivot, poc, lh, 4, Tick), 5001.25), "S HlPivot stop: LH pivot + 1 tick (ignores StopBufferTicks)");
		// Cost floor widening (ES 14 ticks = 3.5 pts)
		Check(Near(_Ps01Rules.Widen(+1, 5012.0, 5004.75, 14 * Tick), 5004.75), "L widen: BalancePoc wider than 14-tick floor stays unchanged");
		Check(Near(_Ps01Rules.Widen(+1, 5012.0, 5009.75, 14 * Tick), 5008.50), "L widen: tight HlPivot stop widens to 14-tick floor");
		Check(Near(_Ps01Rules.Widen(-1, 4998.0, 5005.25, 14 * Tick), 5005.25), "S widen: BalancePoc wider than 14-tick floor stays unchanged");
		Check(Near(_Ps01Rules.Widen(-1, 4998.0, 5000.25, 14 * Tick), 5001.50), "S widen: tight LH stop widens to 14-tick floor");
		// Ettienne 2026-12-20 all-signals optionalCostFloor rule: floor = 0 leaves structural stop unchanged
		Check(Near(_Ps01Rules.Widen(+1, 5012.0, 5010.50, 0.0), 5010.50), "L widen: floor 0 (no cost row) leaves structural stop unchanged");
		Check(Near(_Ps01Rules.Widen(-1, 4998.0, 4999.50, 0.0), 4999.50), "S widen: floor 0 (no cost row) leaves structural stop unchanged");
	}

	static void TargetsAndDestinations()
	{
		double vah = 5010, val = 5000;
		Check(Near(_Ps01Rules.T1Level(+1, vah, val, 1.0), 5020.0), "L T1: VAH + 1.0 W = 5020");
		Check(Near(_Ps01Rules.T1Level(-1, vah, val, 1.0), 4990.0), "S T1: VAL - 1.0 W = 4990");

		// NearestDestination (Long)
		var candsL = new double[] { 5018.0, 5020.25, 5028.0, 5035.0 }; // 5018 <= T1; 5020.25 - 0.50 <= T1; 5028 - 0.50 = 5027.5 wins
		Check(Near(_Ps01Rules.NearestDestination(+1, 5020.0, candsL, Tick, 2), 5027.5), "L NearestDestination: picks nearest beyond T1 after 2-tick offset");
		Check(double.IsNaN(_Ps01Rules.NearestDestination(+1, 5020.0, new double[] { 5015, 5020.5 }, Tick, 2)), "L NearestDestination: NaN when offset pulls candidate to/behind T1");

		// NearestDestination (Short)
		var candsS = new double[] { 4992.0, 4989.75, 4982.0, 4970.0 };
		Check(Near(_Ps01Rules.NearestDestination(-1, 4990.0, candsS, Tick, 2), 4982.5), "S NearestDestination: picks nearest below T1 after +2-tick offset");
		Check(double.IsNaN(_Ps01Rules.NearestDestination(-1, 4990.0, new double[] { 4995, 4989.5 }, Tick, 2)), "S NearestDestination: NaN when none strictly below T1 after offset");

		// NextHvn (EX-01 0.75 R minimum)
		string skip;
		double hvnL = _Ps01Rules.NextHvnTarget(+1, 5012.0, 5004.0, new double[] { 5020.5 }, Tick, 2, out skip); // R = 8, 0.75R = 6, lvl = 5020.0 -> dist = 8 >= 6
		Check(skip == null && Near(hvnL, 5020.0), "L NextHvn: valid HVN >= 0.75 R accepted");
		double hvnCloseL = _Ps01Rules.NextHvnTarget(+1, 5012.0, 5004.0, new double[] { 5017.5 }, Tick, 2, out skip); // lvl = 5017.0 -> dist = 5 < 6
		Check(double.IsNaN(hvnCloseL) && skip == "hvn-too-close", "L NextHvn: HVN < 0.75 R skipped with hvn-too-close");
		double hvnNoneL = _Ps01Rules.NextHvnTarget(+1, 5012.0, 5004.0, new double[] { 5010.0 }, Tick, 2, out skip);
		Check(double.IsNaN(hvnNoneL) && skip == "no-hvn-target", "L NextHvn: no HVN above entry skipped with no-hvn-target");

		double hvnS = _Ps01Rules.NextHvnTarget(-1, 4998.0, 5006.0, new double[] { 4989.5 }, Tick, 2, out skip); // R = 8, lvl = 4990.0 -> dist = 8 >= 6
		Check(skip == null && Near(hvnS, 4990.0), "S NextHvn: valid HVN >= 0.75 R accepted");
		double hvnCloseS = _Ps01Rules.NextHvnTarget(-1, 4998.0, 5006.0, new double[] { 4992.5 }, Tick, 2, out skip); // lvl = 4993.0 -> dist = 5 < 6
		Check(double.IsNaN(hvnCloseS) && skip == "hvn-too-close", "S NextHvn: HVN < 0.75 R skipped with hvn-too-close");
	}

	static ExitSession MakeGx(bool longSide, double entry, double stop, double t1, double dest, int qty,
		ETargetMode targetMode, EBreakEven beMode, double beR, ETrailMode trailMode, ETrailStart trailStart, ESingleLotMode singleLot, int newsExitMin, out ExitPosition pos)
	{
		var cfg = new ExitConfig
		{
			Embedded = true, Id = "PS01",
			InitialStop = EInitialStop.EntryProvided,
			TargetMode = targetMode,
			T1Mode = ET1Mode.Trigger, T1Unit = ETriggerUnit.Points, T1Value = double.IsNaN(t1) ? 0 : Math.Abs(t1 - entry), T1ScalePct = 0.5,
			FinalTargetUnit = ETriggerUnit.Points, FinalTargetValue = double.IsNaN(dest) ? 0 : Math.Abs(dest - entry),
			SingleLotMode = singleLot,
			BreakEven = beMode, BreakEvenUnit = ETriggerUnit.RMultiple, BreakEvenValue = beR, BreakEvenOffsetTicks = 0,
			TrailMode = trailMode, TrailStart = trailStart,
			SessionExit = ESessionExit.FlatBy, FlatByHHMM = 1555,
			NewsExitMinutes = newsExitMin, ExitControl = EExitControl.None
		};
		var s = new ExitSession { Config = cfg };
		var mkt = new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, EntryStop = stop, BarKind = EGxBarKind.Minute, BarMinutes = 5 };
		s.Start(mkt);
		double widened = s.InitialStop(longSide, entry, mkt);
		pos = new ExitPosition();
		s.Open(pos, longSide, entry, widened, entry, widened, qty, Tick, Bpv, 100000, longSide ? "PS01LE" : "PS01SE", new DateTime(2024, 6, 3, 10, 15, 0), 0);
		return s;
	}

	static void Ex05AndTrailMonotone()
	{
		DateTime entryT = new DateTime(2024, 6, 3, 10, 15, 0);
		DateTime before = new DateTime(2024, 6, 3, 10, 10, 0);
		DateTime after = new DateTime(2024, 6, 3, 10, 25, 0);

		Check(!_Ps01Rules.Ex05Pivot(+1, true, EPs01PivotLabel.HL, before, entryT), "L EX-05: pre-entry HL rejected");
		Check(!_Ps01Rules.Ex05Pivot(+1, true, EPs01PivotLabel.HL, entryT, entryT), "L EX-05: entry-bar HL rejected");
		Check(_Ps01Rules.Ex05Pivot(+1, true, EPs01PivotLabel.HL, after, entryT), "L EX-05: post-entry HL accepted");
		Check(!_Ps01Rules.Ex05Pivot(+1, true, EPs01PivotLabel.Other, after, entryT), "L EX-05: non-HL low rejected");
		Check(_Ps01Rules.Ex05Pivot(-1, false, EPs01PivotLabel.LH, after, entryT), "S EX-05: post-entry LH accepted");
		Check(!_Ps01Rules.Ex05Pivot(-1, true, EPs01PivotLabel.HL, after, entryT), "S EX-05: HL rejected on short");

		Check(Near(_Ps01Rules.Tighten(+1, 5010.0, 5012.0, 5015.0, Tick), 5012.0), "L tighten: raises stop");
		Check(Near(_Ps01Rules.Tighten(+1, 5012.0, 5011.0, 5015.0, Tick), 5012.0), "L tighten: never loosens");
		Check(Near(_Ps01Rules.Tighten(+1, 5010.0, 5015.0, 5014.0, Tick), 5013.75), "L tighten: capped 1 tick below close");
		Check(Near(_Ps01Rules.Tighten(-1, 4990.0, 4988.0, 4985.0, Tick), 4988.0), "S tighten: lowers stop");
		Check(Near(_Ps01Rules.Tighten(-1, 4988.0, 4989.0, 4985.0, Tick), 4988.0), "S tighten: never raises");
		Check(Near(_Ps01Rules.Tighten(-1, 4990.0, 4985.0, 4986.0, Tick), 4986.25), "S tighten: capped 1 tick above close");

		// GX BarExtreme monotonicity after T1 (Long & Short)
		foreach (int side in new[] { +1, -1 })
		{
			bool lng = side > 0;
			double entry = lng ? 5012.0 : 4998.0;
			double stop = lng ? 5004.75 : 5005.25;
			double t1 = lng ? 5020.0 : 4990.0;
			double dest = lng ? 5030.0 : 4980.0;
			ExitPosition pos;
			ExitSession gx = MakeGx(lng, entry, stop, t1, dest, 2, ETargetMode.ScaleOutThenRunner, EBreakEven.AtTrigger, 1.0, ETrailMode.BarExtreme, ETrailStart.AfterT1, ESingleLotMode.ExitAtT1, 0, out pos);

			// Hit T1 (2 -> 1)
			var b1 = new ExitBar { High = lng ? 5020.5 : 4995.0, Low = lng ? 5014.0 : 4989.5, Close = lng ? 5020.0 : 4990.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 30, 0), BarMinutes = 5, TrailLow = lng ? 5014.0 : double.NegativeInfinity, TrailHigh = lng ? double.PositiveInfinity : 4995.0 };
			gx.Manage(pos, b1);
			gx.ConfirmReduced(pos, 1, Bpv);
			Check(pos.T1Filled && pos.TrailOn, S(side) + " GX runner: T1 filled enables EX-05 trail");

			// New HL/LH tightens stop
			double pv1 = lng ? 5018.0 : 4992.0;
			var b2 = new ExitBar { High = lng ? 5024.0 : 4993.0, Low = lng ? 5018.0 : 4986.0, Close = lng ? 5023.0 : 4987.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 40, 0), BarMinutes = 5, TrailLow = lng ? pv1 : double.NegativeInfinity, TrailHigh = lng ? double.PositiveInfinity : pv1 };
			gx.Manage(pos, b2);
			double s1 = pos.Stop;
			Check(lng ? s1 >= pv1 - Tick - 1e-8 : s1 <= pv1 + Tick + 1e-8, S(side) + " GX EX-05 trail moved stop to new pivot +/- 1 tick");

			// Looser pivot must NOT loosen stop
			double pv2 = lng ? 5015.0 : 4995.0;
			var b3 = new ExitBar { High = lng ? 5024.0 : 4993.0, Low = lng ? 5019.0 : 4986.0, Close = lng ? 5022.0 : 4988.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 45, 0), BarMinutes = 5, TrailLow = lng ? pv2 : double.NegativeInfinity, TrailHigh = lng ? double.PositiveInfinity : pv2 };
			gx.Manage(pos, b3);
			Check(Near(pos.Stop, s1), S(side) + " GX EX-05 trail is strictly monotone (never loosens)");
		}
	}

	static void ScaleOutSplitAndSingleLot()
	{
		Check(_Ps01Rules.T1Quantity(0, true) == 0, "split: q=0 -> 0");
		Check(_Ps01Rules.T1Quantity(1, true) == 1 && _Ps01Rules.T1Quantity(1, false) == 0, "split: q=1 -> 1 (ExitAtT1) / 0 (RunnerOnly)");
		Check(_Ps01Rules.T1Quantity(2, true) == 1 && _Ps01Rules.T1Quantity(3, true) == 1 && _Ps01Rules.T1Quantity(4, true) == 2 && _Ps01Rules.T1Quantity(5, true) == 2, "split: floor(q/2) for q=2..5");

		// Verify GX RunnerOnly on q=1 starts trail immediately and sends no T1
		ExitPosition pos;
		ExitSession gx = MakeGx(true, 5012.0, 5004.75, 5020.0, 5030.0, 1, ETargetMode.ScaleOutThenRunner, EBreakEven.AtTrigger, 1.0, ETrailMode.BarExtreme, ETrailStart.Immediately, ESingleLotMode.RunnerOnly, 0, out pos);
		var bar = new ExitBar { High = 5015.0, Low = 5011.0, Close = 5014.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 20, 0), BarMinutes = 5, TrailLow = 5011.0, TrailHigh = double.PositiveInfinity };
		ExitDecision d = gx.Manage(pos, bar);
		Check(!d.SendT1 && gx.FinalOn && Near(pos.FinalLevel, 5030.0) && pos.TrailOn, "q=1 RunnerOnly: no T1 limit, runner limit active, trail on immediately");
	}

	static void BreakEvenAt1R()
	{
		foreach (int side in new[] { +1, -1 })
		{
			bool lng = side > 0;
			double entry = lng ? 5012.0 : 4998.0;
			double stop = lng ? 5007.0 : 5003.0; // R = 5.0 pts
			double t1 = lng ? 5025.0 : 4985.0;   // beyond +1R so BE fires before T1
			ExitPosition pos;
			ExitSession gx = MakeGx(lng, entry, stop, t1, double.NaN, 2, ETargetMode.ScaleOutThenRunner, EBreakEven.AtTrigger, 1.0, ETrailMode.BarExtreme, ETrailStart.AfterT1, ESingleLotMode.ExitAtT1, 0, out pos);

			// Bar reaches +0.8 R -> no BE yet
			var b1 = new ExitBar { High = lng ? 5016.0 : 4999.0, Low = lng ? 5011.0 : 4994.0, Close = lng ? 5015.0 : 4995.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 20, 0), BarMinutes = 5, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity };
			gx.Manage(pos, b1);
			Check(!pos.BeDone && Near(pos.Stop, stop), S(side) + " BE: below +1 R keeps initial stop");

			// Bar reaches +1.0 R -> BE fires, stop moves to entry + 0 ticks
			var b2 = new ExitBar { High = lng ? 5017.0 : 4999.0, Low = lng ? 5014.0 : 4993.0, Close = lng ? 5017.0 : 4993.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 25, 0), BarMinutes = 5, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity };
			gx.Manage(pos, b2);
			Check(pos.BeDone && Near(pos.Stop, entry), S(side) + " BE: at +1 R moves stop to entry + 0 ticks");
		}
	}

	static void TargetModeVariants()
	{
		// NextHvn -> GX SingleTarget uses FinalTargetValue (no T1 scale-out, no trail)
		ExitPosition pHvn;
		ExitSession gxHvn = MakeGx(true, 5012.0, 5004.75, double.NaN, 5022.0, 2, ETargetMode.SingleTarget, EBreakEven.AtTrigger, 1.0, ETrailMode.None, ETrailStart.AfterT1, ESingleLotMode.ExitAtT1, 0, out pHvn);
		var bar = new ExitBar { High = 5015.0, Low = 5011.0, Close = 5014.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 20, 0), BarMinutes = 5, TrailLow = 5011.0, TrailHigh = double.PositiveInfinity };
		ExitDecision dHvn = gxHvn.Manage(pHvn, bar);
		Check(!dHvn.SendT1 && gxHvn.FinalOn && Near(pHvn.FinalLevel, 5022.0), "NextHvn mode: GX SingleTarget sends full-position Final limit at HVN - offset");

		// TrailEx05 -> GX TargetMode.None, trail starts immediately
		ExitPosition pTr;
		ExitSession gxTr = MakeGx(true, 5012.0, 5004.75, double.NaN, double.NaN, 2, ETargetMode.None, EBreakEven.AtTrigger, 1.0, ETrailMode.BarExtreme, ETrailStart.Immediately, ESingleLotMode.ExitAtT1, 0, out pTr);
		ExitDecision dTr = gxTr.Manage(pTr, bar);
		Check(!dTr.SendT1 && !gxTr.FinalOn && pTr.TrailOn, "TrailEx05 mode: no fixed target limits, EX-05 trail active immediately");
	}

	static void T1Skipped()
	{
		// Gap fill at or beyond planned T1 -> GX logs T1-SKIPPED Info line and trails entire position
		var cfg = new ExitConfig
		{
			Embedded = true, Id = "PS01",
			InitialStop = EInitialStop.EntryProvided,
			TargetMode = ETargetMode.ScaleOutThenRunner,
			T1Mode = ET1Mode.Trigger, T1Unit = ETriggerUnit.Points, T1Value = 8.0, T1ScalePct = 0.5,
			FinalTargetUnit = ETriggerUnit.Points, FinalTargetValue = 0,
			SingleLotMode = ESingleLotMode.ExitAtT1,
			BreakEven = EBreakEven.AtTrigger, BreakEvenUnit = ETriggerUnit.RMultiple, BreakEvenValue = 1.0, BreakEvenOffsetTicks = 0,
			TrailMode = ETrailMode.BarExtreme, TrailStart = ETrailStart.AfterT1,
			SessionExit = ESessionExit.FlatBy, FlatByHHMM = 1555, ExitControl = EExitControl.None
		};
		var gx = new ExitSession { Config = cfg };
		var mkt = new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, EntryStop = 5004.75, BarKind = EGxBarKind.Minute, BarMinutes = 5 };
		gx.Start(mkt);
		var pos = new ExitPosition();
		// Planned entry 5012 -> planned T1 5020; actual gap fill 5020.5 >= 5020!
		gx.Open(pos, true, 5012.0, 5004.75, 5020.5, 5013.25, 2, Tick, Bpv, 100000, "PS01LE", new DateTime(2024, 6, 3, 10, 15, 0), 0);
		bool hasLine = false;
		foreach (string l in gx.Log) if (l.Contains("T1-SKIPPED") && l.Contains("action(trail-all)")) hasLine = true;
		Check(pos.T1Skipped && pos.TrailOn && pos.T1Qty == 0 && hasLine, "T1-SKIPPED: gap fill beyond T1 emits Info line and trails whole position");
	}

	static void SameBarPrecedence()
	{
		// Spec 02 §5: if invalidation close and BE trigger happen on the same bar, invalidation exit wins.
		ExitPosition pos;
		ExitSession gx = MakeGx(true, 5012.0, 5007.0, 5025.0, double.NaN, 2, ETargetMode.ScaleOutThenRunner, EBreakEven.AtTrigger, 1.0, ETrailMode.BarExtreme, ETrailStart.AfterT1, ESingleLotMode.ExitAtT1, 0, out pos);
		var bar = new ExitBar { High = 5018.0, Low = 5008.0, Close = 5009.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 10, 25, 0), BarMinutes = 5, Invalidate = true, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity };
		ExitDecision d = gx.Manage(pos, bar);
		Check(d.Reason == "INVALIDATE", "precedence: invalidation close beats BE trigger on the same bar");

		// News exit beats invalidation on the same bar
		ExitPosition pos2;
		ExitSession gx2 = MakeGx(true, 5012.0, 5007.0, 5025.0, double.NaN, 2, ETargetMode.ScaleOutThenRunner, EBreakEven.AtTrigger, 1.0, ETrailMode.BarExtreme, ETrailStart.AfterT1, ESingleLotMode.ExitAtT1, 5, out pos2);
		var bar2 = new ExitBar { High = 5015.0, Low = 5010.0, Close = 5009.0, Tick = Tick, Bpv = Bpv, TimeEt = new DateTime(2024, 6, 3, 13, 55, 0), BarMinutes = 5, MinutesToNews = 8.0, Invalidate = true, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity };
		ExitDecision d2 = gx2.Manage(pos2, bar2);
		Check(d2.Reason == "NEWS", "precedence: NEWS exit beats invalidation on the same bar");
	}

	static void NewsExitWindowEdge()
	{
		// Spec 02 §12: MinutesTo = N + B is NOT reached; N + B - eps IS reached; 0 is NOT reached; N = 0 is off.
		Check(!_Ps01Rules.InNewsExitWindow(10.0, 5, 5), "news window edge: MinutesTo == N + B (10) is NOT reached");
		Check(_Ps01Rules.InNewsExitWindow(9.99, 5, 5), "news window edge: MinutesTo == N + B - eps (9.99) IS reached");
		Check(!_Ps01Rules.InNewsExitWindow(0.0, 5, 5), "news window edge: MinutesTo == 0 is NOT reached");
		Check(!_Ps01Rules.InNewsExitWindow(-1.0, 5, 5), "news window edge: MinutesTo < 0 is NOT reached");
		Check(!_Ps01Rules.InNewsExitWindow(3.0, 0, 5), "news window edge: NewsExitMinutes == 0 is off");
		Check(!_Ps01Rules.InNewsExitWindow(double.NaN, 5, 5), "news window edge: NaN MinutesTo is false");
	}

	static void ClockAndEntryCutoff()
	{
		Check(_Ps01Rules.InWindow(new TimeSpan(9, 45, 0), 945, 1430), "clock: 09:45 ET in [945, 1430]");
		Check(_Ps01Rules.InWindow(new TimeSpan(14, 30, 0), 945, 1430), "clock: 14:30 ET in [945, 1430]");
		Check(!_Ps01Rules.InWindow(new TimeSpan(9, 44, 0), 945, 1430), "clock: 09:44 ET before window");
		Check(!_Ps01Rules.InWindow(new TimeSpan(14, 31, 0), 945, 1430), "clock: 14:31 ET past window");

		Func<DateTime, ExitSession.FlatDay> cme = d => d == new DateTime(2024, 11, 29) ? new ExitSession.FlatDay { EndHhmm = 1215, Reason = "Early close 12:15 CT" } : ExitSession.FlatDay.Regular;
		DateTime reg = ExitSession.CutoffFor(new DateTime(2024, 11, 27), 1455, cme(new DateTime(2024, 11, 27))).At.AddMinutes(-25);
		Check(!ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 28, 0), TimeSpan.FromMinutes(1), reg)
			&& ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 29, 0), TimeSpan.FromMinutes(1), reg), "cutoff: regular day blocks 14:29 CT 1m bar");
		DateTime early = ExitSession.CutoffFor(new DateTime(2024, 11, 29), 1455, cme(new DateTime(2024, 11, 29))).At.AddMinutes(-25);
		Check(!ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 11, 43, 0), TimeSpan.FromMinutes(1), early)
			&& ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 11, 44, 0), TimeSpan.FromMinutes(1), early), "cutoff: early-close day shifts cutoff automatically");
	}

	static void AcceptFlowAndNodes()
	{
		Check(_Ps01Rules.FlowOk(+1, 5006, 5005, 0.25, 0.25), "L flow: devPoc >= compPoc and share >= 0.25 passes");
		Check(!_Ps01Rules.FlowOk(+1, 5004, 5005, 0.40, 0.25), "L flow: devPoc < compPoc fails");
		Check(!_Ps01Rules.FlowOk(+1, 5006, 5005, 0.24, 0.25), "L flow: share < 0.25 fails");
		Check(_Ps01Rules.FlowOk(-1, 5004, 5005, 0.30, 0.25), "S flow: devPoc <= compPoc and share >= 0.25 passes");
		Check(!_Ps01Rules.FlowOk(-1, 5006, 5005, 0.30, 0.25), "S flow: devPoc > compPoc fails");
		Check(_Ps01Rules.NodeBeyond(+1, 5010, 10, new double[] { 5015 }) && !_Ps01Rules.NodeBeyond(+1, 5010, 10, new double[] { 5025 }), "L NodeBeyond within 1 W");
		Check(_Ps01Rules.NodeBeyond(-1, 5000, 10, new double[] { 4995 }) && !_Ps01Rules.NodeBeyond(-1, 5000, 10, new double[] { 4985 }), "S NodeBeyond within 1 W");
	}

	static void InputValidation()
	{
		// Default primary inputs: 0 errors
		var ok = _Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, 25);
		Check(ok.Count == 0, "validate: spec primary defaults pass");
		Check(_Ps01Rules.Validate(5, 0.6, 1, 3, 1, 4, 0.25, 0.25, 0, 4, 1.0, 1.0, 0, 8, 0.0, 2.0, 1, 3, 0.25, 0.25, 945, 1430, 1555, 5, 0.05, 0.1, 0.01, 0).Count == 0, "validate: boundary values pass (including BreakEvenR = 0 off)");
		Check(_Ps01Rules.Validate(4, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "validate: CompositeSessions = 4 rejected");
		Check(_Ps01Rules.Validate(3, 60.0, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "validate: BalanceOverlapPct = 60 (non-fraction) rejected");
		Check(_Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 25.0, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "validate: VolBeyondPct = 25 (non-fraction) rejected");
		Check(_Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 1.5, 0.1, 0.01, 25).Count > 0, "validate: RiskPct > 1 rejected");
		Check(_Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 0.0, 0.1, 0.01, 25).Count > 0, "validate: RiskPct == 0 rejected");
		Check(_Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 5, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "validate: StopBufferTicks > 4 rejected");
		Check(_Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 9, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "validate: DestOffsetTicks > 8 rejected");
		Check(_Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, -0.5, 1.0, 1, 1, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "validate: BreakEvenR < 0 rejected");
		Check(_Ps01Rules.Validate(3, 0.6, 2, 2, 2, 2, 0.25, 0.25, 1, 1, 1.0, 1.0, 2, 2, 1.0, 1.0, 1, 1, 0.25, 0.25, 1430, 945, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "validate: EntryStart >= EntryEnd rejected");
	}

	// Check D2: verify every deliberate spec-driven difference vs the pre-rebuild Example 26 sandbox port.
	static void CheckD2BehavioralDiff()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "_PS_01_BalanceBreakPullback.cs"));
		// D2-1: Delta now includes 0.10 * ATR5 instead of fixed 2 ticks
		Check(Near(_Ps01Rules.Delta(Tick, 10.0, 2), 1.0) && !Near(_Ps01Rules.Delta(Tick, 10.0, 2), 2 * Tick), "D2-1: delta = max(minTicks*tick, 0.10*ATR5) widens above fixed 2 ticks when ATR5 > 5");
		// D2-2: StopMode default is BalancePoc (comp.poc -/+ StopBufferTicks), while HlPivot retains Example 26 parity
		Check(src.Contains("StopMode = EStopMode.BalancePoc;") && !Near(_Ps01Rules.StructuralStop(+1, EPs01StopMode.BalancePoc, 5005, 5009, 1, Tick), _Ps01Rules.StructuralStop(+1, EPs01StopMode.HlPivot, 5005, 5009, 1, Tick)),
			"D2-2: primary stop moved from HlPivot to BalancePoc (HlPivot kept as variant)");
		// D2-3: Exits migrated from local sendExits() single 1.0 W limit to embedded GX ScaleOutThenRunner (50% T1 + runner + EX-05 trail)
		Check(!src.Contains("bool sendExits()") && src.Contains("exitPlan(") && src.Contains("exitBar()") && src.Contains("T1ScalePct = 0.5"),
			"D2-3: exits migrated from local sendExits() to embedded GX ScaleOutThenRunner 50% + runner + EX-05 trail");
		// D2-4: Pending stop bug fixed (PR #231 §14 item 7: old port never set m_resting.On = true; full-spec resends on every closed Data1 bar & calls proposeSize every pending bar)
		Check(!src.Contains("m_resting") && src.Contains("if (m_side > 0) { if (hostGate(true)) m_leStp.Send(m_trigger, q); }") && src.Contains("int q = proposeSize(m_side, m_trigger, m_structuralStop, m_widened);"),
			"D2-4: pending entry stop re-sent on every closed Data1 bar with M-PORT proposeSize arming");
		// D2-5: News blackout + NewsExitMinutes wired (absent in port)
		Check(src.Contains("EventConfig.enabled = true;") && src.Contains("EventBlackout") && src.Contains("NewsExitMinutes"),
			"D2-5: EventCalendar tier-1 blackout (-2/+10) and NewsExitMinutes wired");
		// D2-6: Both PS01 (accepted break) and PS01-HL (armed trigger) signal tags emitted (absent in port)
		Check(src.Contains("logSignal(\"PS01\"") && src.Contains("logSignal(\"PS01-HL\""),
			"D2-6: logSignal tags PS01 and PS01-HL emitted for cohort comparison vs PS-02");
		// D2-7: optionalCostFloor(1) resolved once at startup via m_floorResolved (Ettienne 2026-12-20)
		Check(src.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !src.Contains("requireCostFloor("),
			"D2-7: optionalCostFloor(1) resolved once per run via m_floorResolved");
		// D2-8: Protected inheritor hooks preserved for _A2_15_LegSkew and _TS_04_CLGCPit
		Check(src.Contains("protected DateTime m_acceptTime") && src.Contains("protected virtual bool legSkewAllows(int side)"),
			"D2-8: protected m_acceptTime and legSkewAllows preserved for inheritors");
	}
}
