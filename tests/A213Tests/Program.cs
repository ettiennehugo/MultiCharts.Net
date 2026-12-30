using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for A2-13 (specs/strategies/23-a2-13-gap-avwap-from-open.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/A213.cs, A213_OFFMC) and the exits from the linked GX engine. Gap up and gap down are checked separately.
// Modular: RulesTests.cs, DayTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string G(int gapSide) { return gapSide > 0 ? "gap-up" : "gap-down"; }
	static TimeSpan T(int hh, int mm) { return new TimeSpan(hh, mm, 0); }
	const double Tick = 0.25, Bpv = 50;

	static void Main()
	{
		Ticks();   // GX spec rev 1.4 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Days();
		Gx();
		Source();
		Console.WriteLine("A213Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
