using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for AV-04 (specs/strategies/47-av-04-avwap-handoff-continuation.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/Av04.cs, AV04_OFFMC) and the exits from the linked GX engine. Long and short are checked separately (the short side as the mirror).
// Modular: RulesTests.cs, StructureTests.cs, PullbackTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }

	static void Main()
	{
		Ticks();   // GX spec rev 1.3 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Structure();
		Pullback();
		Gx();
		Source();
		Console.WriteLine("Av04Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
