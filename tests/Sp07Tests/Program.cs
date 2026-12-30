using System;
using PowerLanguage.Function;

// Off-MC tests for SP-07 (specs/strategies/40-sp-07-failed-failure-balance-rebreak.md Rev 1.1, sections 10 / 12). The rules, the 5-minute bucket
// builder, the failure episodes and the cross-session setup state run from the real sandbox file (Generated/Sp07.cs, SP07_OFFMC); the exits from the
// linked GX engine. Long and short are checked separately.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	const double Tick = 0.25, Bpv = 50;
	const double Vah = 5010, Val = 5000;

	static void Main()
	{
		Ticks();   // GX spec rev 1.3 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Episodes();
		Flow();
		Gx();
		Source();
		Console.WriteLine("Sp07Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
