using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps13Book (spec 49 sections 4, 5, 5a, 7): the section 10 setup vectors, long and short. Prices are written as distances from the level on the breakout
// (approach) side: near = the bar's extreme nearest the level (negative = through it), far = the other extreme, close = the close.
static partial class Program
{
	const double Lv = 5000;
	static int s_sizeCalls, s_sizeQ = 2;
	static int Size(int side, double entry) { s_sizeCalls++; return s_sizeQ; }
	static readonly DateTime D0 = new DateTime(2024, 6, 3);   // a Monday

	static _Ps13Book NewBook(bool hl = false, double ft = 0, int validSessions = 5)
	{
		s_sizeCalls = 0; s_sizeQ = 2;
		return new _Ps13Book { Tick = Tick, Bpv = Bpv, HlMode = hl, FollowThroughFrac = ft, ValidSessions = validSessions, HlBars = 6 };
	}

	/// <summary>A closed Data1 bar on calendar day d (0 = Mon 2024-06-03) at ET hh:mm. RTH value bar: ET close in (09:30, 16:00]; entryOpen(): ET close before 15:30
	/// in RTH and in the evening (gxPastFlatCutoff is false there); trading day = the next date from 18:00 ET.</summary>
	static _Ps13Bar Bar(int s, int d, int hh, int mm, double near, double far, double close)
	{
		var t = new TimeSpan(hh, mm, 0);
		var b = new _Ps13Bar();
		b.Day = D0.AddDays(d + (t >= new TimeSpan(18, 0, 0) ? 1 : 0));
		b.CloseEt = t;
		b.Rth = t > new TimeSpan(9, 30, 0) && t <= new TimeSpan(16, 0, 0);
		b.EntryOpen = !(t >= new TimeSpan(15, 30, 0) && t < new TimeSpan(18, 0, 0));
		if (s > 0) { b.Low = Lv + near; b.High = Lv + far; } else { b.High = Lv - near; b.Low = Lv - far; }
		b.Close = Lv + s * close;
		return b;
	}

	/// <summary>Arms a level at Lv: structural stop 5 points beyond (0.10 x ATR200d 50), widened to the 14-tick floor when closer, target 2R.</summary>
	static bool ArmAt(_Ps13Book k, int s, _Ps13Bar b, double stopDist = 5, int floorTicks = 14)
	{
		double st = Lv - s * stopDist;
		double wd = _Ps13Rules.Widen(s, Lv, st, floorTicks * Tick);
		double tg = _Ps13Rules.Target(s, Lv, st, 2.0);
		double boxH = s > 0 ? Lv + 2 : Lv + 4, boxL = s > 0 ? Lv - 4 : Lv - 2;
		k.Begin();
		return k.Arm(b, s, Lv, boxH, boxL, st, wd, tg, Size);
	}

	static void StepAt(_Ps13Book k, _Ps13Bar b) { k.Begin(); k.Session(b); k.Step(b, Size); }
	static bool Has(_Ps13Book k, string key) { foreach (string e in k.Events) if (e.StartsWith(key + "|", StringComparison.Ordinal)) return true; return false; }
	static bool Sent(_Ps13Book k) { return (k.Act & (_Ps13Act.SendLimit | _Ps13Act.SendStop)) != 0 && k.Working; }
	static bool Disarmed(_Ps13Book k) { return (k.Act & _Ps13Act.Disarm) != 0; }

	static void Setup()
	{
		foreach (int s in new[] { +1, -1 })
		{
			string p = S(s) + " ";
			_Ps13Book k;

			// armed overnight; first send at the 09:45 close passes the check; limit only on RTH value bars from 09:45 to the cut-off, never in the evening
			k = NewBook();
			Check(ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6)), p + "armed overnight");
			Check(!Sent(k) && k.Live, p + "a level armed outside the entry window is not sent on its arming bar");
			StepAt(k, Bar(s, 0, 9, 40, 2, 4, 3));
			Check(!Sent(k) && k.Live, p + "no send before 09:45 ET");
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			Check(Sent(k) && (k.Act & _Ps13Act.Plan) != 0 && k.CheckedDay == D0, p + "first send at the 09:45 close after the first-send check (exitPlan on the first send)");
			StepAt(k, Bar(s, 0, 10, 0, 1, 4, 3));
			Check(Sent(k) && (k.Act & _Ps13Act.Plan) == 0 && !Disarmed(k), p + "re-sent on the next RTH bar without a new plan flag");
			StepAt(k, Bar(s, 0, 15, 30, 1, 4, 3));
			Check(!Sent(k) && k.Live && Has(k, "entry-paused") && Disarmed(k), p + "cut-off: limit cancelled (entry-paused), GX disarmed, level kept");
			StepAt(k, Bar(s, 0, 19, 0, 1, 4, 3));
			Check(!Sent(k) && k.Live, p + "never sent in the evening session");

