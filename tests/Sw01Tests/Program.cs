using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for SW-01 (specs/strategies/22-sw-01-weekly-balance-break.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/Sw01.cs, SW01_OFFMC) and the exits from the linked GX engine. Long and short are checked separately.
// Modular: RulesTests.cs, BreakTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	static TimeSpan Et(int hh, int mm) { return new TimeSpan(hh, mm, 0); }
	static DateTime Day(int m, int d) { return new DateTime(2024, m, d); }
	const double Tick = 0.25, Bpv = 50;

	static void Main()
	{
		Ticks();   // GX spec rev 1.4 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Break();
		Gx();
		Source();
		Console.WriteLine("Sw01Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
