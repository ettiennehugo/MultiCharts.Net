using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Dv07Book (spec 53 sections 4, 5, 5a, 7): the section 10 setup vectors, long and short. Levels: lower 4990 (long), upper 5010 (short), waist 5000, ATR20d 50
// (structural stop 7.5 points beyond), RTH open 5002. Side-relative bars: near = the bar's extreme nearest side s's level as a distance inside the balance
// (negative = through it), far = the other extreme, close = the close's distance from the level.
static partial class Program
{
	const double Lo = 4990, Up = 5010, Wa = 5000;
	static int s_sizeCalls, s_sizeQ = 2, s_lastSizeSide;
	static int Size(int side, double entry) { s_sizeCalls++; s_lastSizeSide = side; return s_sizeQ; }
	static readonly DateTime D0 = new DateTime(2024, 6, 3);   // a Monday
	static double Lv(int s) { return s > 0 ? Lo : Up; }

	static _Dv07Book NewBook(bool longOk = true, bool shortOk = true)
	{
		s_sizeCalls = 0; s_sizeQ = 2; s_lastSizeSide = 0;
		return new _Dv07Book { Tick = Tick, Bpv = Bpv, FloorTicks = 14, StopAtrFrac = 0.15, LongAllowed = longOk, ShortAllowed = shortOk };
	}

	/// <summary>A closed Data1 bar on calendar day d at ET hh:mm with absolute prices. RTH value bar: ET close in (09:30, 16:00]; entryOpen(): false from 15:30 to 18:00
	/// ET; trading day = the next date from 18:00 ET.</summary>
	static _Dv07Bar Abs(int hh, int mm, double high, double low, double close, int d = 0)
	{
		var t = new TimeSpan(hh, mm, 0);
		var b = new _Dv07Bar();
		b.Day = D0.AddDays(d + (t >= new TimeSpan(18, 0, 0) ? 1 : 0));
		b.CloseEt = t;
		b.Rth = t > new TimeSpan(9, 30, 0) && t <= new TimeSpan(16, 0, 0);
		b.EntryOpen = !(t >= new TimeSpan(15, 30, 0) && t < new TimeSpan(18, 0, 0));
		b.High = high; b.Low = low; b.Close = close;
		return b;
	}

	static _Dv07Bar Bar(int s, int hh, int mm, double near, double far, double close, int d = 0)
	{
		double lv = Lv(s);
		return s > 0 ? Abs(hh, mm, lv + far, lv + near, lv + close, d) : Abs(hh, mm, lv - near, lv - far, lv - close, d);
	}

	static bool FormAt(_Dv07Book k, double open = 5002, double waist = Wa, double atr = 50, bool va = true, int d = 0)
	{
		k.Begin(D0.AddDays(d), false);
		return k.Form(Lo, Up, waist, atr, open, va);
	}

	static void StepAt(_Dv07Book k, _Dv07Bar b) { k.Begin(b.Day, false); k.Step(b, Size); }
	static bool Has(_Dv07Book k, string key) { foreach (string e in k.Events) if (e.StartsWith(key + "|", StringComparison.Ordinal)) return true; return false; }
	static string Ev(_Dv07Book k, string key) { foreach (string e in k.Events) if (e.StartsWith(key + "|", StringComparison.Ordinal)) return e; return ""; }
	static bool Sent(_Dv07Book k, int side) { return (k.Act & _Dv07Act.SendLimit) != 0 && k.WorkSide == side; }
	static bool SentAny(_Dv07Book k) { return (k.Act & _Dv07Act.SendLimit) != 0 && k.WorkSide != 0; }
	static bool Disarmed(_Dv07Book k) { return (k.Act & _Dv07Act.Disarm) != 0; }

	/// <summary>Levels formed and checked at 09:45 with side s sent on the check bar (close 3 points inside side s's level).</summary>
	static _Dv07Book Checked(int s)
	{
		var k = NewBook();
		FormAt(k);
		StepAt(k, Bar(s, 9, 45, 2, 5, 3));
		return k;
	}