			// arming bar is not a touch; armed inside the window: sent on the arming bar, no check
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 11, 0, -1, 8, 6));
			Check(k.Live && Sent(k) && k.CheckedDay == D0 && s_sizeCalls == 1, p + "armed inside the window: sent on its arming bar, the check skipped, the arming bar's range never a touch");
			StepAt(k, Bar(s, 0, 11, 1, 1, 5, 3));
			Check(k.Live && Sent(k), p + "the next bar without a touch keeps the limit working");
			StepAt(k, Bar(s, 0, 11, 2, 0, 3, 1));
			Check(!k.Live && Has(k, "touch-unfilled") && Disarmed(k), p + "first touch with the limit working, not filled: level spent, GX disarmed");

			// first-send check: traded through overnight -> crossed-before-window
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 3, 0, -0.25, 4, 2));
			Check(k.Live && Has(k, "touch-outside-rth"), p + "an overnight crossing is logged touch-outside-rth and does not spend the level yet");
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			Check(!k.Live && Has(k, "crossed-before-window") && !Sent(k), p + "first-send check: traded through overnight -> crossed-before-window");

			// last close not on the approach side -> crossed-before-window
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 0, 2, 0));
			Check(!k.Live && Has(k, "crossed-before-window"), p + "first-send check: close at the level (not on the approach side) -> crossed-before-window");

			// a touch to exactly the level before 09:45 does not spend; a crossing on the 09:45 check bar itself does
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 35, 0, 3, 2));
			Check(k.Live && !Has(k, "touch-outside-rth"), p + "an RTH touch exactly at the level at 09:35 does not spend the level");
			StepAt(k, Bar(s, 0, 9, 45, 1, 3, 2));
			Check(k.Live && Sent(k), p + "the check passes after a touch that only reached the level");
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, -0.25, 3, 2));
			Check(!k.Live && Has(k, "crossed-before-window"), p + "a trade through on the 09:45 check bar itself is one of the 09:31-09:45 crossings -> crossed-before-window");

			// later session's first send after entry-paused re-runs the check; a crossing since the last check -> crossed-before-window
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			StepAt(k, Bar(s, 0, 15, 30, 2, 4, 3));
			Check(Has(k, "entry-paused") && k.Live, p + "entry-paused at the cut-off");
			StepAt(k, Bar(s, 1, 10, 0, 2, 4, 3));
			Check(k.Live && Sent(k) && k.CheckedDay == D0.AddDays(1), p + "next session: the check re-runs at the first send and passes without a crossing");
			StepAt(k, Bar(s, 1, 15, 30, 2, 4, 3));
			StepAt(k, Bar(s, 1, 20, 0, -0.5, 4, 2));
			StepAt(k, Bar(s, 2, 9, 45, 2, 4, 3));
			Check(!k.Live && Has(k, "crossed-before-window"), p + "a crossing in the evening after the last check -> crossed-before-window at the next session's first send");

			// RTH touch after this session's check with no limit resting (blackout) spends the level
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			var bb = Bar(s, 0, 9, 45, 2, 4, 3); bb.Blackout = true;
			StepAt(k, bb);
			Check(k.Live && !Sent(k) && Has(k, "event-blackout") && k.CheckedDay == D0, p + "blackout at the first send: check passed, limit paused (event-blackout), level kept");
			var bn = Bar(s, 0, 9, 46, 2, 4, 3); bn.News = true;
			StepAt(k, bn);
			Check(k.Live && !Sent(k) && Has(k, "news"), p + "news window: limit paused (news), level kept");
			StepAt(k, Bar(s, 0, 9, 47, 0, 3, 1));
			Check(!k.Live && Has(k, "touch-unfilled"), p + "an RTH touch after the check with no limit resting still spends the level (first touch)");


			// Analyst audit of #311: once this session's first-send check passes, the first-send bar's own touch (reaching the level, not through it) is the first touch
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 0, 3, 2));
			Check(!k.Live && Has(k, "touch-unfilled") && !Sent(k) && s_sizeCalls == 0, p + "first-send bar: an exact touch at 09:45 after the check passes spends the level (touch-unfilled), nothing sent or sized");
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 50, 0, 3, 2));
			Check(!k.Live && Has(k, "touch-unfilled") && !Sent(k), p + "first-send bar at 09:50 (no 09:45 bar): an exact touch spends the level");
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			StepAt(k, Bar(s, 0, 15, 30, 2, 4, 3));
			Check(k.Live && Has(k, "entry-paused"), p + "resend: entry-paused at the cut-off");
			s_sizeCalls = 0;
			StepAt(k, Bar(s, 1, 10, 0, 0, 3, 2));
			Check(!k.Live && Has(k, "touch-unfilled") && !Sent(k) && s_sizeCalls == 0, p + "later session's first send after entry-paused: an exact touch on the resend bar spends the level, no resend");
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			var bt = Bar(s, 0, 9, 45, 0, 3, 2); bt.Blackout = true;
			StepAt(k, bt);
			Check(!k.Live && Has(k, "touch-unfilled") && !Has(k, "event-blackout") && !Sent(k), p + "blackout first-send bar: the check passes and the bar's own exact touch spends the level");
			k = NewBook(true);
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 0, 3, 1));
			Check(k.Live && k.Hl == _Ps13Book.HlWait && (k.Act & _Ps13Act.HlTouch) != 0 && k.CheckedDay == D0 && !Sent(k), p + "Hl: an exact touch on the first-send bar starts the HL wait");
			k = NewBook(true);
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, -0.25, 3, 1));
			Check(!k.Live && Has(k, "crossed-before-window"), p + "Hl: a trade through on the first-send bar is still a crossing (crossed-before-window)");

			// Hl: HlBars counts the 5-minute bars after the touch bar; the bucket holding a mid-bucket touch is neither counted nor the HL
			k = NewBook(true);
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			StepAt(k, Bar(s, 0, 9, 52, 0, 3, 1));
			Check(k.Hl == _Ps13Book.HlWait && k.SkipTouchBucket, p + "Hl: a 09:52 touch is inside the 09:55 bucket");
			for (int i = 0; i <= 6; i++)
			{
				var fh = Bar(s, 0, 9, 55 + 5 * i, 0.5, 3, 2); fh.FiveDone = true; fh.FiveHigh = s > 0 ? Lv + 3 : Lv - 0.5; fh.FiveLow = s > 0 ? Lv + 0.5 : Lv - 3; fh.FiveClose = fh.Close;
				if (i == 0) { fh.PrevFiveHigh = s > 0 ? Lv + 2 : Lv + 0.25; fh.PrevFiveLow = s > 0 ? Lv - 0.25 : Lv - 2; }   // would be an HL if counted
				else { fh.PrevFiveHigh = s > 0 ? Lv + 4 : Lv - 1; fh.PrevFiveLow = s > 0 ? Lv + 1 : Lv - 4; }
				StepAt(k, fh);
				if (i == 0) Check(k.Hl == _Ps13Book.HlWait && !Sent(k) && k.FiveCount == 0 && !k.SkipTouchBucket, p + "Hl: the touch bucket (09:55) is not counted and cannot be the HL");
				else if (i < 6) Check(k.Hl == _Ps13Book.HlWait && k.FiveCount == i, p + "Hl: " + i + " 5-minute bars counted after the touch bucket");
			}
			Check(!k.Live && Has(k, "hl-timeout"), p + "Hl: six 5-minute bars after the touch bucket without an HL -> hl-timeout");

			// size-0 keeps the level and retries
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 1, 0, 3, 8, 6));
			s_sizeQ = 0;
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			Check(k.Live && !Sent(k) && Has(k, "size-0"), p + "size-0: level kept");
			Check(k.Events.Count > 0 && k.Events[k.Events.Count - 1].Contains("risk$/ct(250.00)"), p + "skip lines after the arm carry risk$/ct (5 points x 50)");
			s_sizeQ = 3;
			StepAt(k, Bar(s, 0, 9, 46, 2, 4, 3));
			Check(Sent(k) && k.Q == 3 && (k.Act & _Ps13Act.Plan) != 0, p + "size-0 retried on a later bar: sent with the recomputed q");

			// follow-through met / not met before a retest
			k = NewBook(false, 1.0);
			ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6));
			Check(k.Live && !Sent(k) && !k.FtMet, p + "FollowThroughFrac 1: armed in the window but not eligible until follow-through");
			StepAt(k, Bar(s, 0, 11, 1, 2, 5, 3));
			Check(k.Live && !k.FtMet && !Sent(k), p + "follow-through not met: no limit");
			StepAt(k, Bar(s, 0, 11, 2, 0, 3, 1));
			Check(!k.Live && Has(k, "no-follow-through"), p + "touch before follow-through -> no-follow-through, level spent");
			k = NewBook(false, 1.0);
			ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 11, 1, 5, 8, 7));   // box far edge 2 (long boxH = Lv + 2) + 6 width = 8
			Check(k.Live && k.FtMet && Sent(k) && k.CheckedDay == D0, p + "follow-through met inside the window: first-send check runs and the limit is sent");

			// opposite (and same-side) breakout replaces; side-off
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6));
			k.Begin(); k.Replace();
			Check(!k.Live && Has(k, "level-replaced") && Disarmed(k), p + "a newer breakout replaces the live level and cancels its limit");
			ArmAt(k, -s, Bar(-s, 0, 11, 15, 3, 8, 6));
			Check(k.Live && k.Side == -s, p + "the opposite-side breakout's level is armed");
			k = NewBook(); k.LongAllowed = s < 0; k.ShortAllowed = s > 0;
			Check(!ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6)) && !k.Live && Has(k, "side-off"), p + "side-off: level spent");

			// session counted on the first RTH value bar; validity 5 sessions, expiry on the 6th
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 31, 3, 8, 6));
			Check(k.Sessions == 0, p + "the arming session is not counted");
			StepAt(k, Bar(s, 0, 19, 0, 3, 8, 6));
			Check(k.Sessions == 0, p + "the 18:00 ET trading-day change does not count a session (counted on the first RTH value bar)");
			for (int d = 1; d <= 5; d++) StepAt(k, Bar(s, d, 9, 31, 3, 8, 6));
			Check(k.Live && k.Sessions == 5, p + "valid through 5 sessions after the arming session");
			StepAt(k, Bar(s, 6, 9, 31, 3, 8, 6));
			Check(!k.Live && Has(k, "level-expired"), p + "expired on the 6th session's first RTH value bar");

			// roll reset clears
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6));
			k.Begin(); k.RollReset();
			Check(!k.Live && Has(k, "roll-window") && Disarmed(k), p + "rollResetOn(1): level cleared, pending limit cancelled (GX disarmed)");
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6));
			var br = Bar(s, 0, 11, 1, 2, 4, 3); br.RollWindow = true;
			StepAt(k, br);
			Check(k.Live && !Sent(k) && Has(k, "roll-window") && Disarmed(k), p + "roll-window day: limit cancelled, level kept, no send");

			// StopOk on the structural and the widened stop before proposeSize
			k = NewBook();
			Check(!ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6), 0, 14) && Has(k, "stop-beyond-entry") && s_sizeCalls == 0, p + "regression: structural stop on the level with floor 14 -> stop-beyond-entry before proposeSize");
			k = NewBook();
			Check(!ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6), 0, 0) && Has(k, "stop-beyond-entry") && s_sizeCalls == 0, p + "regression: structural stop on the level with floor 0 -> stop-beyond-entry before proposeSize");
			k = NewBook();
			Check(ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6), 2, 14) && Near(k.Widened, Lv - s * 3.5) && Near(k.Target, Lv + s * 4), p + "widened from the stored floor (14 ticks); target 2 x the structural risk");

			// same-bar fill and exit never resends
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6));
			var bf = Bar(s, 0, 11, 1, -1, 3, 1);
			Check(k.WorkingReached(bf), p + "a touch of the working limit is judged after exitBar()");
			k.Begin(); k.FillAndExit();
			Check(!k.Live && !Disarmed(k), p + "same-bar fill and exit: level spent, no disarm needed");
			StepAt(k, Bar(s, 0, 11, 2, 2, 4, 3));
			Check(!Sent(k), p + "same-bar fill and exit: never re-sent");
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 11, 0, 3, 8, 6));
			k.Begin(); k.Filled();
			Check(!k.Live, p + "a fill spends the level");

			// in a position: a touch does not spend, sends wait (position-open)
			k = NewBook();
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			var bp = Bar(s, 0, 10, 0, 0, 3, 1); bp.Flat = false;
			StepAt(k, bp);
			Check(k.Live && !Sent(k) && Has(k, "position-open"), p + "a position is open: the level is kept, nothing is sent");

			// HL variant
			k = NewBook(true);
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			Check(k.Live && !Sent(k) && k.CheckedDay == D0, p + "Hl: the first-send check applies, no resting limit");
			StepAt(k, Bar(s, 0, 9, 50, 0, 3, 1));
			Check(k.Hl == _Ps13Book.HlWait && (k.Act & _Ps13Act.HlTouch) != 0 && !k.SkipTouchBucket, p + "Hl: the first RTH touch after 09:45 starts the HL wait (the touch spends the level)");
			var f1 = Bar(s, 0, 9, 55, 0.5, 3, 2); f1.FiveDone = true; f1.FiveHigh = s > 0 ? Lv + 3 : Lv - 0.5; f1.FiveLow = s > 0 ? Lv + 0.5 : Lv - 3; f1.FiveClose = f1.Close;
			f1.PrevFiveHigh = s > 0 ? Lv + 2 : Lv + 0.25; f1.PrevFiveLow = s > 0 ? Lv - 0.25 : Lv - 2;
			StepAt(k, f1);
			Check(k.Hl == _Ps13Book.HlStop && Sent(k) && (k.Act & _Ps13Act.SendStop) != 0 && Near(k.StopPx, s > 0 ? Lv + 3.25 : Lv - 3.25) && (k.Act & _Ps13Act.Plan) != 0, p + "Hl: the HL within HlBars sends a stop 1 tick beyond it");
			StepAt(k, Bar(s, 0, 15, 30, 2, 2.5, 2));
			Check(!k.Live && Has(k, "touch-unfilled") && Disarmed(k), p + "Hl: the stop is cancelled unfilled at the entry cut-off, level spent");
			k = NewBook(true);
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			StepAt(k, Bar(s, 0, 9, 50, 0, 3, 1));
			for (int i = 1; i <= 6; i++)
			{
				var fb = Bar(s, 0, 9, 50 + 5 * i, 0.5, 3, 2); fb.FiveDone = true; fb.FiveHigh = s > 0 ? Lv + 3 : Lv - 0.5; fb.FiveLow = s > 0 ? Lv + 0.5 : Lv - 3; fb.FiveClose = fb.Close;
				fb.PrevFiveHigh = s > 0 ? Lv + 4 : Lv - 1; fb.PrevFiveLow = s > 0 ? Lv + 1 : Lv - 4;   // no HL (lower low / higher high)
				StepAt(k, fb);
				if (i < 6) Check(k.Hl == _Ps13Book.HlWait, p + "Hl: still waiting after " + i + " 5-minute bars");
			}
			Check(!k.Live && Has(k, "hl-timeout"), p + "Hl: no HL within HlBars (6) -> hl-timeout");
			k = NewBook(true);
			ArmAt(k, s, Bar(s, 0, 2, 0, 3, 8, 6));
			StepAt(k, Bar(s, 0, 9, 45, 2, 4, 3));
			StepAt(k, Bar(s, 0, 9, 52, 0, 3, 1));
			// after a 09:52 touch: the touch bucket's own close back through the level still fails
			var ff = Bar(s, 0, 9, 55, -1, 3, -0.25);ff.FiveDone = true; ff.FiveHigh = s > 0 ? Lv + 3 : Lv + 1; ff.FiveLow = s > 0 ? Lv - 1 : Lv - 3; ff.FiveClose = ff.Close;
			StepAt(k, ff);
			Check(!k.Live && Has(k, "hl-failed"), p + "Hl: a 5-minute close back through the level -> hl-failed");
		}
	}
}
