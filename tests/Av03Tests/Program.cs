using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC tests for AV-03 (specs/strategies/46-av-03-avwap-pinch-breakout.md Rev 1.3, sections 10 / 12). The rules run from the real sandbox
// file (Generated/Av03.cs, AV03_OFFMC), the exits from the linked GX engine and the entry window from the linked session clock.
// Long and short are checked separately. Modular: RulesTests.cs, SetupTests.cs, GxTests.cs, SourceTests.cs.
static partial class Program
{
	static int s_fail, s_pass;
	const double Tick = 0.25, Bpv = 50;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-8) { return Math.Abs(a - b) < eps; }

	static void Main()
	{
		Ticks();   // GX spec rev 1.3 §4.14.4 tick rounding (TickTests.cs)
		Rules();
		Setup();
		Replay();
		Gx();
		Source();
		Console.WriteLine("Av03Tests: " + s_pass + " passed, " + s_fail + " failed");
		if (s_fail > 0) Environment.Exit(1);
	}
}
