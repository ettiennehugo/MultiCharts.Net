using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for A2-11 (specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md Rev 1.3, sections 10 / 12). The rules run from the real sandbox
// file (Generated/A211.cs, A211_OFFMC) and the exits from the linked GX engine. The long setup and the short mirror are checked separately.
// Modular: RulesTests.cs, DayTests.cs, GxTests.cs, SourceTests.cs.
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
		Ticks();   // GX spec rev 1.4 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Days();
		Gx();
		Source();
		Console.WriteLine("A211Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
