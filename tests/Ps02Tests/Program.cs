using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

// Off-MC tests for PS-02 (specs/strategies/01-ps-02-balance-break-close.md Rev 1.6; batch-1 plan PS-02 check A):
// the acceptance / failed-break counters, levels, skips, the 50% split for q = 1 / 2 / 3, exit precedence, EX-05 / BookSpec
// trail monotonicity through GX BarExtreme host levels, and T1-SKIPPED. Long and short are checked separately.
static class Program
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
		Levels();
		Budget();
		BookSpecSkips();
		Destination();
		Ex05();
		BookSpecTrail();
		Clock();
		Inputs();
		Stratifiers();
		Split();
		Precedence();
		TrailMonotone();
		T1Skipped();
		Console.WriteLine("Ps02Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}

	static void Delta()
	{
		Check(Near(_Ps02Rules.Delta(Tick, 2.0, 2), 0.5), "delta: tick floor wins (2 ticks = 0.5 > 0.10 x 2.0)");
		Check(Near(_Ps02Rules.Delta(Tick, 8.0, 2), 0.8), "delta: ATR5 term wins (0.10 x 8.0 = 0.8 > 0.5)");
		Check(Near(_Ps02Rules.Delta(Tick, double.NaN, 3), 0.75), "delta: ATR5 not ready gives the tick floor");
	}

	static void Counters()
	{
		double vah = 5010, val = 5000, d = 0.5;
		foreach (int side in new[] { +1, -1 })
		{
			double beyond = side > 0 ? 5010.75 : 4999.25, atEdge = side > 0 ? 5010.5 : 4999.5, inside = 5005;
			int c = 0;
			c = _Ps02Rules.AcceptStep(c, side, beyond, vah, val, d); Check(c == 1, S(side) + " accept: a close beyond edge + delta counts");
			c = _Ps02Rules.AcceptStep(c, side, beyond, vah, val, d); Check(c == 2, S(side) + " accept: consecutive closes add");
			c = _Ps02Rules.AcceptStep(c, side, atEdge, vah, val, d); Check(c == 0, S(side) + " accept: a close at edge + delta (not beyond) resets");
			c = _Ps02Rules.AcceptStep(1, side, inside, vah, val, d); Check(c == 0, S(side) + " accept: a close inside value resets");
			int other = _Ps02Rules.AcceptStep(0, -side, beyond, vah, val, d); Check(other == 0, S(side) + " accept: the other side does not count this close");
			double back = side > 0 ? 5009.25 : 5000.75, notBack = side > 0 ? 5009.5 : 5000.5;
			int f = _Ps02Rules.FailStep(0, side, back, vah, val, d); Check(f == 1, S(side) + " failed break: a close back inside edge -/+ delta counts");
			f = _Ps02Rules.FailStep(f, side, back, vah, val, d); Check(f == 2, S(side) + " failed break: 2 consecutive closes reach FailCloses 2");
			f = _Ps02Rules.FailStep(f, side, notBack, vah, val, d); Check(f == 0, S(side) + " failed break: a close at edge - delta resets");
			// Re-entry into value fires the exit (batch-1 plan: "the failed-break exit fires on re-entry into value").
			int g = 0; foreach (double x in new[] { side > 0 ? 5012.0 : 4998.0, back, back }) g = _Ps02Rules.FailStep(g, side, x, vah, val, d);
			Check(g >= 2, S(side) + " failed break: two closes back in value after the break reach the exit count");
		}
	}

	static void Levels()
	{
		Check(Near(_Ps02Rules.StructuralStop(+1, 5010, 5000, 0.25), 5007.5) && Near(_Ps02Rules.StructuralStop(-1, 5010, 5000, 0.25), 5002.5), "stop: vah - 0.25 W / val + 0.25 W");
		Check(Near(_Ps02Rules.StructuralStop(+1, 5010, 5000, 0.30), 5007) && Near(_Ps02Rules.StructuralStop(-1, 5010, 5000, 0.30), 5003), "stop: BookSpec 0.30 W");
		Check(Near(_Ps02Rules.T1Level(+1, 5010, 5000, 1.0), 5020) && Near(_Ps02Rules.T1Level(-1, 5010, 5000, 1.0), 4990), "T1: vah + 1 W / val - 1 W");
		Check(Near(_Ps02Rules.Widen(5011, 5007.5, 14 * Tick), 5007.5), "L widen: a structural stop wider than the floor stays");
		Check(Near(_Ps02Rules.Widen(5011, 5009, 14 * Tick), 5011 - 3.5), "L widen: a tight stop widens to the 14-tick floor");
		Check(Near(_Ps02Rules.Widen(4999, 5001, 14 * Tick), 4999 + 3.5), "S widen: a tight stop widens to the 14-tick floor");
	}

	static void Budget()
	{
		// 2 x 3.5 pts x $50 = $350 vs 1% of $100k = $1000 -> trade; 2 x 12 pts = $1200 -> skip (never resize).
		Check(!_Ps02Rules.OverBudget(2, 5011, 5007.5, Bpv, 1000), "risk-budget: inside the budget trades");
		Check(_Ps02Rules.OverBudget(2, 5011, 4999, Bpv, 1000), "risk-budget: over the budget skips");
		Check(!_Ps02Rules.OverBudget(2, 5011, 5001, Bpv, 1000), "risk-budget: exactly at the budget trades (not >)");
	}

	static void BookSpecSkips()
	{
		Check(_Ps02Rules.BookSpecSkip(3.0, 2.0, Tick, 40) == null, "BookSpec: 0.30 W = 3 between ATR5 + 2 ticks and 1.5 x daily ATR trades");
		Check(_Ps02Rules.BookSpecSkip(2.25, 2.0, Tick, 40) == "noise", "BookSpec: 0.30 W < ATR5 + 2 ticks is noise");
		Check(_Ps02Rules.BookSpecSkip(61, 2.0, Tick, 40) == "too-wide", "BookSpec: 0.30 W > 1.5 x Atr20d is too-wide");
		Check(_Ps02Rules.BookSpecSkip(3.0, 2.0, Tick, double.NaN) == "too-wide", "BookSpec: no daily ATR yet skips (too-wide, as the port)");
	}

	static void Destination()
	{
		var c = new List<double> { 5015, 5030, 5024, double.NaN, 5021 };
		Check(Near(_Ps02Rules.NearestDestination(+1, 5020, c, Tick, 2), 5020.5), "L runner: nearest level above T1 (5021) - 2 ticks");
		Check(double.IsNaN(_Ps02Rules.NearestDestination(+1, 5020, new List<double> { 5020.25 }, Tick, 2)), "L runner: a level the offset pulls back to T1 is not used");
		var s = new List<double> { 4995, 4980, 4986 };
		Check(Near(_Ps02Rules.NearestDestination(-1, 4990, s, Tick, 2), 4986.5), "S runner: nearest level below T1 (4986) + 2 ticks");
		Check(double.IsNaN(_Ps02Rules.NearestDestination(-1, 4990, new List<double>(), Tick, 2)), "S runner: no level, trail only");
	}

	static void Ex05()
	{
		var entryBar = new DateTime(2024, 6, 3, 10, 5, 0);
		Check(_Ps02Rules.Ex05Pivot(+1, true, EPs02PivotLabel.HL, entryBar.AddMinutes(10), entryBar), "L EX-05: a confirmed HL after the entry bar moves the trail");
		Check(!_Ps02Rules.Ex05Pivot(+1, true, EPs02PivotLabel.Other, entryBar.AddMinutes(10), entryBar), "L EX-05: a low not labelled HL does not");
		Check(!_Ps02Rules.Ex05Pivot(+1, true, EPs02PivotLabel.HL, entryBar, entryBar), "L EX-05: an HL whose extreme is the entry bar does not");
		Check(!_Ps02Rules.Ex05Pivot(+1, false, EPs02PivotLabel.LH, entryBar.AddMinutes(10), entryBar), "L EX-05: a pivot high does not");
		Check(_Ps02Rules.Ex05Pivot(-1, false, EPs02PivotLabel.LH, entryBar.AddMinutes(10), entryBar), "S EX-05: a confirmed LH after the entry bar moves the trail");
		Check(!_Ps02Rules.Ex05Pivot(-1, true, EPs02PivotLabel.HL, entryBar.AddMinutes(10), entryBar), "S EX-05: a pivot low does not");
		Check(Near(_Ps02Rules.Ex05Candidate(+1, 5012, Tick), 5011.75) && Near(_Ps02Rules.Ex05Candidate(-1, 4998, Tick), 4998.25), "EX-05 candidate: pivot -/+ 1 tick");
	}

	static void BookSpecTrail()
	{
		Check(Near(_Ps02Rules.BookSpecTrail(+1, 5025, 10), 5020) && Near(_Ps02Rules.BookSpecTrail(-1, 4985, 10), 4990), "BookSpec trail: best 30m close -/+ 0.5 W");
		Check(_Ps02Rules.BookSpecBackInside(+1, 5009.75, 5010, 5000) && !_Ps02Rules.BookSpecBackInside(+1, 5010, 5010, 5000), "L BookSpec: a 30m close below vah is back inside");
		Check(_Ps02Rules.BookSpecBackInside(-1, 5000.25, 5010, 5000) && !_Ps02Rules.BookSpecBackInside(-1, 5000, 5010, 5000), "S BookSpec: a 30m close above val is back inside");
		Check(_Ps02Rules.ThirtyMinuteClose(new DateTime(2024, 6, 3, 10, 30, 0)) && _Ps02Rules.ThirtyMinuteClose(new DateTime(2024, 6, 3, 11, 0, 0)) && !_Ps02Rules.ThirtyMinuteClose(new DateTime(2024, 6, 3, 10, 35, 0)),
			"30m close: 5m bars closing on :00 / :30");
	}

	static void Clock()
	{
		Check(!_Ps02Rules.InWindow(new TimeSpan(9, 40, 0), 945, 1430) && _Ps02Rules.InWindow(new TimeSpan(9, 45, 0), 945, 1430)
			&& _Ps02Rules.InWindow(new TimeSpan(14, 30, 0), 945, 1430) && !_Ps02Rules.InWindow(new TimeSpan(14, 35, 0), 945, 1430), "entry window: signal close in [09:45, 14:30] ET");
		Check(_Ps02Rules.ValidHhmm(1555) && !_Ps02Rules.ValidHhmm(1560) && !_Ps02Rules.ValidHhmm(2400), "HHMM validation");
	}

	static List<string> Defaults()
	{
		return _Ps02Rules.Validate(3, 60, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 945, 1430, 1555, 2, 0, 1.0, 1.0, 10, 1);
	}

	static void Inputs()
	{
		Check(Defaults().Count == 0, "inputs: the spec defaults are valid");
		Check(_Ps02Rules.Validate(6, 60, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 945, 1430, 1555, 2, 0, 1.0, 1.0, 10, 1).Count == 1, "inputs: CompositeSessions 6 is invalid");
		Check(_Ps02Rules.Validate(3, 60, 3, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 945, 1430, 1555, 2, 0, 1.0, 1.0, 10, 1).Count == 1, "inputs: AcceptClosesLong 3 is invalid");
		Check(_Ps02Rules.Validate(3, 60, 2, 2, 0.30, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 945, 1430, 1555, 2, 0, 1.0, 1.0, 10, 1).Count == 1, "inputs: StopWidthWLong 0.30 is not a Primary value");
		Check(_Ps02Rules.Validate(3, 60, 2, 2, 0.25, 0.50, 0.93, 2, 2, 1.0, 1.5, 2, 2, 25, 25, 945, 1430, 1555, 2, 0, 1.0, 1.0, 10, 1).Count == 1, "inputs: TargetWShort is fixed at 1.0");
		Check(_Ps02Rules.Validate(3, 60, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 1430, 945, 1555, 2, 0, 1.0, 1.0, 10, 1).Count == 1, "inputs: start after end is invalid");
		Check(_Ps02Rules.Validate(3, 60, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 945, 1430, 1555, 0, 0, 1.0, 1.0, 10, 1).Count == 1, "inputs: Contracts 0 is invalid");
		Check(_Ps02Rules.Validate(3, 60, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 945, 1430, 1555, 2, 121, 1.5, 0, 10, 1).Count == 3, "inputs: NewsExitMinutes 121, RiskFractionPct 1.5 and MaxRiskPct 0 are invalid");
		Check(_Ps02Rules.Validate(3, 60, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 25, 25, 945, 1430, 1555, 2, -5, 1.0, 1.0, 10, 1).Count == 0, "inputs: a negative NewsExitMinutes means disabled");
	}

	static void Stratifiers()
	{
		var peaks = new List<double> { 5013, 4996 };
		Check(_Ps02Rules.NodeBeyond(+1, 5010, 10, peaks) && !_Ps02Rules.NodeBeyond(+1, 5010, 4, peaks), "L stratifier: node within 0.5 W above vah");
		Check(_Ps02Rules.NodeBeyond(-1, 5000, 10, peaks) && !_Ps02Rules.NodeBeyond(-1, 5000, 6, peaks), "S stratifier: node within 0.5 W below val");
		Check(_Ps02Rules.FlowOk(+1, 5006, 5005, 30, 25) && !_Ps02Rules.FlowOk(+1, 5004, 5005, 30, 25) && !_Ps02Rules.FlowOk(+1, 5006, 5005, 20, 25), "L flow: dev POC >= comp POC and share beyond >= VolBeyondPct");
		Check(_Ps02Rules.FlowOk(-1, 5004, 5005, 30, 25) && !_Ps02Rules.FlowOk(-1, 5006, 5005, 30, 25) && !_Ps02Rules.FlowOk(-1, 5004, 5005, double.NaN, 25), "S flow: dev POC <= comp POC; NaN share fails");
		Check(Near(_Ps02Rules.Median(new List<double> { 3, 1, 2 }), 2) && Near(_Ps02Rules.Median(new List<double> { 4, 1, 2, 3 }), 2.5) && double.IsNaN(_Ps02Rules.Median(new List<double>())), "Q1 median");
	}

	// ---- GX as PS-02 configures it (configureGx) ----

	static ExitSession Gx(double t1Points, ESingleLotMode single, int q, bool bookSpec = false)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.ScaleOutThenRunner;
		c.T1Mode = ET1Mode.Trigger;
		c.T1Unit = ETriggerUnit.Points;
		c.T1Value = t1Points;
		c.T1ScalePct = 50;
		c.FinalTargetUnit = ETriggerUnit.Points;
		c.FinalTargetValue = 0;
		c.SingleLotMode = single;
		c.BreakEven = bookSpec ? EBreakEven.AfterT1 : EBreakEven.Off;
		c.BreakEvenOffsetTicks = 0;
		c.TrailMode = ETrailMode.BarExtreme;
		c.TrailStart = q == 1 && single == ESingleLotMode.RunnerOnly ? ETrailStart.Immediately : ETrailStart.AfterT1;
		c.SessionExit = ESessionExit.FlatBy;
		c.FlatByHHMM = 1555;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar(double high, double low, double close, double trailLow = double.NegativeInfinity, double trailHigh = double.PositiveInfinity, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = trailLow, TrailHigh = trailHigh };
	}

	static ExitPosition Open(ExitSession e, int side, int q, double entry = 5011, double stop = double.NaN, double fill = double.NaN)
	{
		var p = new ExitPosition();
		if (double.IsNaN(stop)) stop = side > 0 ? 5007.5 : 5014.5;
		if (double.IsNaN(fill)) fill = entry;
		e.Open(p, side > 0, entry, stop, fill, stop, q, Tick, Bpv, 100000, side > 0 ? "PS02LE" : "PS02SE", new DateTime(2024, 6, 3, 10, 1, 0), 0);
		return p;
	}

	static void Split()
	{
		foreach (int side in new[] { +1, -1 })
		{
			foreach (int q in new[] { 1, 2, 3 })
			{
				var e = Gx(9, ESingleLotMode.ExitAtT1, q);
				var p = Open(e, side, q);
				int want = _Ps02Rules.T1Quantity(q, true);
				Check(p.T1Qty == want, S(side) + " split q=" + q + ": GX T1 qty " + p.T1Qty + " = floor(q / 2) (q=1 ExitAtT1: 1), expected " + want);
				Check(Near(p.T1Level, side > 0 ? 5020 : 5002), S(side) + " split q=" + q + ": T1 at the planned entry -/+ the T1 points (vah + 1 W)");
			}
			var r = Gx(9, ESingleLotMode.RunnerOnly, 1);
			var pr = Open(r, side, 1);
			Check(pr.T1Qty == 0 && _Ps02Rules.T1Quantity(1, false) == 0, S(side) + " split q=1 RunnerOnly: no T1 order");
			// PS02LT1 is half the position: q = 2 -> 1 at T1, the runner keeps 1.
			var e2 = Gx(9, ESingleLotMode.ExitAtT1, 2);
			var p2 = Open(e2, side, 2);
			var hit = side > 0 ? Bar(5020.5, 5012, 5020) : Bar(5010, 5001.5, 5002);
			var d = e2.Manage(p2, hit);
			Check(d.Reason == null && p2.T1Filled && p2.OpenQty == 1, S(side) + " q=2: T1 takes half, the runner stays open");
		}
	}

	static void Precedence()
	{
		foreach (int side in new[] { +1, -1 })
		{
			var e = Gx(9, ESingleLotMode.ExitAtT1, 2);
			var p = Open(e, side, 2);
			var b = Bar(side > 0 ? 5012 : 5010, side > 0 ? 5009 : 5013, side > 0 ? 5009.25 : 5012.75);
			b.Invalidate = true;
			Check(e.Manage(p, b).Reason == "INVALIDATE", S(side) + " failed break alone exits INVALIDATE (journal reason INVALIDATION)");
			var e1 = Gx(9, ESingleLotMode.ExitAtT1, 2); var p1 = Open(e1, side, 2);
			var bs = Bar(side > 0 ? 5012 : 5015, side > 0 ? 5007 : 5010, side > 0 ? 5008 : 5014); bs.Invalidate = true;
			Check(e1.Manage(p1, bs).Reason == "STOP", S(side) + " stop beats the failed break on the same bar");
			var e3 = Gx(9, ESingleLotMode.ExitAtT1, 2); var p3 = Open(e3, side, 2);
			var bf = Bar(side > 0 ? 5012 : 5013, side > 0 ? 5009 : 5010, side > 0 ? 5009.5 : 5012.5, double.NegativeInfinity, double.PositiveInfinity, 15, 55); bf.Invalidate = true;
			Check(e3.Manage(p3, bf).Reason == "FLATBY", S(side) + " flat-by beats the failed break");
			Check(ExitSession.Precedence(false, false, false, true, false, false, true, false, false, null) == "NEWS", "news beats the failed break");
			Check(ExitSession.Precedence(true, true, true, true, true, true, true, true, false, null) == "FLAT-BY-MM", "MM force-close first");
			Check(ExitSession.Precedence(false, false, true, true, true, false, true, false, false, "T1") == "T1", "target before news / flat-by / failed break");
		}
	}

	static void TrailMonotone()
	{
		foreach (int side in new[] { +1, -1 })
		{
			var e = Gx(9, ESingleLotMode.ExitAtT1, 2);
			var p = Open(e, side, 2);
			double stop0 = p.Stop;
			// Before T1 a host level does not move the stop (TrailStart AfterT1).
			var pre = side > 0 ? Bar(5014, 5012, 5013.5, 5012, double.PositiveInfinity) : Bar(5010, 5008, 5008.5, double.NegativeInfinity, 5010);
			e.Manage(p, pre);
			Check(Near(p.Stop, stop0) && !p.TrailOn, S(side) + " trail: nothing before T1");
			e.Manage(p, side > 0 ? Bar(5020.5, 5014, 5020) : Bar(5008, 5001.5, 5002));
			Check(p.T1Filled, S(side) + " trail: T1 fills");
			// No pivot yet: +/-Infinity is a no-op.
			double s1 = p.Stop;
			e.Manage(p, side > 0 ? Bar(5021, 5018, 5020.5) : Bar(5004, 5001, 5001.5));
			Check(Near(p.Stop, s1), S(side) + " trail: no structural level, no move");
			// A new HL (LH) pivot: stop = pivot -/+ 1 tick.
			double piv = side > 0 ? 5016 : 5006;
			var b1 = side > 0 ? Bar(5022, 5019, 5021, piv) : Bar(5003, 5000, 5001, double.NegativeInfinity, piv);
			e.Manage(p, b1);
			Check(Near(p.Stop, _Ps02Rules.Ex05Candidate(side, piv, Tick)), S(side) + " trail: EX-05 stop = pivot -/+ 1 tick (" + p.Stop + ")");
			// A looser pivot never loosens the stop.
			double loose = side > 0 ? 5014 : 5008;
			e.Manage(p, side > 0 ? Bar(5022, 5019, 5021, loose) : Bar(5003, 5000, 5001, double.NegativeInfinity, loose));
			Check(Near(p.Stop, _Ps02Rules.Ex05Candidate(side, piv, Tick)), S(side) + " trail: one way (a looser level is ignored)");
			// A candidate past the close sets TRAIL-THROUGH (the next bar exits).
			double through = side > 0 ? 5021.5 : 4999.75;
			var bt = side > 0 ? Bar(5022, 5020.5, 5021, through) : Bar(5000.75, 5000, 5000.25, double.NegativeInfinity, through);
			e.Manage(p, bt);
			Check(p.TrailThroughNext, S(side) + " trail: a level through the market sets TRAIL-THROUGH");
			// Tighten caps one tick inside the close.
			Check(Near(_Ps02Rules.Tighten(side, side > 0 ? 5000 : 5020, side > 0 ? 5010.9 : 5009.1, side > 0 ? 5011 : 5009, Tick), side > 0 ? 5010.75 : 5009.25), S(side) + " trail: capped one tick inside the close");
			// BookSpec: the host level is (best 30m close -/+ 0.5 W) +/- 1 tick, so GX lands on the BookSpec level; BE after T1 first.
			var bk = Gx(9, ESingleLotMode.ExitAtT1, 2, true);
			var pb = Open(bk, side, 2);
			bk.Manage(pb, side > 0 ? Bar(5020.5, 5014, 5020) : Bar(5008, 5001.5, 5002));
			Check(pb.BeDone && Near(pb.Stop, 5011), S(side) + " BookSpec: break-even at entry + 0 after T1");
			double lvl = _Ps02Rules.BookSpecTrail(side, side > 0 ? 5025 : 4997, 10);
			double host = side > 0 ? lvl + Tick : lvl - Tick;
			bk.Manage(pb, side > 0 ? Bar(5026, 5023, 5025, host) : Bar(4999, 4996, 4997, double.NegativeInfinity, host));
			Check(Near(pb.Stop, side > 0 ? Math.Max(5011, lvl) : Math.Min(5011, lvl)), S(side) + " BookSpec: stop = best 30m close -/+ 0.5 W (" + pb.Stop + ")");
		}
	}

	static void T1Skipped()
	{
		foreach (int side in new[] { +1, -1 })
		{
			var e = Gx(9, ESingleLotMode.ExitAtT1, 2);
			double fill = side > 0 ? 5020.5 : 5001.5;   // filled past the planned T1 (5020 / 5002)
			var p = Open(e, side, 2, 5011, double.NaN, fill);
			Check(p.T1Skipped && e.Log.Any(s => s.Contains("T1-SKIPPED")), S(side) + " T1-SKIPPED: a fill past T1 logs T1-SKIPPED and trails all");
			e.Manage(p, side > 0 ? Bar(5022, 5020, 5021) : Bar(5002, 5000, 5001));
			Check(p.TrailOn, S(side) + " T1-SKIPPED: the trail starts (AfterT1 counts a skipped T1)");
		}
	}
}
