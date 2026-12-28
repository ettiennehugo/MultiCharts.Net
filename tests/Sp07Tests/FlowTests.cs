using System;
using PowerLanguage.Function;

// Cross-session setup state (spec 40 section 4 steps 1, 3, 4, 7 and Rev 1.1 G4) on _Sp07Book / _Sp07Side, driven the way the host drives them.
static partial class Program
{
	static readonly DateTime D1 = new DateTime(2024, 6, 3), D2 = new DateTime(2024, 6, 4), D3 = new DateTime(2024, 6, 5), D4 = new DateTime(2024, 6, 6);

	// One complete RTH 5-minute bar for the long side: session count, stored-failure re-break, episode.
	static void LongBar(_Sp07Book b, DateTime day, double high, double low, double close, double delta, bool twoSessions)
	{
		b.NewRthSession(day);
		_Sp07Side s = b.Up;
		if (s.HasFailure && !s.Accepted)
		{
			if (_Sp07Rules.RebreakClose(+1, close, s.Edge, delta)) s.RebreakCount++; else s.RebreakCount = 0;
			if (s.RebreakCount >= _Sp07Rules.RebreakCloses) { s.Accepted = true; s.AcceptDay = day; }
		}
		ESp07Ev ev = s.Episode.Bar(high, low, close, b.Vah, b.Val, delta);
		if ((ev & ESp07Ev.Failed) != 0) s.SetFailure(b.Vah, b.Val, s.Episode.Extreme, day, day, b.Session);
		b.HasPrevRth = true; b.PrevLow = low; b.PrevHigh = high;
	}

	static void Expire(_Sp07Book b, bool two)
	{
		int extra = _Sp07Rules.WindowExtra(two);
		foreach (_Sp07Side s in new[] { b.Up, b.Down })
			if (s.HasFailure && !s.Accepted && b.Session - s.FailSession > extra) s.ClearFailure();
	}

	static void FailLong(_Sp07Book b, DateTime day)
	{
		LongBar(b, day, 5011, 5007, 5010.75, 0.5, true);
		LongBar(b, day, 5011, 5006, 5009, 0.5, true);
		LongBar(b, day, 5009, 5005.5, 5008, 0.5, true);
	}

