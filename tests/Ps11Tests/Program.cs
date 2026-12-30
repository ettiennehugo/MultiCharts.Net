using System;
using PowerLanguage.Function;

// Off-MC tests for PS-11 (specs/strategies/43-ps-11-unratified-new-extreme-fade.md Rev 1.2, sections 10 / 12). The rules, the 5-minute bucket
// builder and the day state machine run from the real sandbox file (Generated/Ps11.cs, PS11_OFFMC); the exits from the linked GX engine.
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
		Rules();
		Flow();
		Gx();
		Source();
		Ticks();
		Console.WriteLine("Ps11Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
