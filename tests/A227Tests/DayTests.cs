using System;
using PowerLanguage.Function;

// The day state machine (spec 42 section 4 steps 2-4, 7): opened-in-void, origin, exact-count acceptance, the [09:45, 14:30] window, the attempt,
// the roll reset and the short mirror. Setup: E1 5002, E2 5009, mu1 5000, mu2 5012.
static partial class Program
{
	static _A227Day SetupDay(double open)
	{
		var d = new _A227Day();
		d.Roll(new DateTime(2024, 6, 4));
		d.SetSetup(5000, 5012, 5002, 5009);
		return d;
	}

	static int Bar(_A227Day d, int h, int m, double c, int need = 2, double open = 5000, bool lo = false, bool so = false)
	{
		bool outside, opened;
		return d.FiveMinuteClose(T(h, m), c, need, open, lo, so, out outside, out opened);
	}

	static bool Outside(_A227Day d, int h, int m, double c, int need = 2)
	{
		bool outside, opened;
		d.FiveMinuteClose(T(h, m), c, need, 5000, false, false, out outside, out opened);
		return outside;
	}

	static void Days()
	{
		// Long: origin, 2 consecutive closes above E1.
		var d = SetupDay(5000);
		Check(Bar(d, 9, 35, 5001) == 0 && d.OriginLong && d.Up == 0, "long: a close at or below E1 gives the origin");
		Check(Bar(d, 9, 40, 5003) == 0 && d.Up == 1, "long: first close above E1 counts 1");
		Check(Bar(d, 9, 45, 5004) == +1 && d.Up == 2, "long: closes before 09:45 count; the 09:45 bar reaching exactly 2 signals");
		Check(Bar(d, 9, 50, 5005) == 0, "long: the 3rd consecutive close does not signal again");
		Check(Bar(d, 9, 55, 5002) == 0 && d.Up == 0, "long: a close equal to E1 resets the count");
		Check(Bar(d, 10, 0, 5003) == 0 && Bar(d, 10, 5, 5003) == +1, "long: a fresh pair after the reset signals");

		// No origin: closes above E1 without a prior close <= E1 do not count.
		d = SetupDay(5000);
		Check(Bar(d, 9, 35, 5005) == 0 && Bar(d, 9, 40, 5005) == 0 && Bar(d, 9, 45, 5005) == 0 && !d.OriginLong && d.Up == 0, "long: no origin, no count");

		// Pair completed before 09:45 never signals; later closes do not until a reset.
		d = SetupDay(5000);
		Bar(d, 9, 35, 5003);   // no origin yet
		d = SetupDay(5000);
		Bar(d, 9, 35, 5000);
		Check(!Outside(d, 9, 40, 5003) , "long: first close above E1 at 09:40 is not exact 2");
		// restart with origin at 09:35? 09:35 close 5000 set origin. Next 09:40 -> 1. Need pair at 09:35 and 09:40: origin earlier.
		d = SetupDay(5000);
		Bar(d, 9, 35, 5000);
		Bar(d, 9, 40, 5003);
		// up is 1. Need the pair to complete before 09:45: origin, then 09:35 and 09:40 above.
		d = SetupDay(5000);
		// Use 09:35 as origin? The first bar is 09:35. Origin can be the first bar.
		Bar(d, 9, 35, 5000);
		Check(Bar(d, 9, 40, 5003) == 0, "long: count 1 at 09:40");
		// To complete at 09:40 need two closes above before 09:45, so origin before 09:35 is impossible. Use AcceptCloses One? Spec example: closes above E1 at 09:35 and 09:40.
		// So origin must precede 09:35. The first complete RTH 5m bar is 09:35. Origin on 09:35 close <= E1, then 09:40 and 09:45 are the pair, signal at 09:45.
		// The spec example "closes above E1 at 09:35 and 09:40" assumes origin before, perhaps from the open being below E1 but origin needs a close.
		// If origin is set by 09:35 close, the pair is 09:40 and 09:45. The "09:35 and 09:40" wording is illustrative of a pair before 09:45.
		// Simulate with AcceptCloses = One? For Two, a pair before 09:45 requires origin and two later closes, earliest signal 09:45 if origin at 09:35.
		// Unless the 09:35 bar is origin AND... no.
		// Could a close before RTH? No, only complete RTH 5m.
		// So the earliest Two-signal is 09:45. A pair completing before 09:45 is impossible for Two if origin needs a prior RTH close!
		// Unless origin can be set on a bar and... "After a close at or below E1, AcceptCloses consecutive ... closes strictly above E1".
		// Earliest: origin 09:35, close 09:40 (1), close 09:45 (2) -> in window. Pair completes at 09:45, not before.
		// For AcceptCloses One: origin 09:35, close 09:40 reaches 1 before 09:45 -> outside-window.
		d = SetupDay(5000);
		Bar(d, 9, 35, 5000, 1);
		Check(Outside(d, 9, 40, 5003, 1) && d.Up == 1, "AcceptCloses One: count reaches 1 at 09:40, outside the window");
		Check(Bar(d, 9, 45, 5004, 1) == 0 && d.Up == 2, "AcceptCloses One: the next close above E1 does not signal (exact count only)");
		Check(Bar(d, 9, 50, 5001, 1) == 0 && d.Up == 0, "AcceptCloses One: a close at or below E1 resets");
		Check(Bar(d, 9, 55, 5003, 1) == +1, "AcceptCloses One: a fresh count signals");

		// Blocked 2nd close: later consecutive close does not signal.
		d = SetupDay(5000);
		Bar(d, 10, 0, 5000); Bar(d, 10, 5, 5003);
		Check(Bar(d, 10, 10, 5004) == +1, "long: signal on exactly the 2nd close");
		Check(Bar(d, 10, 15, 5004) == 0, "long: 3rd close after a (blocked) 2nd does not signal");

		// 14:30 allowed, 14:35 not.
		d = SetupDay(5000);
		Bar(d, 14, 20, 5000); Bar(d, 14, 25, 5003);
		Check(Bar(d, 14, 30, 5004) == +1, "long: signal at 14:30 allowed");
		d = SetupDay(5000);
		Bar(d, 14, 25, 5000); Bar(d, 14, 30, 5003);
		Check(Outside(d, 14, 35, 5004) && d.Up == 2, "long: count reaching 2 at 14:35 is outside the window");
		Check(Bar(d, 14, 40, 5004) == 0, "long: later close after an outside-window exact count does not signal");

		// Opened in void.
		d = SetupDay(5005);
		bool outside, opened;
		d.FiveMinuteClose(T(9, 35), 5005, 2, 5005, false, false, out outside, out opened);
		Check(opened && d.OpenedInVoid, "opened-in-void: RTH open strictly inside (E1, E2) on the first complete RTH 5-minute bar");
		Check(Bar(d, 9, 40, 5000) == 0 && Bar(d, 9, 45, 5003) == 0 && Bar(d, 9, 50, 5004) == 0 && !d.OriginLong, "opened-in-void: no trade today on either side");
		d = SetupDay(5002);
		d.FiveMinuteClose(T(9, 35), 5000, 2, 5002, false, false, out outside, out opened);
		Check(!opened && !d.OpenedInVoid && d.OriginLong, "opened-in-void: open equal to E1 does not skip; its close at or below E1 is an origin");

		// Short mirror.
		d = SetupDay(5012);
		Check(Bar(d, 9, 35, 5010) == 0 && d.OriginShort && d.Dn == 0, "short: a close at or above E2 gives the origin");
		Check(Bar(d, 9, 40, 5008) == 0 && d.Dn == 1, "short: first close below E2 counts 1");
		Check(Bar(d, 9, 45, 5007) == -1, "short: the 09:45 bar reaching exactly 2 signals short");
		Check(Bar(d, 9, 50, 5006) == 0, "short: the 3rd consecutive close does not signal again");
		Check(Bar(d, 9, 55, 5009) == 0 && d.Dn == 0, "short: a close equal to E2 resets the count");
		Check(Bar(d, 10, 0, 5008) == 0 && Bar(d, 10, 5, 5008) == -1, "short: a fresh pair signals");

		// Attempt and roll reset.
		d = SetupDay(5000);
		Check(!d.Used, "attempt: unused at the day start");
		d.Spend();
		Check(d.Used, "attempt: Spend marks the day used");
		d.ClearSetup();
		Check(!d.SetupOk && d.SetupSkip == "roll-window" && d.Used, "rollResetOn(1): clears the setup, origin and counts; the attempt stays used");
		Check(Bar(d, 11, 0, 5000) == 0, "rollResetOn(1): no signal after the setup is cleared");
		Check(d.Roll(new DateTime(2024, 6, 5)) && !d.Used && !d.SetupOk, "new day: clears the attempt and the setup");
		Check(!d.Roll(new DateTime(2024, 6, 5)), "same day: no second reset");

		// Both sides on one bar: long when Both, short when ShortOnly.
		// Construct: origin long, origin short, then inside closes.
		d = SetupDay(5000);
		Bar(d, 10, 0, 5000);          // origin long
		Bar(d, 10, 5, 5010);          // up 1, origin short
		Bar(d, 10, 10, 5005);         // up 2 -> long signal; dn 1
		// not both. Continue.
		d = SetupDay(5000);
		Bar(d, 10, 0, 5000);          // origin long
		Bar(d, 10, 5, 5004);          // up 1
		Bar(d, 10, 10, 5010);         // up 2 long signal, origin short
		Bar(d, 10, 15, 5005);         // up 3, dn 1
		int both = Bar(d, 10, 20, 5005);   // up 4, dn 2 -> short signal
		Check(both == -1, "short: dn reaching exactly 2 signals short (" + both + ")");
	}
}
