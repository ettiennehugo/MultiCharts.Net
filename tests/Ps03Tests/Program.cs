using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for PS-03 (specs/strategies/29-ps-03-confirmed-failed-break-rotation.md Rev 1.2, sections 10 / 12). The rules run from the real sandbox
// file (Generated/Ps03.cs, PS03_OFFMC) and the exits from the linked GX engine. Long and short are checked separately (the long side by mirroring prices
// around 5000, so VAL 4990 / VAH 5010 swap roles).
// Modular: RulesTests.cs, EpisodeTests.cs, DayTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }
	static string S(int side) { return side > 0 ? "L" : "S"; }
	static TimeSpan Et(int hh, int mm) { return new TimeSpan(hh, mm, 0); }
	static DateTime T(int hh, int mm) { return new DateTime(2024, 6, 4, hh, mm, 0); }
	const double Tick = 0.25, Bpv = 50, Vah = 5010, Val = 4990, Poc = 5000;
	/// <summary>Mirror a short-side price into the long side (VAH 5010 maps to VAL 4990 and back).</summary>
	static double M(int side, double px) { return side < 0 ? px : 10000 - px; }

	static void Main()
	{
		Rules();
		Episodes();
		Day();
		Gx();
		Source();
		Ticks();
		Console.WriteLine("Ps03Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
