using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for A2-46 (specs/strategies/25-a2-46-volume-gap-commitment.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/A246.cs, A246_OFFMC) and the exits from the linked GX engine. Long and short are checked separately.
// Modular: RulesTests.cs (gap, commitment, stop, T1, inputs), AtrTests.cs (ATR5 / ATR30 and the 5-minute buffer), StateTests.cs (day and runner),
// GxTests.cs, SourceTests.cs.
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
		Atr();
		State();
		Gx();
		Source();
		Console.WriteLine("A246Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
