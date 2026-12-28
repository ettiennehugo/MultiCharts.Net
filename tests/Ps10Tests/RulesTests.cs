using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using PowerLanguage.Function;

// _Ps10Rules (spec 27 sections 3, 4, 5, 5a, 8.1): ATR5 and its halt / missing-bar guard, the window, the migration, delta, the level, the confirming bar by
// confirmTime, the trigger and trigger-passed, the nearer-of stop, the floor, the target, hl-broken, expiry, Side, EX-05 and the input ranges.
static partial class Program
{
	static readonly DateTime T0 = new DateTime(2024, 6, 4, 11, 0, 0);

	static void Rules()
	{
		Atr();
		Window();
		MigrationAndLevel();
		ConfirmBar();
		Entry();
		Inputs();
	}

	static void Atr()
	{
		Check(Near(_Ps10Rules.TrueRange(10, 8, 9), 2) && Near(_Ps10Rules.TrueRange(10, 8, 12), 4) && Near(_Ps10Rules.TrueRange(10, 8, 5), 5), "TrueRange: max(h - l, |h - pc|, |l - pc|)");
		DateTime t = T0, t1 = T0.AddMinutes(-5);
		Check(Near(_Ps10Rules.TrueRange(10, 8, 12, t, t1, 5), 4), "ATR5 guard: bars exactly 5 minutes apart use the previous close (gap counted)");
		Check(Near(_Ps10Rules.TrueRange(10, 8, 12, t, T0.AddMinutes(-10), 5), 2), "ATR5 guard: a missing 5-minute bar (10 minutes apart) uses high - low of bar k");
		Check(Near(_Ps10Rules.TrueRange(10, 8, 20, new DateTime(2024, 6, 4, 18, 5, 0), new DateTime(2024, 6, 4, 17, 0, 0), 5), 2), "ATR5 guard: the daily break / a halt (65 minutes) uses high - low, not the overnight gap");
		Check(Near(_Ps10Rules.TrueRange(10, 8, 12, t, T0.AddMinutes(-1), 5), 2), "ATR5 guard: bars closer than one Data2 bar also use high - low");
		var tr = new List<double>();
		for (int k = 0; k < 14; k++) tr.Add(k + 1);
		Check(Near(_Ps10Rules.Mean(tr, 14), 7.5), "ATR5: the simple mean of 14 true ranges (1..14 -> 7.5), not Wilder");
		Check(double.IsNaN(_Ps10Rules.Mean(tr.GetRange(0, 13), 14)), "ATR5: NaN in warm-up (13 of 14 true ranges)");
		var bad = new List<double>(tr); bad[3] = double.NaN;
		Check(double.IsNaN(_Ps10Rules.Mean(bad, 14)), "ATR5: NaN when a true range is not a number");
		Check(_Ps10Rules.AtrLength == 14, "ATR5 length is 14 (locked section 14 item 2)");
	}

	static void Window()
	{
		Check(!_Ps10Rules.InWindow(true, Et(11, 0), 1100), "window: a pivot confirmed on the 11:00 bar is rejected (strictly after 11:00)");
		Check(_Ps10Rules.InWindow(true, Et(11, 5), 1100), "window: a pivot confirmed on the 11:05 bar is accepted");
		Check(!_Ps10Rules.InWindow(true, Et(10, 55), 1100), "window: 10:55 is before the window");
		Check(!_Ps10Rules.InWindow(false, Et(11, 30), 1100), "window: a non-RTH 5-minute bar (IsRthValueBarEt false) never qualifies");
		Check(_Ps10Rules.InWindow(true, Et(16, 0), 1100), "window: the 16:00 RTH value bar is inside (the entry cut-off ends entries)");
		Check(_Ps10Rules.InWindow(true, Et(12, 5), 1200) && !_Ps10Rules.InWindow(true, Et(12, 0), 1200), "window: MigrationStartHHMM moves the boundary");
		Check(_Ps10Rules.ProfileUsable(5010, 5015, 5000) && !_Ps10Rules.ProfileUsable(0, 5015, 5000) && !_Ps10Rules.ProfileUsable(5010, 5000, 5000) && !_Ps10Rules.ProfileUsable(5010, double.NaN, 5000),
			"profile: usable only with poc > 0 and vah > val (no-profile otherwise)");
	}

