using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for A2-30 (specs/strategies/36-a2-30-rising-entropy-balance-break.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/A230.cs, A230_OFFMC) and the exits from the linked GX engine. Long and short are checked separately.
// Modular: RulesTests.cs, EntropyTests.cs, DayTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	const double Tick = 0.25, Bpv = 50;
	static readonly TimeSpan End16 = new TimeSpan(16, 0, 0);
	static TimeSpan T(int h, int m) { return new TimeSpan(h, m, 0); }
	static DateTime D(int day, int h, int m) { return new DateTime(2024, 6, day, h, m, 0); }

	static void Main()
	{
		Ticks();   // GX spec rev 1.3 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Entropy();
		Days();
		Gx();
		Source();
		Console.WriteLine("A230Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
