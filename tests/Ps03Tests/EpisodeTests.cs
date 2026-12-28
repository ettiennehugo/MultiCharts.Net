using System;
using PowerLanguage.Function;

// _Ps03Episode (spec 29 section 4 steps 2-4, section 5a, locked items 3 and 11): poke at VAH + delta, the poke bar's close counted once, acceptance and the
// awaitInside re-arm, consecutive inside closes, an edge close resetting the count, confirmation time, warm-up. Short prices are written out; the long side
// replays them mirrored around 5000 (VAH 5010 <-> VAL 4990).
static partial class Program
{
	const double D = 0.5;   // delta = max(2 ticks, 0.10 x ATR5) with ATR5 <= 5

	/// <summary>One 5-minute bar written as the short-side prices (high, low, close), mirrored for the long episode.</summary>
	static EPs03Ev B(_Ps03Episode ep, int hh, int mm, double h, double l, double c, int maxBeyond = 1, int inside = 2, double delta = D)
	{
		int side = ep.Side;
		double hi = side < 0 ? h : M(side, l), lo = side < 0 ? l : M(side, h), cl = M(side, c);
		return ep.Bar(T(hh, mm), hi, lo, cl, Vah, Val, delta, maxBeyond, inside);
	}
	static bool Has(EPs03Ev ev, EPs03Ev f) { return (ev & f) == f; }

