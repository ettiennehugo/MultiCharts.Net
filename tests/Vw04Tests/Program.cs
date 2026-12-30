using System;
using PowerLanguage.Function;

// Off-MC tests for VW-04 (specs/strategies/45-vw-04-failed-vwap-defence-reversal.md Rev 1.2, sections 10 / 12). The rules, the VWAP accumulator, the 5-minute bucket
// builder and the day state machine run from the real sandbox file (Generated/Vw04.cs, VW04_OFFMC); the exits from the linked GX engine.
// Short and long are checked separately.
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
		Flow();
		Gx();
		Source();
		Console.WriteLine("Vw04Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
