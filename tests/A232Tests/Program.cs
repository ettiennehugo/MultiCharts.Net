using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for A2-32 (specs/strategies/37-a2-32-sigma-mixture-composite-levels.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/A232.cs, A232_OFFMC), the exits from the linked GX engine and the roll latch against the linked _GmmProfileTracker.
// Modular: RulesTests.cs, DayTests.cs, RollTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "long" : "short"; }
	static TimeSpan T(int hh, int mm) { return new TimeSpan(hh, mm, 0); }
	const double Tick = 0.25, Bpv = 50;

	static void Main()
	{
		Ticks();   // GX spec rev 1.3 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Days();
		Rolls();
		Gx();
		Source();
		Console.WriteLine("A232Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
