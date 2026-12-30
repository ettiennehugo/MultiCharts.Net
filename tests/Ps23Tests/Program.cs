using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for PS-23 (specs/strategies/39-ps-23-profile-shape-next-session-tilt.md Rev 1.1, sections 10 / 12). The rules, the day state and the
// built RTH bars run from the real sandbox file (Generated/Ps23.cs, PS23_OFFMC). Long (P) and short (b) are checked separately.
// Modular: RulesTests.cs, DayTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	const double Tick = 0.25;

	static void Main()
	{
		Rules();
		Day();
		Source();
		Ticks();
		Console.WriteLine("Ps23Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
