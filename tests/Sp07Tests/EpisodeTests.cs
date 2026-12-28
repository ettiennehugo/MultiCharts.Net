using System;
using PowerLanguage.Function;

// The PS-03-qualifying failure episode (spec 40 section 4 step 2, section 5a, Rev 1.1 G3), long (upside, VAH) and short (downside, VAL).
static partial class Program
{
	// Mirror helper: for the short side prices are reflected around 5005 so the same numbers describe the mirror.
	static double M(int side, double px) { return side > 0 ? px : 10010 - px; }

	static ESp07Ev Ep(int side, _Sp07Episode e, double high, double low, double close, double delta)
	{
		double h = side > 0 ? high : M(side, low), l = side > 0 ? low : M(side, high);
		return e.Bar(h, l, M(side, close), Vah, Val, delta);
	}

	static void Episodes()
	{
		const double d = 0.5;   // VAH + delta = 5010.5
		foreach (int side in new[] { +1, -1 })
		{
			var e = new _Sp07Episode(side);
			Check(Ep(side, e, 5010.25, 5008, 5009, d) == ESp07Ev.None && !e.Active, S(side) + " no poke below edge + delta");
			ESp07Ev ev = Ep(side, e, 5010.5, 5008, 5011, d);
			Check((ev & ESp07Ev.Poke) != 0 && e.Active && e.Beyond == 1 && e.Inside == 0, S(side) + " poke high equal to edge + delta counts; poke close beyond counted once");
			ev = Ep(side, e, 5012, 5009, 5011.5, d);
			Check((ev & ESp07Ev.Accepted) != 0 && !e.Active && e.AwaitInside, S(side) + " 2 closes beyond -> accepted, no failure, awaitInside");
			Check(Ep(side, e, 5012, 5011, 5011, d) == ESp07Ev.None && e.AwaitInside, S(side) + " awaitInside: a close beyond does not clear");
			Check(Ep(side, e, 5011, 5009, Vah, d) == ESp07Ev.None && e.AwaitInside, S(side) + " awaitInside: a close equal to the edge does not clear");
			ev = Ep(side, e, 5011, 5007, 5009, d);
			Check((ev & ESp07Ev.AwaitCleared) != 0 && (ev & ESp07Ev.Poke) != 0 && !e.AwaitInside, S(side) + " awaitInside cleared on val < c < vah; that bar tested as a new poke");
			Check(e.Inside == 1 && e.Beyond == 0, S(side) + " poke bar close inside counted once");
			ev = Ep(side, e, 5009, 5006, Vah, d);
			Check((ev & ESp07Ev.Failed) == 0 && e.Inside == 0 && e.Active, S(side) + " close equal to the edge resets the inside count");
			ev = Ep(side, e, 5009, 5005, 5008, d);
			Check((ev & ESp07Ev.Failed) == 0 && e.Inside == 1, S(side) + " one close inside is not yet a failure");
			ev = Ep(side, e, 5008, 5004.5, 5007, d);
			Check((ev & ESp07Ev.Failed) != 0 && !e.Active && !e.AwaitInside, S(side) + " failure after exactly 1 close beyond? no: poke close beyond, then edge close, then 2 inside");

			// Failure after exactly 1 close beyond and 2 inside; failure extreme over the episode.
			e.Reset();
			Ep(side, e, 5011, 5007, 5010.75, d);          // poke, close beyond (beyond 1)
			Ep(side, e, 5011, 5006, 5009, d);             // inside 1
			ev = Ep(side, e, 5009, 5005.5, 5008, d);      // inside 2 -> failure
			double ext = side > 0 ? e.Extreme : M(side, e.Extreme);
			Check((ev & ESp07Ev.Failed) != 0 && Near(ext, 5005.5), S(side) + " failure after 1 close beyond and 2 inside; failure extreme over the episode (" + ext + ")");

			// Poke bar closing inside: its own close counts as the first inside close.
			e.Reset();
			Ep(side, e, 5011, 5007, 5009, d);
			Check(e.Inside == 1, S(side) + " poke bar closing inside counts once");
			ev = Ep(side, e, 5009, 5006, 5008, d);
			Check((ev & ESp07Ev.Failed) != 0, S(side) + " poke inside + one more inside = failure");

			// Warm-up: no poke while delta is NaN.
			e.Reset();
			ev = Ep(side, e, 5012, 5008, 5011, double.NaN);
			Check((ev & ESp07Ev.Warmup) != 0 && !e.Active, S(side) + " ATR5 NaN -> warmup, no poke");
		}
	}
}
