using System;
using PowerLanguage.Function;

// Off-MC tests for VW-08 (specs/strategies/34-vw-08-vwap-cross-holy-grail-canary.md Rev 1.3, sections 10 / 12). The rules run from the real sandbox
// file (Generated/Vw08.cs, VW08_OFFMC), the flat-by cutoff from the linked GX engine and the size from the linked #159 sizer. Long and short are checked separately.
// Modular: RulesTests.cs, SimTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-9) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	const double Tick = 0.25, Bpv = 5;   // MES

	static void Main()
	{
		Rules();
		Sim();
		Source();
		Console.WriteLine("Vw08Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