	static void MigrationAndLevel()
	{
		// Long: IB POC 5000, ATR5 5 -> need 15 points; dev POC 5015 is exactly 3.0 x ATR5.
		Check(_Ps10Rules.Migrated(+1, 5015, 5000, 3.0, 5), "L migration exactly 3.0 x ATR5 is accepted (boundary inclusive)");
		Check(!_Ps10Rules.Migrated(+1, 5014.75, 5000, 3.0, 5), "L migration one tick short of 3.0 x ATR5 is rejected (no-migration)");
		Check(_Ps10Rules.Migrated(+1, 5010, 5000, 2.0, 5) && !_Ps10Rules.Migrated(+1, 5010, 5000, 3.0, 5), "L sweep cell MigrationAtr 2 accepts 10 points where 3 does not");
		Check(_Ps10Rules.Migrated(-1, 4985, 5000, 3.0, 5) && !_Ps10Rules.Migrated(-1, 4985.25, 5000, 3.0, 5), "S mirror: IB POC - dev POC >= 3.0 x ATR5");
		Check(!_Ps10Rules.Migrated(+1, 4985, 5000, 3.0, 5) && !_Ps10Rules.Migrated(-1, 5015, 5000, 3.0, 5), "migration in the wrong direction never qualifies");
		Check(!_Ps10Rules.Migrated(+1, 5100, 5000, 3.0, double.NaN) && !_Ps10Rules.Migrated(+1, 5100, 5000, 3.0, 0), "migration needs ATR5 > 0 (warm-up)");
		// Not latched: the same day, the POC migrated at one HL and fell back by the next; each test is made at its own confirmation bar.
		Check(_Ps10Rules.Migrated(+1, 5016, 5000, 3.0, 5) && !_Ps10Rules.Migrated(+1, 5012, 5000, 3.0, 5), "migration is not latched: a POC that migrated and fell back does not qualify at the later HL");
		Check(Near(_Ps10Rules.Migration(+1, 5015, 5000), 15) && Near(_Ps10Rules.Migration(-1, 4985, 5000), 15), "signed migration in the trade direction");
		// delta = max(2 ticks, 0.10 x ATR5).
		Check(Near(_Ps10Rules.Delta(2, 0.10, 4, Tick), 0.5) && Near(_Ps10Rules.Delta(2, 0.10, 10, Tick), 1.0), "delta = max(2 ticks, 0.10 x ATR5): 2 ticks when ATR5 is 4, 1.0 when ATR5 is 10");
		Check(Near(_Ps10Rules.Delta(0, 0, 10, Tick), 0) && Near(_Ps10Rules.Delta(-3, -1, 10, Tick), 0), "delta never negative");
		double d = _Ps10Rules.Delta(2, 0.10, 10, Tick);
		Check(_Ps10Rules.AtLevel(5016, 5015, d) && _Ps10Rules.AtLevel(5014, 5015, d), "level: |HL - VAH| = delta exactly is accepted (both sides of the level)");
		Check(!_Ps10Rules.AtLevel(5016.25, 5015, d) && !_Ps10Rules.AtLevel(5013.75, 5015, d), "level: one tick beyond delta is not-at-level");
		Check(_Ps10Rules.AtLevel(5015.3, 5015.1, 0.2), "level: binary rounding at the boundary is absorbed");
		Check(Near(_Ps10Rules.Level(+1, false, 5010, 5015, 5000), 5015) && Near(_Ps10Rules.Level(-1, false, 5010, 5015, 5000), 5000), "EntryLevel Vah: the developing VAH for a long, the developing VAL for a short");
		Check(Near(_Ps10Rules.Level(+1, true, 5010, 5015, 5000), 5010) && Near(_Ps10Rules.Level(-1, true, 5010, 5015, 5000), 5010), "EntryLevel Poc: the developing POC for both sides");
		Check(_Ps10Rules.PivotMatches(+1, false, EPs10PivotLabel.HL) && !_Ps10Rules.PivotMatches(+1, false, EPs10PivotLabel.Other) && !_Ps10Rules.PivotMatches(+1, true, EPs10PivotLabel.HL), "L pivot: a pivot low labelled HL only");
		Check(_Ps10Rules.PivotMatches(-1, true, EPs10PivotLabel.LH) && !_Ps10Rules.PivotMatches(-1, false, EPs10PivotLabel.LH) && !_Ps10Rules.PivotMatches(-1, true, EPs10PivotLabel.HL), "S pivot: a pivot high labelled LH only");
	}