	static void Setup()
	{
		_Dv07Book k;

		// balance gate, arm checks (both sides at once)
		k = NewBook();
		Check(FormAt(k) && k.LowerLive && k.UpperLive && !SentAny(k) && s_sizeCalls == 0, "formed: both levels armed, nothing sized or sent on the forming step");
		Check(Near(k.StructL, Lo - 7.5) && Near(k.WideL, Lo - 7.5) && Near(k.StructU, Up + 7.5) && Near(k.WideU, Up + 7.5) && k.Waist == Wa, "arm: stops 0.15 x ATR20d beyond each peak (beyond the 14-tick floor); target = the waist");
		k = NewBook();
		Check(!FormAt(k, 4990) && !k.AnyLive && Has(k, "not-balanced"), "OpenInside: an open equal to the lower peak -> not-balanced, both dropped");
		k = NewBook();
		Check(!FormAt(k, 5010.25) && !k.AnyLive && Has(k, "not-balanced"), "OpenInside: an open above the upper peak -> not-balanced");
		k = NewBook(); k.Balance = _Dv07Balance.VaOverlap;
		Check(!FormAt(k, 5002, Wa, 50, false) && Has(k, "not-balanced") && Ev(k, "not-balanced").Contains("VaOverlap"), "VaOverlap: value areas not overlapping -> not-balanced even with the open inside");
		k = NewBook(); k.Balance = _Dv07Balance.VaOverlap;
		Check(FormAt(k, 5002, Wa, 50, true) && k.LowerLive && k.UpperLive, "VaOverlap: overlap and the open inside -> armed");
		k = NewBook(); k.Balance = _Dv07Balance.Off;
		Check(FormAt(k, 4989) && !k.LowerLive && k.UpperLive && Has(k, "open-beyond-level") && !Has(k, "not-balanced"), "Off: no balance test; the long side whose open is below its level is dropped (open-beyond-level)");
		k = NewBook();
		Check(!FormAt(k, 5002, Wa, 0) && Has(k, "stop-beyond-entry") && s_sizeCalls == 0, "regression: a structural stop at the level (ATR 0) fails StopOk before any proposeSize -> stop-beyond-entry, both spent");
		k = NewBook(); k.FloorTicks = 0;
		Check(FormAt(k, 5002, Wa, 1) && !Has(k, "stop-beyond-entry") && k.StructOf(+1) == Lo - Tick && k.StructOf(-1) == Up + Tick && s_sizeCalls == 0,
			"GX spec rev 1.3 §4.14.4: a 0.15-point structural stop (< 1 tick) with no floor rounds away to 1 tick and passes StopOk (before rev 1.3: stop-beyond-entry)");
		k = NewBook(); k.FloorTicks = 0;
		Check(!FormAt(k, 5002, Wa, 1e-9) && Has(k, "stop-beyond-entry") && s_sizeCalls == 0, "regression: a structural stop only float noise off the level (ATR 1e-9) snaps to the level -> stop-beyond-entry before sizing");
		k = NewBook(); k.Tick = 2;
		Check(FormAt(k) && k.AnyLive, "both stops at least 1 tick beyond with a coarse tick: armed");
		k = NewBook();
		Check(FormAt(k, 5002, Lo) && !k.LowerLive && k.UpperLive && Has(k, "no-target"), "no-target: the waist within 1 tick of the lower level spends the long side only");
		k = NewBook(false, true);
		Check(FormAt(k) && !k.LowerLive && k.UpperLive && Has(k, "side-off") && Ev(k, "side-off").Contains("risk$/ct("), "Side ShortOnly: long side-off (spent) with risk$/ct on the line");

		foreach (int s in new[] { +1, -1 })
		{
			string p = S(s) + " ";

			// 09:31-09:44: crossings remembered, exact touches do not spend
			k = NewBook(); FormAt(k);
			StepAt(k, Bar(s, 9, 31, 3, 6, 4));
			Check(k.LiveOf(s) && !SentAny(k) && !k.Checked, p + "no send before 09:45 ET");
			StepAt(k, Bar(s, 9, 40, -0.25, 3, 2));
			Check(k.LiveOf(s) && !Has(k, "touch-unfilled") && !Has(k, "crossed-before-window"), p + "a 09:40 trade-through does not spend by itself");
			StepAt(k, Bar(s, 9, 45, 2, 5, 3));
			Check(!k.LiveOf(s) && Has(k, "crossed-before-window") && k.Checked, p + "first-send check: a 09:40 trade-through -> crossed-before-window at 09:45");
			Check(Sent(k, -s), p + "the other level is still sent on the check bar");

			k = NewBook(); FormAt(k);
			StepAt(k, Bar(s, 9, 31, -0.25, 3, 2));
			StepAt(k, Bar(s, 9, 45, 2, 5, 3));
			Check(!k.LiveOf(s) && Has(k, "crossed-before-window"), p + "a crossing on the 09:31 forming bar counts for the check");

			k = NewBook(); FormAt(k);
			StepAt(k, Bar(s, 9, 45, 0.5, 4, 0));
			Check(!k.LiveOf(s) && Has(k, "crossed-before-window") && Ev(k, "crossed-before-window").Contains("approach side"), p + "first-send check: a 09:45 close on the level (wrong side) -> crossed-before-window");

			k = NewBook(); FormAt(k);
			StepAt(k, Bar(s, 9, 40, 0, 3, 2));
			Check(k.LiveOf(s) && k.Events.Count == 0, p + "an exact 09:40 touch does not spend");
			StepAt(k, Bar(s, 9, 45, 1, 4, 3));
			Check(k.LiveOf(s) && Sent(k, s) && (k.Act & _Dv07Act.Plan) != 0, p + "the check passes after an exact touch: first send at the 09:45 close with the plan flag");

			k = NewBook(); FormAt(k);
			StepAt(k, Bar(s, 9, 45, -0.25, 4, 2));
			Check(!k.LiveOf(s) && Has(k, "crossed-before-window"), p + "a trade-through on the 09:45 check bar itself -> crossed-before-window");

			// the first-send bar's own touch spends before any sizing or send
			k = NewBook(); FormAt(k);
			StepAt(k, Bar(s, 9, 45, 0, 4, 2));
			Check(!k.LiveOf(s) && Has(k, "touch-unfilled") && Ev(k, "touch-unfilled").Contains("first-send bar") && !Has(k, "crossed-before-window") && s_lastSizeSide != s && !Sent(k, s),
				p + "after the check passes, the 09:45 bar's own exact touch spends the level (touch-unfilled) before sizing");

			// one order per bar, re-send, touch while working
			k = Checked(s);
			Check(Sent(k, s) && s_sizeCalls == 1, p + "one entry order per bar: only the nearer level is sized and sent");
			StepAt(k, Bar(s, 10, 0, 1, 4, 3));
			Check(Sent(k, s) && (k.Act & _Dv07Act.Plan) == 0 && !Disarmed(k), p + "re-sent on the next RTH bar without a new plan flag");
			Check(k.WorkingReached(Bar(s, 10, 1, 0, 3, 1)) && !k.WorkingReached(Bar(s, 10, 1, 0.25, 3, 1)), p + "a working limit reached on a flat bar is judged after exitBar (WorkingReached)");
			StepAt(k, Bar(s, 10, 1, 0, 3, 1));
			Check(!k.LiveOf(s) && Has(k, "touch-unfilled") && Ev(k, "touch-unfilled").Contains("working") && Disarmed(k), p + "first touch with the limit working, not filled: spent, GX disarmed");
			Check(Sent(k, -s) && (k.Act & _Dv07Act.Plan) != 0, p + "the other level is sent next with a new plan (side switch)");

			// switching sides cancels the other side's arm first
			k = Checked(s);
			StepAt(k, Bar(-s, 10, 0, 2, 5, 3));
			Check(Sent(k, -s) && Disarmed(k) && (k.Act & _Dv07Act.Plan) != 0 && k.LiveOf(s), p + "close nearer the other level: side switch cancels the working limit (Disarm) and plans the other side");

			// touch of an unsent level spends it
			k = Checked(-s);
			StepAt(k, Bar(s, 10, 0, 0, 3, 1));
			Check(!k.LiveOf(s) && Has(k, "touch-unfilled") && Ev(k, "touch-unfilled").Contains("not sent"), p + "a touch of the level not sent on the last bar spends it");

			// blackout / news pauses: kept, a touch during the pause spends, resumes after
			k = Checked(s);
			var bb = Bar(s, 10, 0, 2, 5, 3); bb.Blackout = true;
			StepAt(k, bb);
			Check(!SentAny(k) && k.LiveOf(s) && Has(k, "event-blackout") && Disarmed(k), p + "blackout: limit paused (cancelled), level kept");
			bb = Bar(s, 10, 1, 2, 5, 3); bb.Blackout = true;
			StepAt(k, bb);
			Check(!Has(k, "event-blackout") && !SentAny(k), p + "the pause is logged once");
			bb = Bar(s, 10, 2, 0, 5, 1); bb.Blackout = true;
			StepAt(k, bb);
			Check(!k.LiveOf(s) && Has(k, "touch-unfilled") && Ev(k, "touch-unfilled").Contains("paused"), p + "a touch during the blackout pause spends the level");
			k = Checked(s);
			var bn = Bar(s, 10, 0, 2, 5, 3); bn.News = true;
			StepAt(k, bn);
			Check(!SentAny(k) && k.LiveOf(s) && Has(k, "news"), p + "news window: paused, level kept");
			StepAt(k, Bar(s, 10, 1, 2, 5, 3));
			Check(Sent(k, s) && (k.Act & _Dv07Act.Plan) != 0, p + "resent on the next bar outside the window (re-planned)");

			// size-0 keeps the level and retries
			k = NewBook(); FormAt(k); s_sizeQ = 0;
			StepAt(k, Bar(s, 9, 45, 2, 5, 3));
			Check(k.LiveOf(s) && !SentAny(k) && Has(k, "size-0") && Ev(k, "size-0").Contains("risk$/ct("), p + "size-0: level kept, nothing sent, risk$/ct on the line");
			s_sizeQ = 2;
			StepAt(k, Bar(s, 9, 46, 2, 5, 3));
			Check(Sent(k, s), p + "size-0 retried on the next bar");

			// the fill and the same-bar fill and exit use the day's entry
			k = Checked(s);
			k.Begin(D0, false); k.Filled();
			Check(!k.AnyLive && k.AttemptUsed && Has(k, "attempt-used"), p + "a fill drops the other level (attempt-used)");
			StepAt(k, Bar(-s, 10, 5, 0, 3, 1));
			Check(!SentAny(k) && k.Events.Count == 0, p + "one entry per trading day: nothing afterwards");
			k = Checked(s);
			k.Begin(D0, false); k.FillAndExit();
			Check(!k.AnyLive && k.AttemptUsed && !Disarmed(k), p + "same-bar fill and exit (judged after exitBar): the day's entry is used, no disarm needed");
			StepAt(k, Bar(s, 10, 2, 2, 5, 3));
			Check(!SentAny(k), p + "same-bar fill and exit: never re-sent");

			// a position open: touches do not spend
			k = Checked(s);
			var bp = Bar(s, 10, 0, 0, 3, 1); bp.Flat = false;
			StepAt(k, bp);
			Check(k.LiveOf(s) && !SentAny(k) && Has(k, "position-open") && !Has(k, "touch-unfilled"), p + "a position is open: the level is armed but not sent, touches do not spend");

			// outside RTH value bars: no touch, no send
			k = Checked(s);
			var bo = Bar(s, 10, 0, 0, 3, 1); bo.Rth = false;
			StepAt(k, bo);
			Check(k.LiveOf(s) && !SentAny(k) && Disarmed(k) && k.Events.Count == 0, p + "outside RTH value bars: the limit is not resent and a touch does not spend");

			// entry cut-off
			k = Checked(s);
			StepAt(k, Bar(s, 15, 30, 2, 5, 3));
			Check(!k.AnyLive && Has(k, "entry-cutoff") && Disarmed(k) && !SentAny(k), p + "entry cut-off: the pending limit is cancelled and both levels are spent");
			StepAt(k, Bar(s, 9, 45, 2, 5, 3, 1));
			Check(!SentAny(k), p + "no next-session resend");
			k = Checked(s);
			StepAt(k, Bar(s, 15, 30, 0, 5, 1));
			Check(Has(k, "touch-unfilled") && Has(k, "entry-cutoff") && !k.AnyLive, p + "a touch on the cut-off bar is the touch (touch-unfilled), the other level entry-cutoff");

			// rollResetOn(1) and the day reset
			k = Checked(s);
			k.Begin(D0, true);
			Check(!k.AnyLive && Has(k, "roll-window") && Disarmed(k), p + "rollResetOn(1): pending limit cancelled, both levels cleared");
			k = Checked(s);
			k.Begin(D0.AddDays(1), false);
			Check(!k.AnyLive && Disarmed(k) && !k.Formed && !k.Checked && !k.AttemptUsed, p + "day reset: pending limit cancelled, levels and the attempt flag cleared");

			// a roll-window bar (rollOn(1) turning true in the session) cancels and clears
			k = Checked(s);
			var br = Bar(s, 10, 0, 2, 5, 3); br.RollWindow = true;
			StepAt(k, br);
			Check(!k.AnyLive && Has(k, "roll-window") && Disarmed(k) && !SentAny(k), p + "roll-window day: pending limit cancelled, both levels cleared");

			// a forming bar at or after 09:45 (late first RTH bar): the check runs on it
			k = NewBook(); FormAt(k);
			StepAt(k, Bar(s, 9, 50, 2, 5, 3));
			Check(Sent(k, s) && k.Checked, p + "levels formed on a bar at or after 09:45: checked and sent on that bar");
		}

		// equal-distance tie-break at the bar's close
		foreach (double open in new[] { 5002.0, 4998.0, 5000.0 })
		{
			k = NewBook(); FormAt(k, open);
			StepAt(k, Abs(9, 45, 5003, 4997, 5000));
			int want = open > 5000 ? -1 : +1;
			Check(Sent(k, want) && (k.Act & _Dv07Act.Tie) != 0 && k.TieSends == 1 && s_sizeCalls == 1, "equal distance, open " + open + " -> " + (want > 0 ? "lower (long)" : "upper (short)") + ", one order");
		}
		k = NewBook(); k.Begin(D0, false);
		var b0 = Abs(9, 31, 5003, 5001, 5002);
		Check(k.NeedsLevels(b0) && !k.NeedsLevels(Abs(9, 30, 5003, 5001, 5002)), "levels on the day's first RTH value bar only");
		k.Skip("roll-window", "x");
		Check(!k.NeedsLevels(Abs(9, 32, 5003, 5001, 5002)) && Has(k, "roll-window"), "a skipped day (roll-window) forms no levels later in the session");
	}
}
