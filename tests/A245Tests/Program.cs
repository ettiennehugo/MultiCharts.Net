using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for A2-45 (specs/strategies/24-a2-45-single-print-shelf-destination.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/A245.cs, A245_OFFMC) and the exits from the linked GX engine. Long and short are checked separately.
// Modular: RulesTests.cs, ShelfTests.cs, AtrTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	const double Tick = 0.25, Bpv = 50;

	static void Main()
	{
		Ticks();   // GX spec rev 1.3 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Shelves();
		Atr();
		Gx();
		Source();
		Console.WriteLine("A245Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