	static void ConfirmBar()
	{
		// Closed Data2 bars, newest first: 11:20, 11:15, 11:10, ...
		Func<int, DateTime> times = k => new DateTime(2024, 6, 4, 11, 20, 0).AddMinutes(-5 * k);
		Check(_Ps10Rules.ConfirmIndex(times, 100, new DateTime(2024, 6, 4, 11, 20, 0), 12) == 0, "confirming bar: confirmTime equal to the last closed bar gives k = 0");
		Check(_Ps10Rules.ConfirmIndex(times, 100, new DateTime(2024, 6, 4, 11, 15, 0), 12) == 1, "confirming bar: found at k = 1 when PRICEACTION committed one bar earlier than HtfClosedBar's rule (I8)");
		Check(_Ps10Rules.ConfirmIndex(times, 100, new DateTime(2024, 6, 4, 10, 20, 0), 12) == 12, "confirming bar: k = 12 is the deepest search");
		Check(_Ps10Rules.ConfirmIndex(times, 100, new DateTime(2024, 6, 4, 10, 15, 0), 12) == -1, "confirming bar: beyond k = 12 gives no-confirm-bar");
		Check(_Ps10Rules.ConfirmIndex(times, 100, new DateTime(2024, 6, 4, 11, 17, 0), 12) == -1, "confirming bar: a time not on the series gives no-confirm-bar");
		Check(_Ps10Rules.ConfirmIndex(times, 2, new DateTime(2024, 6, 4, 11, 10, 0), 12) == -1, "confirming bar: never reads past the available bars");
		Check(_Ps10Rules.ConfirmIndex(times, 100, new DateTime(2024, 6, 4, 11, 25, 0), 12) == -1, "confirming bar: a confirmTime after the last closed bar is not found");
	}