	static void Flow()
	{
		// Failure on day 1, re-break next session carried with the stored edge.
		var b = new _Sp07Book();
		b.Roll(D1); b.LevelOk = true; b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		Check(b.Up.HasFailure && Near(b.Up.Edge, Vah) && Near(b.Up.FailExtreme, 5005.5) && Near(b.Up.W, 10), "flow: day-1 failure stored with edge, failure low and W");
		b.Roll(D2);                                   // day reset keeps the carried failure
		Check(b.Up.HasFailure && !b.AttemptUsed, "flow: day reset keeps the carried failure and clears the attempt");
		b.Vah = 5020; b.Val = 5012;                   // day-2 prior profile differs: the stored edge is used
		b.NewRthSession(D2); Expire(b, true);
		Check(b.Up.HasFailure && b.Session - b.Up.FailSession == 1, "flow: next RTH session is inside TwoSessions");
		LongBar(b, D2, 5012, 5010, 5010.5, 0.5, true);  // = edge + delta: resets
		Check(b.Up.RebreakCount == 0, "flow: close equal to stored edge + delta resets the re-break count");
		LongBar(b, D2, 5012, 5010, 5011, 0.5, true);
		Check(b.Up.RebreakCount == 1 && !b.Up.Accepted, "flow: one re-break close is not acceptance");
		LongBar(b, D2, 5011, 5009, 5010, 0.5, true);
		Check(b.Up.RebreakCount == 0, "flow: a close back resets the consecutive count");
		LongBar(b, D2, 5012, 5010, 5011, 0.5, true);
		LongBar(b, D2, 5013, 5011, 5012, 0.5, true);
		Check(b.Up.Accepted && b.Up.AcceptDay == D2 && Near(b.Up.Edge, Vah), "flow: re-break next session accepted against the stored session-0 edge");

		// Re-break two sessions later ignored (window expired at the second next RTH session).
		b = new _Sp07Book(); b.Roll(D1); b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		b.Roll(D2); b.NewRthSession(D2); Expire(b, true);
		Check(b.Up.HasFailure, "flow: day 2 keeps the failure (TwoSessions)");
		b.Roll(D3); b.NewRthSession(D3); Expire(b, true);
		Check(!b.Up.HasFailure, "flow: re-break two RTH sessions later ignored (window-expired)");

		// SameSession ignores the next-session re-break.
		b = new _Sp07Book(); b.Roll(D1); b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		b.Roll(D2); b.NewRthSession(D2); Expire(b, false);
		Check(!b.Up.HasFailure, "flow: SameSession expires the failure at the next RTH session");

		// A no-RTH date does not count: no RTH bar, no session increment.
		b = new _Sp07Book(); b.Roll(D1); b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		b.Roll(D2);                                   // holiday: no complete RTH bar, NewRthSession not called
		b.Roll(D3); b.NewRthSession(D3); Expire(b, true);
		Check(b.Up.HasFailure && b.Session - b.Up.FailSession == 1, "flow: a no-RTH date does not count toward RebreakWindow");
		b.Roll(D4); b.NewRthSession(D4); Expire(b, true);
		Check(!b.Up.HasFailure, "flow: the session after that expires the failure");

		// Day-2 new failure replaces the carried failure (G4 a).
		b = new _Sp07Book(); b.Roll(D1); b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		b.Roll(D2); b.Vah = 5020; b.Val = 5012; b.NewRthSession(D2); Expire(b, true);
		LongBar(b, D2, 5021, 5017, 5020.75, 0.5, true);
		Check(b.Up.HasFailure && Near(b.Up.Edge, Vah), "flow: a day-2 poke alone does not replace the carried failure");
		LongBar(b, D2, 5021, 5016, 5019, 0.5, true);
		LongBar(b, D2, 5019, 5015, 5018, 0.5, true);
		Check(b.Up.HasFailure && Near(b.Up.Edge, 5020) && Near(b.Up.FailExtreme, 5015) && b.Up.FailSession == b.Session && b.Up.RebreakCount == 0, "flow: day-2 new failure replaces the carried failure with its own edge, low and window start");

		// Day-2 warmup / prior-crosses-roll drops the carried failure (G4 b).
		b = new _Sp07Book(); b.Roll(D1); b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		b.DropCarried();
		Check(!b.Up.HasFailure && !b.Down.HasFailure, "flow: day-2 warmup / prior-crosses-roll drops the carried failure");

		// StartCalc clears carried failures.
		b = new _Sp07Book(); b.Roll(D1); b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		b.Clear();
		Check(!b.Up.HasFailure && b.Session == 0 && b.Day == DateTime.MinValue, "flow: StartCalc clears carried failures");

		// Arm skip consumes the failure (G4 c).
		b = new _Sp07Book(); b.Roll(D1); b.Vah = Vah; b.Val = Val;
		FailLong(b, D1);
		b.AttemptUsed = true; b.Up.ClearFailure();
		Check(b.AttemptUsed && !b.Up.HasFailure, "flow: a consuming arm skip uses the attempt and the failure");

		// HL after re-break only, and HL rules.
		Check(!_Sp07Rules.HlBar(+1, true, 5011, 5013, 5010, 5012, Vah) == false, "flow: HL candidate above VAH");
		var s2 = new _Sp07Side(+1);
		s2.SetFailure(Vah, Val, 5005, D1, D1, 1);
		Check(!s2.Accepted && !s2.HlFound, "flow: no HL before the accepted re-break");
		s2.Accepted = true; s2.HlFound = true; s2.HlLow = 5011; s2.HlBlocked = true;
		Check(_Sp07Rules.HlBroken(+1, 5010.5, 5012, s2.HlLow, 5013), "flow: HL broken before the arm");
		s2.ClearHl();
		Check(!s2.HlFound && s2.Accepted, "flow: HL broken before the arm allows a new HL while the re-break stays accepted");

		// Short mirror of the failure and carried re-break.
		var dn = new _Sp07Episode(-1);
		dn.Bar(5003, 4999.5, 4999.25, Vah, Val, 0.5);
		dn.Bar(5004, 4999, 5001, Vah, Val, 0.5);
		ESp07Ev ev = dn.Bar(5004.5, 5000, 5002, Vah, Val, 0.5);
		Check((ev & ESp07Ev.Failed) != 0 && Near(dn.Extreme, 5004.5), "short mirror: downside failure, failure high over the episode");
		Check(_Sp07Rules.RebreakClose(-1, 4999.25, Val, 0.5) && !_Sp07Rules.RebreakClose(-1, 4999.5, Val, 0.5), "short mirror: re-break close strictly below VAL - delta");
	}
}
