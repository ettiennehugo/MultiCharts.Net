using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for PS-19 (specs/strategies/13-ps-19-poor-high-low-run-through.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/Ps19.cs, PS19_OFFMC) and the exits from the linked GX engine. Long and short are checked separately.
// Modular: RulesTests.cs, AttemptTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	const double Tick = 0.25, Bpv = 50;

	static void Main()
	{
		Rules();
		Attempts();
		Gx();
		Source();
		Ticks();
		Console.WriteLine("Ps19Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