	static void Entry()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Confirming 5-minute bar 5008-5012 (long) / 4988-4992 (short).
			double hi = side > 0 ? 5012 : 4992, lo = side > 0 ? 5008 : 4988;
			double trig = _Ps10Rules.Trigger(side, hi, lo, Tick);
			Check(Near(trig, side > 0 ? 5012.25 : 4987.75), S(side) + " trigger: 1 tick beyond the confirming 5-minute bar (" + trig + ")");
			Check(!_Ps10Rules.TriggerPassed(side, side > 0 ? 5012 : 4988, trig), S(side) + " trigger-passed: the confirming bar's own close can never pass a trigger beyond its extreme");
			Check(_Ps10Rules.TriggerPassed(side, trig, trig) && _Ps10Rules.TriggerPassed(side, trig + side * Tick, trig), S(side) + " trigger-passed: a later Data1 close at or beyond the trigger (confirmTime one bar late, k >= 1)");
			Check(!_Ps10Rules.TriggerPassed(side, trig - side * Tick, trig), S(side) + " trigger-passed: a close one tick short of the trigger arms");
			Check(_Ps10Rules.HlBroken(side, side > 0 ? 5005.75 : 4994.25, side > 0 ? 5006 : 4994) && !_Ps10Rules.HlBroken(side, side > 0 ? 5006 : 4994, side > 0 ? 5006 : 4994), S(side) + " hl-broken: a 5-minute close beyond the pivot (strict) cancels");
			Check(_Ps10Rules.SideOff(side, side < 0, side > 0) && !_Ps10Rules.SideOff(side, true, true), S(side) + " side-off: LongOnly blocks shorts, ShortOnly blocks longs, Both blocks nothing");
		}
		// Nearer-of stop: long max(VAL - 1 tick, HL - 1 tick).
		Check(Near(_Ps10Rules.StructuralStop(+1, 5000, 5015, 5006, 1, Tick), 5005.75), "L stop: HL - 1 tick (5005.75) is nearer than VAL - 1 tick (4999.75)");
		Check(Near(_Ps10Rules.StructuralStop(+1, 5007, 5015, 5006, 1, Tick), 5006.75), "L stop: VAL - 1 tick (5006.75) is nearer when the VAL is above the HL");
		Check(Near(_Ps10Rules.StructuralStop(-1, 4990, 5000, 4994, 1, Tick), 4994.25), "S stop: LH + 1 tick (4994.25) is nearer than VAH + 1 tick");
		Check(Near(_Ps10Rules.StructuralStop(-1, 4980, 4993, 4994, 1, Tick), 4993.25), "S stop: VAH + 1 tick (4993.25) is nearer when the VAH is below the LH");
		Check(Near(_Ps10Rules.StructuralStop(+1, 5000, 5015, 5006, 0, Tick), 5006), "stop: StopBufferTicks 0 puts the stop on the level");
		Check(_Ps10Rules.StopValid(+1, 5012.25, 5012, Tick) && !_Ps10Rules.StopValid(+1, 5012.25, 5012.25, Tick) && !_Ps10Rules.StopValid(+1, 5012.25, 5013, Tick), "L stop-beyond-entry: the stop must be at least 1 tick below the planned entry");
		Check(_Ps10Rules.StopValid(-1, 4987.75, 4988, Tick) && !_Ps10Rules.StopValid(-1, 4987.75, 4987.75, Tick) && !_Ps10Rules.StopValid(-1, double.NaN, 4988, Tick), "S stop-beyond-entry mirror (and NaN never valid)");
		// Floor widening (ES floor 14 ticks = 3.5 points).
		Check(Near(_Ps10Rules.Widen(+1, 5012.25, 5011, 3.5), 5008.75) && Near(_Ps10Rules.Widen(+1, 5012.25, 5005, 3.5), 5005), "L floor: a shorter stop is widened to entry - floor; a wider stop is kept");
		Check(Near(_Ps10Rules.Widen(-1, 4987.75, 4989, 3.5), 4991.25) && Near(_Ps10Rules.Widen(-1, 4987.75, 4989, 0), 4989), "S floor mirror; floor 0 (no cost row) leaves the stop unchanged");
		// Target: rthHigh + 0.5 x IB range.
		Check(Near(_Ps10Rules.Target(+1, 5030, 4990, 20, 0.5), 5040) && Near(_Ps10Rules.Target(-1, 5030, 4990, 20, 0.5), 4980), "target: session high + 0.5 x IB (long), session low - 0.5 x IB (short)");
		Check(_Ps10Rules.TargetOk(+1, 5012.5, 5012.25, Tick) && !_Ps10Rules.TargetOk(+1, 5012.25, 5012.25, Tick) && !_Ps10Rules.TargetOk(+1, double.NaN, 5012.25, Tick), "L no-target: the target must be at least 1 tick above the planned entry");
		Check(_Ps10Rules.TargetOk(-1, 4987.5, 4987.75, Tick) && !_Ps10Rules.TargetOk(-1, 4987.75, 4987.75, Tick), "S no-target mirror");
		Check(!_Ps10Rules.Expired(1, 2) && _Ps10Rules.Expired(2, 2) && _Ps10Rules.Expired(3, 2), "expiry after EntryValidBars (2) new 5-minute closes");
		// EX-05.
		DateTime fill = new DateTime(2024, 6, 4, 11, 30, 0);
		Check(_Ps10Rules.Ex05Pivot(+1, false, EPs10PivotLabel.HL, fill.AddMinutes(5), fill) && !_Ps10Rules.Ex05Pivot(+1, false, EPs10PivotLabel.HL, fill, fill) && !_Ps10Rules.Ex05Pivot(+1, false, EPs10PivotLabel.Other, fill.AddMinutes(5), fill),
			"EX-05: only a confirmed HL whose extreme is after the fill bar moves the long trail");
		Check(_Ps10Rules.Ex05Pivot(-1, true, EPs10PivotLabel.LH, fill.AddMinutes(5), fill), "EX-05: a confirmed LH after the fill moves the short trail");
		double tl, th;
		_Ps10Rules.Ex05Level(+1, 5020, out tl, out th);
		Check(Near(tl, 5020) && double.IsPositiveInfinity(th), "EX-05 long: GxTrailLow = the raw HL price, GxTrailHigh +inf");
		_Ps10Rules.Ex05Level(-1, 4980, out tl, out th);
		Check(double.IsNegativeInfinity(tl) && Near(th, 4980), "EX-05 short: GxTrailHigh = the raw LH price, GxTrailLow -inf");
	}

	static void Inputs()
	{
		Check(_Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 2, 2, 1, 1, 0.5, 0.5, 0, 25).Count == 0, "inputs: the locked defaults are valid");
		Check(_Ps10Rules.InputProblems(0, 3.0, 0.10, 0.10, 2, 2, 2, 2, 1, 1, 0.5, 0.5, 0, 25).Count == 1 && _Ps10Rules.InputProblems(3.0, -1, 0.10, 0.10, 2, 2, 2, 2, 1, 1, 0.5, 0.5, 0, 25).Count == 1, "inputs: MigrationAtr must be > 0");
		Check(_Ps10Rules.InputProblems(3.0, 3.0, -0.1, 0.10, 2, 2, 2, 2, 1, 1, 0.5, 0.5, 0, 25).Count == 1 && _Ps10Rules.InputProblems(3.0, 3.0, 0, 0, 0, 0, 2, 2, 0, 0, 0.5, 0.5, 0, 0).Count == 0, "inputs: DeltaAtr / DeltaMinTicks / StopBufferTicks / NoEntryMinutesBeforeFlat may be 0");
		Check(_Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, -1, 2, 2, 2, 1, 1, 0.5, 0.5, 0, 25).Count == 1 && _Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 2, 2, 1, -1, 0.5, 0.5, 0, 25).Count == 1, "inputs: negative ticks are invalid");
		Check(_Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 0, 2, 1, 1, 0.5, 0.5, 0, 25).Count == 1 && _Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 2, 13, 1, 1, 0.5, 0.5, 0, 25).Count == 1
			&& _Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 12, 1, 1, 1, 0.5, 0.5, 0, 25).Count == 0, "inputs: EntryValidBars 1 to 12");
		Check(_Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 2, 2, 1, 1, 0, 0.5, 0, 25).Count == 1 && _Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 2, 2, 1, 1, 0.5, double.NaN, 0, 25).Count == 1, "inputs: TargetIb must be > 0");
		Check(_Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 2, 2, 1, 1, 0.5, 0.5, 121, 25).Count == 1 && _Ps10Rules.InputProblems(3.0, 3.0, 0.10, 0.10, 2, 2, 2, 2, 1, 1, 0.5, 0.5, 120, -1).Count == 1, "inputs: NewsExitMinutes 0 to 120, NoEntryMinutesBeforeFlat >= 0");
		Check(_Ps10Rules.StartProblem(1100) == null && _Ps10Rules.StartProblem(1031) == null && _Ps10Rules.StartProblem(1530) == null, "MigrationStartHHMM: 1100, 1031 and 1530 are valid");
		Check(_Ps10Rules.StartProblem(1030) != null && _Ps10Rules.StartProblem(1531) != null && _Ps10Rules.StartProblem(1160) != null && _Ps10Rules.StartProblem(-5) != null, "MigrationStartHHMM: 1030, 1531, 1160 and negative are invalid (ArgumentException in StartCalc)");
		CultureInfo old = Thread.CurrentThread.CurrentCulture;
		try
		{
			Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
			Check(_Ps10Rules.Clock(Et(11, 5)) == "11:05" && _Ps10Rules.Num(5012.25) == "5012.25", "logging: HH:mm and numbers are culture-invariant (de-DE)");
		}
		finally { Thread.CurrentThread.CurrentCulture = old; }
		Check(_Ps10Rules.Num(double.NaN) == "NaN" && _Ps10Rules.Num(double.PositiveInfinity) == "+inf", "Num prints NaN and infinities");
	}
}
