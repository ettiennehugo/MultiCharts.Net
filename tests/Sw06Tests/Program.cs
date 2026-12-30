using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for SW-06 (specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md Rev 1.3, sections 10 / 12). The rules run from the real sandbox
// file (Generated/Sw06.cs, SW06_OFFMC) and the exits from the linked GX engine. Long and short are checked separately.
// Modular: RulesTests.cs, WeekTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	static TimeSpan Et(int hh, int mm) { return new TimeSpan(hh, mm, 0); }
	const double Tick = 0.25, Bpv = 50;
	static readonly TimeSpan RthStart = new TimeSpan(9, 30, 0), ValueEnd = new TimeSpan(16, 0, 0);

	static void Main()
	{
		Ticks();   // GX spec rev 1.4 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Week();
		Gx();
		Source();
		Console.WriteLine("Sw06Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
