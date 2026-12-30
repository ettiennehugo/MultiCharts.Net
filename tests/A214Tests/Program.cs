using System;
using PowerLanguage.Function;

// Off-MC tests for A2-14 (specs/strategies/41-a2-14-weekly-avwap-reclaim-swing.md Rev 1.1, sections 10 / 12). The rules and the daily setup state run
// from the real sandbox file (Generated/A214.cs, A214_OFFMC); the GX engine is linked (GX_OFFMC).
// Modular: RulesTests.cs, SetupTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	const double Tick = 0.25;
	const double Bpv = 5;

	static void Main()
	{
		Ticks();   // GX spec rev 1.4 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Setup();
		Gx();
		Source();
		Console.WriteLine("A214Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
