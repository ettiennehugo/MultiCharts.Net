using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

// Off-MC tests for PS-02 (specs/strategies/01-ps-02-balance-break-close.md Rev 1.6; batch-1 plan PS-02 check A):
// the acceptance / failed-break counters, levels, skips, the 50% split for q = 1 / 2 / 3, exit precedence, EX-05 / BookSpec
// trail monotonicity through GX BarExtreme host levels, and T1-SKIPPED. Long and short are checked separately.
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
		Levels();
		Sizing();
		EntryCutoff();
		BalanceOverlap();
		BookSpecSkips();
		Destination();
		Ex05();
		BookSpecTrail();
		Clock();
		Inputs();
		MechanicsStopWidth();
		Stratifiers();
		Split();
		Precedence();
		TrailMonotone();
		T1Skipped();
		MinT1RMultiple();
		RiskSizedScaleOut();
		Ticks();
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
		// Ettienne 2026-12-20 (all signals): a symbol with no cost row gets floor 0 from optionalCostFloor; the structural stop stays as it is
		Check(Near(_Ps02Rules.Widen(5011, 5009, 0 * Tick), 5009) && Near(_Ps02Rules.Widen(4999, 5001, 0 * Tick), 5001), "L/S widen: floor 0 (no cost row) leaves the structural stop unchanged");
	}

	static void Sizing()
	{
		// ES-like: BPV 50, $100k, 1% = $1000 at risk. Widened stop 3.5 pts = $175 -> floor(5.71) = 5; 12 pts = $600 -> 1; 25 pts = $1250 -> 0.
		Check(_Ps02Rules.RiskQty(100000, 0.01, 5011, 5007.5, Bpv) == 5, "sizing: 3.5-pt stop, $100k, 1% -> floor(1000 / 175) = 5");
		Check(_Ps02Rules.RiskQty(100000, 0.01, 5011, 4999, Bpv) == 1, "sizing: 12-pt stop -> floor(1000 / 600) = 1");
		Check(_Ps02Rules.RiskQty(100000, 0.01, 5011, 4986, Bpv) == 0, "sizing: 25-pt stop -> 0 (skip 'size 0 (risk too small for stop)')");
		Check(_Ps02Rules.RiskQty(100000, 0.01, 4999, 5002.5, Bpv) == 5, "S sizing: the same distance short");
		Check(_Ps02Rules.RiskQty(100000, 0.01, 5011, 5010.75, Bpv) == 80, "sizing: a tight 1-tick stop is not capped (floor(1000 / 12.5) = 80)");
		Check(_Ps02Rules.RiskQty(10000000, 0.01, 5011, 5007.5, Bpv) == 571, "sizing: a large account is not capped (floor(100000 / 175) = 571)");
		Check(_Ps02Rules.RiskQty(100000, 0.02, 5011, 5007.5, Bpv) == 11, "sizing: 2% -> floor(2000 / 175) = 11");
		Check(_Ps02Rules.RiskQty(0, 0.01, 5011, 5007.5, Bpv) == 0 && _Ps02Rules.RiskQty(100000, 0, 5011, 5007.5, Bpv) == 0 && _Ps02Rules.RiskQty(100000, 0.01, 5011, 5011, Bpv) == 0, "sizing: no equity, no risk percent or a zero stop gives 0");
		Check(_Ps02Rules.RiskQty(100000, 0.01, 5011, 5007.5, Bpv) * 3.5 * Bpv <= 1000 && (_Ps02Rules.RiskQty(100000, 0.01, 5011, 5007.5, Bpv) + 1) * 3.5 * Bpv > 1000, "sizing: the risk never exceeds the percent and is the largest whole quantity that fits");
	}

	// NoEntryMinutesBeforeFlat = 25 against the date-aware flat-by cutoff, as the host evaluates it (gxPastFlatCutoff = EntryBlocked at CutoffFor - N).
	static void EntryCutoff()
	{
		Func<DateTime, ExitSession.FlatDay> cme = d => d == new DateTime(2024, 11, 29) ? new ExitSession.FlatDay { EndHhmm = 1215, Reason = "Day after Thanksgiving, session ends 12:15 CT" } : ExitSession.FlatDay.Regular;
		TimeSpan m5 = TimeSpan.FromMinutes(1);
		DateTime reg = ExitSession.CutoffFor(new DateTime(2024, 11, 27), 1455, cme(new DateTime(2024, 11, 27))).At.AddMinutes(-25);
		Check(reg == new DateTime(2024, 11, 27, 14, 30, 0), "cutoff: regular day flat-by 14:55 CT (15:55 ET) minus 25 = 14:30 CT (15:30 ET)");
		Check(!ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 28, 0), m5, reg) && ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 29, 0), m5, reg), "cutoff: the last sending 1m bar is 14:28 CT (fills 14:29)");
		DateTime early = ExitSession.CutoffFor(new DateTime(2024, 11, 29), 1455, cme(new DateTime(2024, 11, 29))).At.AddMinutes(-25);
		Check(early == new DateTime(2024, 11, 29, 11, 45, 0), "cutoff: an early close (12:15 CT) moves it automatically: 12:10 - 25 = 11:45 CT (12:45 ET)");
		Check(!ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 11, 43, 0), m5, early) && ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 11, 44, 0), m5, early), "cutoff: early-close day, the last sending 1m bar is 11:43 CT");
		Check(ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 11, 40, 0), TimeSpan.FromMinutes(5), early) && !ExitSession.EntryBlocked(new DateTime(2024, 11, 29, 11, 35, 0), TimeSpan.FromMinutes(5), early), "cutoff: on 5m bars the 11:40 CT bar is blocked");
		DateTime off = ExitSession.CutoffFor(new DateTime(2024, 11, 27), 1455, cme(new DateTime(2024, 11, 27))).At;
		Check(!ExitSession.EntryBlocked(new DateTime(2024, 11, 27, 14, 30, 0), m5, off), "cutoff: NoEntryMinutesBeforeFlat = 0 only blocks at the flat-by cutoff itself");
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
		return _Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01);
	}

	static void Inputs()
	{
		Check(Defaults().Count == 0, "inputs: the spec defaults are valid");
		Check(!_Ps02Rules.DefaultEntropyFilter, "inputs: EntropyFilter default is off (Ettienne 2026-12-06); on remains a catalogue sweep option");
		Check(_Ps02Rules.Validate(6, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01).Count == 1, "inputs: CompositeSessions 6 is invalid");
		Check(_Ps02Rules.Validate(3, 0.6, 3, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01).Count == 1, "inputs: AcceptClosesLong 3 is invalid");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.30, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01).Count == 1, "inputs: StopWidthWLong 0.30 is not a Primary value");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.50, 0.93, 2, 2, 1.0, 1.5, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01).Count == 1, "inputs: TargetWShort is fixed at 1.0");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 1430, 945, 1555, 0, 0.01, 0.1, 0.01).Count == 1, "inputs: start after end is invalid");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0, 0.1, 0.01).Count == 1, "inputs: RiskFractionPct 0 is invalid (the size would be 0)");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 121, 1.5, 0.1, 0.01).Count == 2, "inputs: NewsExitMinutes 121 and RiskFractionPct 1.5 are invalid (it is the #159 sizer's RiskPct, at most 1)");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, -5, 0.01, 0.1, 0.01).Count == 0, "inputs: a negative NewsExitMinutes means disabled");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 1.0, 0.1, 0.01).Count == 0, "inputs: RiskFractionPct 1 (= 100%) is the upper bound (0 < RiskPct <= 1, a fraction; widened 2026-12-13)");
	}

	// Ettienne 2026-12-08 (decision 1): a smaller StopWidthW only in a mechanics run (MechanicsStopWidth = true)
	static List<string> StopW(double wl, double ws, bool mech)
	{
		return _Ps02Rules.Validate(3, 0.6, 2, 2, wl, ws, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, mech);   // percentage inputs as fractions 0-1 (#200)
	}

	static void MechanicsStopWidth()
	{
		Check(StopW(0.25, 0.25, false).Count == 0 && StopW(0.50, 0.50, false).Count == 0 && StopW(0.25, 0.50, true).Count == 0, "mechanics stop: 0.25 and 0.50 stay valid with the flag off or on");
		Check(StopW(0.05, 0.25, false).Count == 1 && StopW(0.25, 0.05, false).Count == 1, "mechanics stop: 0.05 is refused in a normal run (flag off, the default)");
		Check(StopW(0.05, 0.25, false)[0].Contains("MechanicsStopWidth = true"), "mechanics stop: the normal-run refusal names MechanicsStopWidth: " + StopW(0.05, 0.25, false)[0]);
		Check(StopW(0.30, 0.25, false).Count == 1, "mechanics stop: 0.30 is still not a Primary value in a normal run");
		Check(StopW(0.05, 0.25, true).Count == 0 && StopW(0.25, 0.05, true).Count == 0 && StopW(0.05, 0.10, true).Count == 0, "mechanics stop: 0.05 / 0.10 accepted when MechanicsStopWidth = true");
		Check(StopW(0.2499, 0.001, true).Count == 0, "mechanics stop: any value in (0, 0.25) accepted in a mechanics run");
		Check(StopW(0.30, 0.25, true).Count == 1 && StopW(0.40, 0.25, true).Count == 1 && StopW(0.75, 0.25, true).Count == 1, "mechanics stop: values outside {0.25, 0.50} that are not below 0.25 stay refused even in a mechanics run");
		Check(StopW(0, 0.25, true).Count == 1 && StopW(-0.05, 0.25, true).Count == 1, "mechanics stop: 0 and negative refused in a mechanics run");
		Check(StopW(double.NaN, 0.25, true).Count == 1 && StopW(double.PositiveInfinity, 0.25, true).Count == 1 && StopW(double.NegativeInfinity, 0.25, true).Count == 1, "mechanics stop: NaN and infinities refused in a mechanics run");
		Check(StopW(0.05, 0.75, true).Count == 1 && StopW(0.75, 0.05, true).Count == 1 && StopW(0.75, 0.80, true).Count == 2, "mechanics stop: each side is checked on its own (one bad side = 1 error, two = 2)");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.05, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01).Count == 1, "mechanics stop: the old Validate call (no flag) keeps the normal-run rule");
	}

	static void Stratifiers()
	{
		var peaks = new List<double> { 5013, 4996 };
		Check(_Ps02Rules.NodeBeyond(+1, 5010, 10, peaks) && !_Ps02Rules.NodeBeyond(+1, 5010, 4, peaks), "L stratifier: node within 0.5 W above vah");
		Check(_Ps02Rules.NodeBeyond(-1, 5000, 10, peaks) && !_Ps02Rules.NodeBeyond(-1, 5000, 6, peaks), "S stratifier: node within 0.5 W below val");
		Check(_Ps02Rules.FlowOk(+1, 5006, 5005, 0.3, 0.25) && !_Ps02Rules.FlowOk(+1, 5004, 5005, 0.3, 0.25) && !_Ps02Rules.FlowOk(+1, 5006, 5005, 0.2, 0.25), "L flow: dev POC >= comp POC and share beyond >= VolBeyondPct");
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
		c.T1ScalePct = 0.5;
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

	// The no-balance diagnostic reports the pair test IsBalanced thresholds: overlap of the narrower value area, oldest pair first.
	static void BalanceOverlap()
	{
		var hi = new List<double> { 110, 108, 125 }; var lo = new List<double> { 100, 99, 112 };
		List<double> o = _Ps02Rules.VaOverlaps(hi, lo);
		// (100-110 vs 99-108): narrower 9 (the second), overlap min(110,108) - max(100,99) = 8 -> 0.888; (99-108 vs 112-125): no touch -> negative.
		Check(o.Count == 2 && Near(o[0], 8.0 / 9.0) && o[1] < 0, "balance overlap: the pair fractions are overlap / narrower (0.889, then a gap)");
		Check(_Ps02Rules.VaOverlaps(new List<double> { 110 }, new List<double> { 100 }).Count == 0, "balance overlap: one profile has no pair");
		Check(double.IsNaN(_Ps02Rules.VaOverlaps(new List<double> { 110, 105 }, new List<double> { 100, 105 })[0]), "balance overlap: a zero-width area reports NaN");
	}

	// Risk sizing feeds GX: an odd risk-sized quantity splits floor(q / 2) at T1 (PS02LT1 / PS02ST1) and the remainder runs; the stop then exits the runner.
	static void RiskSizedScaleOut()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double stop = side > 0 ? 5007.5 : 5014.5;
			int q = _Ps02Rules.RiskQty(100000, 0.01, 5011, stop, Bpv);   // 3.5 pts -> 5
			Check(q == 5, S(side) + " scale-out: the risk-sized quantity is 5");
			var e = Gx(9, ESingleLotMode.ExitAtT1, q);
			var p = Open(e, side, q);
			Check(p.T1Qty == 2 && p.OpenQty == 5, S(side) + " scale-out: q=5 -> 2 contracts at T1, 3 for the runner (T1Qty " + p.T1Qty + ")");
			var d = e.Manage(p, side > 0 ? Bar(5020.5, 5012, 5020) : Bar(5010, 5001.5, 5002));
			Check(d.Reason == null && p.T1Filled && p.OpenQty == 3, S(side) + " scale-out: the T1 fill takes 2, 3 stay open (" + p.OpenQty + ")");
			var x = e.Manage(p, side > 0 ? Bar(5013, 5004, 5005) : Bar(5018, 5009, 5016));
			Check(x.Reason == "STOP", S(side) + " scale-out: the stop closes the 3-contract runner (" + x.Reason + ")");
		}
		// q = 3 -> 1 at T1, 2 run; q = 4 -> 2 / 2.
		foreach (int q in new[] { 3, 4 })
		{
			var e = Gx(9, ESingleLotMode.ExitAtT1, q); var p = Open(e, +1, q);
			e.Manage(p, Bar(5020.5, 5012, 5020));
			Check(p.T1Qty == q / 2 && p.OpenQty == q - q / 2, "L scale-out: q=" + q + " -> " + q / 2 + " at T1, " + (q - q / 2) + " run");
		}
	}

	// Spec 01 rev 1.7 section 12 (owner 2026-12-13): MinT1RMultipleLong / MinT1RMultipleShort. Each side is checked on its own.
	static List<string> MinR(double ml, double ms)
	{
		return _Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01, false, ml, ms);
	}

	static void MinT1RMultiple()
	{
		// planned T1 beyond the planned entry: unchanged, not adjusted, no line
		foreach (int side in new[] { +1, -1 })
		{
			double entry = 5011, stop = side > 0 ? 5007.5 : 5014.5, t1 = side > 0 ? 5020 : 5002;
			bool adj;
			double r = _Ps02Rules.PlanT1(side, entry, stop, t1, 1.0, Tick, out adj);
			Check(!adj && r == t1, S(side) + " MinT1R: a T1 beyond the entry stays as planned, not adjusted");
		}
		// long: T1 <= entry -> entry + m x R rounded UP to the tick (R = |entry - widened stop|)
		bool a1;
		double l1 = _Ps02Rules.PlanT1(+1, 5011, 5007.5, 5011, 1.0, Tick, out a1);      // T1 == entry, R 3.5 -> 5014.5 (on the grid)
		Check(a1 && Near(l1, 5014.5), "L MinT1R: T1 at the entry -> entry + 1 R (" + l1 + ")");
		l1 = _Ps02Rules.PlanT1(+1, 5011, 5007.5, 5005, 1.0, Tick, out a1);               // T1 behind the entry
		Check(a1 && Near(l1, 5014.5), "L MinT1R: T1 behind the entry -> entry + 1 R (" + l1 + ")");
		l1 = _Ps02Rules.PlanT1(+1, 5011, 5007.4, 5005, 1.0, Tick, out a1);               // R 3.6 -> 5014.6 -> up to 5014.75
		Check(a1 && Near(l1, 5014.75), "L MinT1R: rounded UP to the tick (" + l1 + ")");
		l1 = _Ps02Rules.PlanT1(+1, 5011, 5007.5, 5005, 1.5, Tick, out a1);               // 1.5 R = 5.25 -> 5016.25 (on the grid)
		Check(a1 && Near(l1, 5016.25), "L MinT1R: 1.5 R (" + l1 + ")");
		l1 = _Ps02Rules.PlanT1(+1, 5011, 5007.4, 5005, 1.5, Tick, out a1);               // 1.5 x 3.6 = 5.4 -> 5016.4 -> up to 5016.5
		Check(a1 && Near(l1, 5016.5), "L MinT1R: 1.5 R rounded UP (" + l1 + ")");
		l1 = _Ps02Rules.PlanT1(+1, 5011, 5007.5, 5005, 0.5, Tick, out a1);               // 0.5 R = 1.75 -> 5012.75
		Check(a1 && Near(l1, 5012.75) && l1 > 5011, "L MinT1R: 0.5 R stays beyond the entry (" + l1 + ")");
		// short: T1 >= entry -> entry - m x R rounded DOWN to the tick
		bool a2;
		double s1 = _Ps02Rules.PlanT1(-1, 5011, 5014.5, 5011, 1.0, Tick, out a2);        // T1 == entry, R 3.5 -> 5007.5
		Check(a2 && Near(s1, 5007.5), "S MinT1R: T1 at the entry -> entry - 1 R (" + s1 + ")");
		s1 = _Ps02Rules.PlanT1(-1, 5011, 5014.5, 5018, 1.0, Tick, out a2);               // T1 behind the entry
		Check(a2 && Near(s1, 5007.5), "S MinT1R: T1 behind the entry -> entry - 1 R (" + s1 + ")");
		s1 = _Ps02Rules.PlanT1(-1, 5011, 5014.6, 5018, 1.0, Tick, out a2);               // R 3.6 -> 5007.4 -> down to 5007.25
		Check(a2 && Near(s1, 5007.25), "S MinT1R: rounded DOWN to the tick (" + s1 + ")");
		s1 = _Ps02Rules.PlanT1(-1, 5011, 5014.6, 5018, 1.5, Tick, out a2);               // 1.5 x 3.6 = 5.4 -> 5005.6 -> down to 5005.5
		Check(a2 && Near(s1, 5005.5), "S MinT1R: 1.5 R rounded DOWN (" + s1 + ")");
		// a non-tick-aligned entry still lands on the tick grid (6E tick 0.00005)
		double e6 = _Ps02Rules.MinR1Level(+1, 1.08000, 1.07900, 1.0, 0.00005);
		Check(Near(e6, 1.08100, 1e-12), "6E L MinT1R: exact multiple stays on the grid (" + e6 + ")");
		e6 = _Ps02Rules.MinR1Level(-1, 1.08000, 1.08123, 1.0, 0.00005);              // R 0.00123 -> 1.07877 -> down to 1.07875
		Check(Near(e6, 1.07875, 1e-12), "6E S MinT1R: rounded down on a small tick (" + e6 + ")");
		// each side uses its own value; the Info line names the value of the side used and the original and adjusted T1
		bool aa;
		double tl = _Ps02Rules.PlanT1(+1, 5011, 5007.5, 5005, 2.0, Tick, out aa);
		double ts = _Ps02Rules.PlanT1(-1, 5011, 5014.5, 5018, 3.0, Tick, out aa);
		Check(Near(tl, 5018.0) && Near(ts, 5000.5), "MinT1R: the long and short values are used independently (long 2.0 -> " + tl + ", short 3.0 -> " + ts + ")");
		string lt = _Ps02Rules.T1AdjustedText(+1, 5005, tl, 5011, 5007.5, 2.0), st = _Ps02Rules.T1AdjustedText(-1, 5018, ts, 5011, 5014.5, 3.0);
		Check(lt == "T1-ADJUSTED side(+1) origT1(5005) t1(5018) entry(5011) stop(5007.5) minT1R(2) reason(T1 not beyond entry)", "MinT1R long T1-ADJUSTED line: " + lt);
		Check(st == "T1-ADJUSTED side(-1) origT1(5018) t1(5000.5) entry(5011) stop(5014.5) minT1R(3) reason(T1 not beyond entry)", "MinT1R short T1-ADJUSTED line: " + st);
		// Validate: > 0 each, either side <= 0 -> Error (no trades), defaults 1.0 / 1.0 are valid
		Check(MinR(1.0, 1.0).Count == 0 && MinR(0.5, 2.5).Count == 0 && MinR(1e-6, 1e6).Count == 0, "MinT1R inputs: default 1.0 / 1.0 and any positive pair are valid");
		Check(MinR(0, 1.0).Count == 1 && MinR(1.0, 0).Count == 1 && MinR(0, 0).Count == 2, "MinT1R inputs: 0 on a side is an Error, each side checked on its own");
		Check(MinR(-1, 1.0).Count == 1 && MinR(1.0, -0.5).Count == 1, "MinT1R inputs: a negative value is an Error");
		Check(MinR(0, 1.0)[0].Contains("MinT1RMultipleLong") && MinR(1.0, 0)[0].Contains("MinT1RMultipleShort"), "MinT1R inputs: the Error names the input: " + MinR(0, 1.0)[0]);
		Check(MinR(double.NaN, 1.0).Count == 1 && MinR(1.0, double.PositiveInfinity).Count == 1, "MinT1R inputs: NaN and infinity are Errors");
		Check(_Ps02Rules.Validate(3, 0.6, 2, 2, 0.25, 0.25, 0.93, 2, 2, 1.0, 1.0, 2, 2, 0.25, 0.25, 945, 1430, 1555, 0, 0.01, 0.1, 0.01).Count == 0, "MinT1R inputs: the older Validate call (no pair) keeps the 1.0 / 1.0 default");
		// the adjusted T1 is what GX plans and sends: no T1-SKIPPED for the original T1 being at or behind the entry
		foreach (int side in new[] { +1, -1 })
		{
			double entry = 5011, stop = side > 0 ? 5007.5 : 5014.5, orig = side > 0 ? 5005 : 5018;
			bool adj;
			double t1 = _Ps02Rules.PlanT1(side, entry, stop, orig, 1.0, Tick, out adj);
			var e = Gx(Math.Abs(t1 - entry), ESingleLotMode.ExitAtT1, 2);
			var p = Open(e, side, 2, entry, stop, entry);   // filled at the planned entry
			Check(adj && !p.T1Skipped && p.T1Qty == 1 && Near(p.T1Level, t1) && (side > 0 ? p.T1Level > entry : p.T1Level < entry), S(side) + " MinT1R: GX plans the adjusted T1 (" + p.T1Level + "), beyond the entry; no T1-SKIPPED for the original");
			Check(!e.Log.Any(x => x.Contains("T1-SKIPPED")), S(side) + " MinT1R: no T1-SKIPPED line when the fill is short of the adjusted T1");
			// T1-SKIPPED only when the fill itself is at or beyond the ADJUSTED T1 (a gap through it), compared with the adjusted level
			var e2 = Gx(Math.Abs(t1 - entry), ESingleLotMode.ExitAtT1, 2);
			var p2 = Open(e2, side, 2, entry, stop, t1);
			Check(p2.T1Skipped && e2.Log.Any(x => x.Contains("T1-SKIPPED side(" + (side > 0 ? "+1" : "-1") + ")") && x.Contains("t1(" + _Ps02Rules.Num(t1) + ")")), S(side) + " MinT1R: a fill at the adjusted T1 is T1-SKIPPED against the adjusted level");
			var e3 = Gx(Math.Abs(t1 - entry), ESingleLotMode.ExitAtT1, 2);
			var p3 = Open(e3, side, 2, entry, stop, t1 + (side > 0 ? 1.0 : -1.0));
			Check(p3.T1Skipped, S(side) + " MinT1R: a fill beyond the adjusted T1 is T1-SKIPPED");
		}
		// the strategy plans T1 once and uses the adjusted level everywhere (source check on the strategy file)
		string src = System.IO.File.ReadAllText(Ps02Source());
		Check(src.Contains("[Input] public double MinT1RMultipleLong") && src.Contains("[Input] public double MinT1RMultipleShort") && src.Contains("MinT1RMultipleLong = 1.0; MinT1RMultipleShort = 1.0;"), "MinT1R source: the input pair, default 1.0 / 1.0");
		Check(src.Contains("OutlierRemovalPct, MechanicsStopWidth, MinT1RMultipleLong, MinT1RMultipleShort);"), "MinT1R source: StartCalc validates the pair (an invalid value is the invalid-inputs Error with no trades)");
		int plan = src.IndexOf("_Ps02Rules.PlanT1(side, c, widened, t1Orig, minT1R, tick, out t1Adjusted)", StringComparison.Ordinal);
		int dest = src.IndexOf("_Ps02Rules.NearestDestination(side, t1, destinations(side)", StringComparison.Ordinal);
		int cfg = src.IndexOf("configureGx(side, c, t1, dest, q);", StringComparison.Ordinal);
		int line = src.IndexOf("_Ps02Rules.T1AdjustedText(side, t1Orig, t1, c, gxStop, minT1R)", StringComparison.Ordinal);
		int arm = src.IndexOf("journalArm(name, c, gxStop, t1, ctx);", StringComparison.Ordinal);
		Check(plan > 0 && dest > plan && cfg > dest && line > cfg && arm > line && src.Contains("minT1R = side > 0 ? MinT1RMultipleLong : MinT1RMultipleShort"), "MinT1R source: T1 is adjusted before the runner destination, the GX plan and the ARM / journal, with the side's own multiple, and the Info line is written");
	}

	static string Ps02Source()
	{
		string d = System.IO.Directory.GetCurrentDirectory();
		for (int i = 0; i < 8 && d != null; i++, d = System.IO.Path.GetDirectoryName(d))
		{
			string f = System.IO.Path.Combine(d, "sandbox", "_PS_02_BalanceBreakClose.Strategy.CS");
			if (System.IO.File.Exists(f)) return f;
		}
		return System.IO.Path.Combine("Generated", "Ps02.cs");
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