	static void Episodes()
	{
		foreach (int side in new[] { -1, +1 })
		{
			string s = S(side) + " ";
			// Poke at exactly VAH + delta, close back inside: beyond 0, inside 1; a second inside close confirms (InsideCloses 2).
			var e = new _Ps03Episode(side);
			Check(B(e, 9, 35, 5010.25, 5005, 5009) == EPs03Ev.None && !e.Active, s + "a high 1 tick short of VAH + delta is not a poke");
			EPs03Ev ev = B(e, 9, 40, 5010.5, 5005, 5009);
			Check(Has(ev, EPs03Ev.Poke) && e.Active && e.Beyond == 0 && e.Inside == 1 && Near(e.Extreme, M(side, 5010.5)) && e.PokeTime == T(9, 40) && !e.Confirmed, s + "poke at exactly VAH + delta: beyond 0, inside 1, extreme and time recorded");
			ev = B(e, 9, 45, 5009.5, 5006, 5008);
			Check(Has(ev, EPs03Ev.Confirmed) && e.Confirmed && e.Inside == 2 && e.InsideDoneTime == T(9, 45), s + "2 consecutive closes back inside confirm; the completing bar time is kept");
			ev = B(e, 9, 50, 5009, 5005, 5007);
			Check(ev == EPs03Ev.None && e.Confirmed && e.Inside == 3 && e.InsideDoneTime == T(9, 45), s + "a further inside close keeps the confirmation and its time");
			// A later close at or above VAH clears the confirmation; the count must be rebuilt.
			ev = B(e, 9, 55, 5010.25, 5008, 5010);
			Check(Has(ev, EPs03Ev.Unconfirmed) && !e.Confirmed && e.Inside == 0 && e.Beyond == 0 && e.Active, s + "a close exactly at the edge resets the inside count (neither beyond nor inside)");
			B(e, 10, 0, 5009, 5005, 5008);
			Check(!e.Confirmed && e.Inside == 1, s + "the count rebuilds from 1");
			B(e, 10, 5, 5009, 5005, 5008);
			Check(e.Confirmed && e.InsideDoneTime == T(10, 5), s + "re-confirmed on the rebuilt count with the new completion time");
			// The poke extreme extends while the episode lives.
			B(e, 10, 10, 5011.5, 5008, 5009);
			Check(Near(e.Extreme, M(side, 5011.5)), s + "the poke extreme extends to the episode's highest high (long: lowest low)");

			// The poke bar's own close beyond counts once: one more close beyond is still allowed; a second ends the episode (accepted).
			var a = new _Ps03Episode(side);
			ev = B(a, 9, 40, 5012, 5009, 5011);
			Check(Has(ev, EPs03Ev.Poke) && a.Beyond == 1 && a.Inside == 0 && a.Active, s + "poke bar closing beyond: beyond 1 (counted once, the fixed double count)");
			ev = B(a, 9, 45, 5011, 5008, 5009);
			Check(a.Active && a.Beyond == 1 && a.Inside == 1, s + "a close back inside after the poke bar");
			ev = B(a, 9, 50, 5011, 5009, 5010.5);
			Check(Has(ev, EPs03Ev.Accepted) && !a.Active && a.AwaitInside && !a.Confirmed, s + "a second close beyond (> MaxClosesBeyond 1) ends the episode as accepted and sets awaitInside");
			// A session holding beyond the edge does not restart episodes (locked item 11).
			Check(B(a, 9, 55, 5015, 5011, 5013) == EPs03Ev.None && !a.Active, s + "awaitInside: a bar beyond VAH + delta with a close beyond starts no poke");
			Check(B(a, 10, 0, 5016, 5010.5, 5014) == EPs03Ev.None && !a.Active, s + "awaitInside: still no restart while price holds beyond the edge");
			Check(B(a, 10, 5, 5011, 5009, 5010) == EPs03Ev.None && a.AwaitInside, s + "awaitInside: a close equal to the near edge does not clear it (R3)");
			Check(B(a, 10, 10, 5000, 4985, 4990) == EPs03Ev.None && a.AwaitInside, s + "awaitInside: a close equal to the far edge does not clear it (R3)");
			ev = B(a, 10, 15, 5011, 5007, 5009);
			Check(Has(ev, EPs03Ev.AwaitCleared) && Has(ev, EPs03Ev.Poke) && !a.AwaitInside && a.Active && a.Beyond == 0 && a.Inside == 1 && a.PokeTime == T(10, 15),
				s + "the first close strictly inside value clears awaitInside and that bar is tested as a new poke (high >= VAH + delta, close inside)");
			var a2 = new _Ps03Episode(side);
			B(a2, 9, 40, 5012, 5009, 5011); B(a2, 9, 45, 5012, 5010.5, 5011);
			Check(!a2.Active && a2.AwaitInside, s + "accepted after two closes beyond");
			ev = B(a2, 9, 50, 5009.75, 5004, 5005);
			Check(Has(ev, EPs03Ev.AwaitCleared) && !Has(ev, EPs03Ev.Poke) && !a2.Active && !a2.AwaitInside, s + "the clearing bar without VAH + delta clears awaitInside but is no poke");
			ev = B(a2, 9, 55, 5010.5, 5004, 5006);
			Check(Has(ev, EPs03Ev.Poke) && a2.Active, s + "a later bar may then poke");

			// InsideCloses 1: the poke bar's own close inside confirms at once (sweep cell {1}).
			var one = new _Ps03Episode(side);
			ev = B(one, 9, 40, 5011, 5006, 5008, 1, 1);
			Check(Has(ev, EPs03Ev.Poke) && Has(ev, EPs03Ev.Confirmed) && one.Confirmed && one.InsideDoneTime == T(9, 40), s + "InsideCloses 1: the poke bar closing inside confirms");
			// MaxClosesBeyond 0: a poke bar closing beyond is accepted at once.
			var zero = new _Ps03Episode(side);
			ev = B(zero, 9, 40, 5012, 5009, 5011, 0, 2);
			Check(Has(ev, EPs03Ev.Poke) && Has(ev, EPs03Ev.Accepted) && zero.AwaitInside && !zero.Active, s + "MaxClosesBeyond 0: the poke bar's close beyond is already acceptance");
			// Warm-up: delta NaN (ATR5 not warm) -> no poke.
			var w = new _Ps03Episode(side);
			ev = B(w, 9, 40, 5020, 5005, 5009, 1, 2, double.NaN);
			Check(Has(ev, EPs03Ev.Warmup) && !w.Active, s + "ATR5 NaN in warm-up: warmup, no poke");
			// A gap open beyond the edge: the first RTH 5-minute bar is the poke (locked item 3).
			var g = new _Ps03Episode(side);
			ev = B(g, 9, 35, 5016, 5013, 5014);
			Check(Has(ev, EPs03Ev.Poke) && g.Beyond == 1 && g.PokeTime == T(9, 35), s + "gap open beyond VAH: the first RTH 5-minute bar is the poke");
			// Reset (day change) clears the episode and awaitInside.
			a.Reset();
			Check(!a.Active && !a.AwaitInside && !a.Confirmed && a.Beyond == 0 && a.Inside == 0 && double.IsNaN(a.Extreme), s + "Reset clears the episode and awaitInside");
			// Exact boundary: a close equal to VAH on the poke bar counts neither way.
			var eq = new _Ps03Episode(side);
			B(eq, 9, 40, 5011, 5008, 5010);
			Check(eq.Active && eq.Beyond == 0 && eq.Inside == 0, s + "poke bar closing exactly at the edge: beyond 0, inside 0");
		}
		// The two episodes are independent: an upside acceptance does not block the downside episode.
		var up = new _Ps03Episode(-1); var dn = new _Ps03Episode(+1);
		up.Bar(T(9, 40), 5012, 5009, 5011, Vah, Val, D, 1, 2); up.Bar(T(9, 45), 5012, 5010.5, 5011, Vah, Val, D, 1, 2);
		EPs03Ev d = dn.Bar(T(9, 50), 4995, 4989, 4991, Vah, Val, D, 1, 2);
		Check(up.AwaitInside && Has(d, EPs03Ev.Poke) && dn.Active, "episodes: the upside awaitInside does not block a downside poke");
	}
}
