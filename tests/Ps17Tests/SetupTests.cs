using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps17Book (spec 51 section 4 steps 1-8 and "Event semantics", section 5 working-stop lifecycle, section 5a mirror, section 7): the setup state machine, long and short.
// Bars are written side-relative: near = the extreme toward the old side, far = the extreme on the new side, measured from the waist W in the new-side direction.
static partial class Program
{
	static readonly DateTime D0 = new DateTime(2024, 6, 3);
	const double W = 5000, PeakDist = 8;   // old peak W - s x 8, new peak W + s x 8: delta = max(1 tick, 0.10 x 16) = 1.6
	static int s_sizeCalls, s_q = 2, s_scans;

	static int Size(int side, double entry, double structural, double widened) { s_sizeCalls++; return s_q; }

	static _Ps17Book NewBook(bool nextDay = false)
	{
		var k = new _Ps17Book();
		k.ResetRun();
		k.Tick = Tick; k.Bpv = Bpv; k.FloorTicks = 14; k.HlBars = 6; k.WaistTolFrac = 0.10; k.StopFrac = 0.25; k.NextDay = nextDay;
		s_sizeCalls = 0; s_q = 2; s_scans = 0;
		return k;
	}

	static _Ps17Eval Cand(int s)
	{
		var e = new _Ps17Eval();
		e.Double = true; e.Side = s; e.Rows = 60; e.Coverage = 1;
		e.Waist = W; e.OldPeak = W - s * PeakDist; e.NewPeak = W + s * PeakDist; e.Poc = e.NewPeak;
		return e;
	}

	/// <summary>A scan that returns the given evaluations in order (the last one repeats).</summary>
	static Func<_Ps17Bar, _Ps17Eval> Scans(params _Ps17Eval[] list)
	{
		int i = 0;
		return b => { s_scans++; _Ps17Eval e = list[Math.Min(i, list.Length - 1)]; i++; return e; };
	}

	/// <summary>A closed Data1 bar that completes an RTH 5-minute bar at hh:mm ET on day d (RTH value bars 09:31-16:00, entry open before 15:30).</summary>
	static _Ps17Bar F(int s, int d, int hh, int mm, double near, double far, double close, double prevNear = double.NaN, double prevFar = double.NaN)
	{
		var t = new TimeSpan(hh, mm, 0);
		var b = new _Ps17Bar();
		b.Day = D0.AddDays(d + (t >= new TimeSpan(18, 0, 0) ? 1 : 0));
		b.CloseEt = t;
		b.Rth = t > new TimeSpan(9, 30, 0) && t <= new TimeSpan(16, 0, 0);
		b.EntryOpen = !(t >= new TimeSpan(15, 30, 0) && t < new TimeSpan(18, 0, 0));
		b.FiveDone = b.Rth && mm % 5 == 0;
		b.LastRth = b.FiveDone && t == new TimeSpan(16, 0, 0);
		if (s > 0) { b.Low = W + near; b.High = W + far; } else { b.High = W - near; b.Low = W - far; }
		b.Close = W + s * close;
		b.FiveHigh = b.High; b.FiveLow = b.Low; b.FiveClose = b.Close;
		if (!double.IsNaN(prevNear)) { if (s > 0) { b.PrevFiveLow = W + prevNear; b.PrevFiveHigh = W + prevFar; } else { b.PrevFiveHigh = W - prevNear; b.PrevFiveLow = W - prevFar; } }
		b.RthOpen = W - s * 5; b.SessHigh = W + 20; b.SessLow = W - 20;
		return b;
	}

	/// <summary>A closed Data1 bar inside a 5-minute bucket (no 5-minute bar completes).</summary>
	static _Ps17Bar M(int s, int d, int hh, int mm, double near, double far, double close)
	{
		_Ps17Bar b = F(s, d, hh, mm, near, far, close);
		b.FiveDone = false; b.LastRth = false;
		return b;
	}

	static void Step(_Ps17Book k, _Ps17Bar b, Func<_Ps17Bar, _Ps17Eval> scan)
	{
		k.Begin(); k.DayStart(b); k.Lifecycle(b, Size); k.Five(b, scan, Size);
	}
	static bool Has(_Ps17Book k, string key) { foreach (string e in k.Events) if (e.StartsWith(key + "|", StringComparison.Ordinal)) return true; return false; }
	static bool Sent(_Ps17Book k) { return (k.Act & _Ps17Act.SendStop) != 0 && k.State == _Ps17Book.Working && k.Resting; }
	static bool Disarmed(_Ps17Book k) { return (k.Act & _Ps17Act.Disarm) != 0; }

	/// <summary>Freezes a setup at 12:00 and touches at 12:05 (near 1 <= delta 1.6).</summary>
	static _Ps17Book Touched(int s, bool nextDay = false)
	{
		_Ps17Book k = NewBook(nextDay);
		var sc = Scans(Cand(s));
		Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
		Step(k, F(s, 0, 12, 5, 1, 4, 3, 3, 6), sc);
		return k;
	}

	static void Setup()
	{
		foreach (int s in new[] { +1, -1 })
		{
			string p = S(s) + " ";
			_Ps17Book k;
			Func<_Ps17Bar, _Ps17Eval> sc;

			// happy path: no scan before 12:00; the 12:00 bar freezes; the setup bar's own touch is ignored; touch; HL on counted bar 1; stop sent with a plan
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 11, 55, 3, 6, 5), sc);
			Check(s_scans == 0 && k.State == _Ps17Book.None, p + "no shape check before 12:00 ET");
			Step(k, F(s, 0, 12, 0, 0, 6, 5), sc);
			Check(k.State == _Ps17Book.Frozen && (k.Act & _Ps17Act.SetupNow) != 0 && Near(k.Delta, 1.6) && k.Setups == 1 && k.Checks == 1 && k.Doubles == 1, p + "the 12:00 bar freezes the setup (delta 1.6); its own touch (near 0) is not judged");
			Step(k, M(s, 0, 12, 1, -1, 2, 1), sc);
			Check(k.State == _Ps17Book.Frozen, p + "a single Data1 bar reaching the waist is not a touch (completed 5-minute bars only)");
			Step(k, F(s, 0, 12, 5, 1.6, 4, 3, 0, 6), sc);
			Check(k.State == _Ps17Book.HlWait && (k.Act & _Ps17Act.TouchNow) != 0 && s_scans == 1, p + "touch at exactly waist + delta on the next completed bar; the frozen setup is not re-evaluated");
			Step(k, F(s, 0, 12, 10, 1.7, 4, 3, 1.6, 4), sc);
			Check(Sent(k) && (k.Act & _Ps17Act.Plan) != 0 && (k.Act & _Ps17Act.HlNow) != 0 && k.FiveCount == 1 && s_sizeCalls == 1, p + "HL on counted bar 1: stop sent with a plan, sized once");
			Check(Near(k.StopPx, W + s * 4.25) && Near(k.Structural, W - s * 2) && Near(k.Widened, W - s * 2) && Near(k.Target, s > 0 ? W + 20 : W - 20), p + "entry HL high + 1 tick, stop waist - 0.25 x 8, target the session extreme");
			Step(k, M(s, 0, 12, 11, 2, 4, 3), sc);
			Check(Sent(k) && (k.Act & _Ps17Act.Plan) == 0 && !Disarmed(k) && s_sizeCalls == 2, p + "re-sent on the next RTH value bar, q recomputed, no new plan flag");
			Check(k.WorkingReached(M(s, 0, 12, 12, 2, 4.25, 3)) && !k.WorkingReached(M(s, 0, 12, 12, 2, 4, 3)), p + "the working stop is reached at its price (judged after exitBar)");
			k.FillAndExit();
			Step(k, F(s, 0, 12, 15, 1, 4.5, 3, 2, 4), sc);
			Check(k.State == _Ps17Book.Done && !Sent(k) && s_scans == 1, p + "same-bar fill and exit: spent, never re-sent, no new setup that day");
			Step(k, F(s, 1, 12, 0, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.Frozen && s_scans == 2, p + "the next trading day scans again");

			// the touch bar cannot be the HL; HL on counted bar 6 accepted; no HL in 6 -> hl-timeout
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Step(k, F(s, 0, 12, 5, 1, 4, 3, 0.5, 6), sc);
			Check(k.State == _Ps17Book.HlWait && !Sent(k), p + "a touch bar with a higher low and a close above the waist is only the touch, never the HL");
			for (int i = 1; i <= 5; i++) Step(k, F(s, 0, 12, 5 + 5 * i, 1, 4, 3, 1, 4), sc);
			Check(k.State == _Ps17Book.HlWait && k.FiveCount == 5, p + "5 counted bars without an HL keep the wait");
			Step(k, F(s, 0, 12, 35, 1.25, 4, 3, 1, 4), sc);
			Check(Sent(k) && k.FiveCount == 6, p + "HL on counted bar 6 is accepted");
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Step(k, F(s, 0, 12, 5, 1, 4, 3, 3, 6), sc);
			for (int i = 1; i <= 6; i++) Step(k, F(s, 0, 12, 5 + 5 * i, 1, 4, 3, 1, 4), sc);
			Check(k.State == _Ps17Book.Done && Has(k, "hl-timeout"), p + "no HL within 6 counted bars -> hl-timeout (a bar-7 HL is never judged)");
			Step(k, F(s, 0, 12, 40, 1.5, 4, 3, 1, 4), sc);
			Check(!Sent(k) && k.State == _Ps17Book.Done && s_scans == 1, p + "after hl-timeout nothing is sent and no new setup forms (one setup per day)");

			// waist-lost before the touch; the close wins on a bar that also touches; a close equal to waist - delta is a touch, not a crossing
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Step(k, F(s, 0, 12, 5, -2, 2, -1.85, 3, 6), sc);
			Check(k.State == _Ps17Book.Done && Has(k, "waist-lost") && !Has(k, "hl-failed"), p + "a bar that touches and closes beyond waist - delta: the close wins (waist-lost)");
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Step(k, F(s, 0, 12, 5, -2, 2, -1.6, 3, 6), sc);
			Check(k.State == _Ps17Book.HlWait && !Has(k, "waist-lost"), p + "a close equal to waist - delta is not a crossing; the bar is the touch");
			Step(k, F(s, 0, 12, 10, -1, 2, -1.65, -2, 2), sc);
			Check(k.State == _Ps17Book.Done && Has(k, "hl-failed"), p + "after the touch a close beyond waist - delta -> hl-failed");
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Step(k, F(s, 0, 12, 5, 1.7, 6, 3, 3, 6), sc);
			Check(k.State == _Ps17Book.Frozen, p + "a bar staying beyond waist + delta is not a touch");

			// HL with a close at the waist is not an HL; an HL needs a close on the new side
			k = Touched(s);
			Step(k, F(s, 0, 12, 10, 1.5, 4, 0, 1, 4), sc = Scans(Cand(s)));
			Check(k.State == _Ps17Book.HlWait && !Sent(k), p + "a higher low closing at the waist is not the HL");

			// Stop check before proposeSize (AV-07 / VW-04 bug class): an unusable structural stop spends the setup with no sizer call
			k = Touched(s); s_sizeCalls = 0;
			k.OldPeak = double.NaN;
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "stop-beyond-entry") && s_sizeCalls == 0, p + "stop-beyond-entry before proposeSize: setup spent, sizer never called");
			k = Touched(s); s_sizeCalls = 0;
			k.Waist = W + s * 10; k.Delta = 30;   // a waist beyond the HL bar: the structural stop sits beyond the planned entry
			Step(k, F(s, 0, 12, 10, 1.5, 4, 15, 1, 4), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "stop-beyond-entry") && s_sizeCalls == 0, p + "structural stop beyond the planned entry -> stop-beyond-entry, no sizer call");

			// no-target: the session extreme within 1 tick of the entry; DevVah uses the developing VAH / VAL
			k = Touched(s); s_sizeCalls = 0;
			var nt = F(s, 0, 12, 10, 1.5, 4, 3, 1, 4); if (s > 0) nt.SessHigh = W + 4.25; else nt.SessLow = W - 4.25;
			Step(k, nt, Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "no-target") && s_sizeCalls == 0, p + "no-target when the session extreme is not 1 tick beyond the entry; spent before sizing");
			k = Touched(s); k.DevVahTarget = true;
			var dv = F(s, 0, 12, 10, 1.5, 4, 3, 1, 4); dv.DevVah = W + 10; dv.DevVal = W - 10;
			Step(k, dv, Scans(Cand(s)));
			Check(Sent(k) && Near(k.Target, W + s * 10), p + "TargetMode DevVah: the developing VAH (short VAL) at the HL bar");
			k = Touched(s); k.DevVahTarget = true;
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "no-target"), p + "DevVah with no developing value area -> no-target");

			// size-0 spends the setup
			k = Touched(s); s_q = 0;
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "size-0") && !Sent(k), p + "size-0 at the HL spends the setup");
			s_q = 2;

			// size-0 on a working-stop resend (decision 3): the setup is spent, the stop is cancelled (GX disarmed) and never re-sent, unlike PS-13 which kept the level
			k = Touched(s);
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			Check(Sent(k) && k.Q == 2 && s_sizeCalls == 1, p + "resend size-0 setup: HL stop sent at q 2");
			s_q = 0;
			Step(k, M(s, 0, 12, 11, 2, 4, 3), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "size-0") && !Sent(k) && (k.Act & _Ps17Act.SendStop) == 0 && Disarmed(k) && !k.Resting && s_sizeCalls == 2,
				p + "size-0 on the working-stop resend: sized once more, size-0 logged, stop not re-sent, GX disarmed, setup spent");
			Check(!k.WorkingReached(M(s, 0, 12, 12, 2, 9, -9)), p + "after a resend size-0 the stop is not resting: its price is not judged as reached");
			s_q = 2;
			Step(k, M(s, 0, 12, 12, 2, 4, 3), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && !Sent(k) && (k.Act & _Ps17Act.SendStop) == 0 && s_sizeCalls == 2, p + "after a resend size-0 the stop stays spent when size recovers: no resize, no resend");

			// blackout / news HL: skipped, kept, the wait continues; keep-level gates run before the spend-level checks; a skipped HL still counts toward HlBars
			k = Touched(s); s_sizeCalls = 0;
			var hb = F(s, 0, 12, 10, 1.5, 4, 3, 1, 4); hb.Blackout = true; k.OldPeak = double.NaN;
			Step(k, hb, Scans(Cand(s)));
			Check(k.State == _Ps17Book.HlWait && Has(k, "event-blackout") && !Has(k, "stop-beyond-entry") && s_sizeCalls == 0, p + "HL in a blackout: event-blackout, setup kept (checked before the stop check)");
			k.OldPeak = W - s * PeakDist;
			var hn = F(s, 0, 12, 15, 2, 4, 3, 1.5, 4); hn.News = true;
			Step(k, hn, Scans(Cand(s)));
			Check(k.State == _Ps17Book.HlWait && Has(k, "news"), p + "HL in the news window: news, setup kept");
			Step(k, F(s, 0, 12, 20, 2.5, 4, 3, 2, 4), Scans(Cand(s)));
			Check(Sent(k) && k.FiveCount == 3, p + "the next HL outside the window is sent (counted bar 3)");
			k = Touched(s);
			for (int i = 1; i <= 5; i++) Step(k, F(s, 0, 12, 5 + 5 * i, 1, 4, 3, 1, 4), Scans(Cand(s)));
			var h6 = F(s, 0, 12, 35, 1.5, 4, 3, 1, 4); h6.Blackout = true;
			Step(k, h6, Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "event-blackout") && Has(k, "hl-timeout"), p + "an HL skipped in a blackout on counted bar 6 -> hl-timeout");
			// touches and crossings are judged through a blackout
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			var tb = F(s, 0, 12, 5, 1, 4, 3, 3, 6); tb.Blackout = true; tb.News = true;
			Step(k, tb, sc);
			Check(k.State == _Ps17Book.HlWait, p + "a touch inside a blackout / news window is judged");
			// setup detection runs through a blackout
			k = NewBook(); sc = Scans(Cand(s));
			var sb = F(s, 0, 12, 0, 3, 6, 5); sb.Blackout = true;
			Step(k, sb, sc);
			Check(k.State == _Ps17Book.Frozen, p + "setup detection runs through a blackout");

			// working-stop lifecycle: blackout pause (cancelled, kept) and resend; a 5-minute close beyond delta cancels (hl-failed); the cut-off cancels (entry-cutoff)
			k = Touched(s);
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			var pb = M(s, 0, 12, 11, 2, 4, 3); pb.Blackout = true;
			Step(k, pb, Scans(Cand(s)));
			Check(!Sent(k) && Disarmed(k) && k.State == _Ps17Book.Working && Has(k, "event-blackout"), p + "working stop paused in a blackout: not re-sent (cancelled), setup kept");
			Check(!k.WorkingReached(M(s, 0, 12, 12, 2, 9, 3)), p + "a paused stop is not resting: its price is not judged as reached");
			Step(k, M(s, 0, 12, 12, 2, 4, 3), Scans(Cand(s)));
			Check(Sent(k), p + "re-sent on the next bar outside the window");
			Step(k, F(s, 0, 12, 15, -2, 2, -1.75, 1.5, 4), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "hl-failed") && Disarmed(k) && !Sent(k), p + "working stop cancelled by a 5-minute close beyond waist - delta (hl-failed)");
			k = Touched(s);
			Step(k, F(s, 0, 15, 20, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			Step(k, M(s, 0, 15, 30, 2, 4, 3), Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && Has(k, "entry-cutoff") && Disarmed(k), p + "working stop cancelled at the entry cut-off: entry-cutoff, spent, GX disarmed");
			k = Touched(s);
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			k.Begin(); k.RollReset();
			Check(k.State == _Ps17Book.Done && Has(k, "roll-window") && Disarmed(k), p + "rollResetOn(1) clears the setup and cancels the working stop");
			k = Touched(s);
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			Step(k, M(s, 1, 2, 0, 2, 4, 3), Scans(Cand(s)));
			Check(k.State == _Ps17Book.None && Disarmed(k) && k.DayLine != null && k.DayLine.Contains("setups(1)"), p + "day reset: the working stop is cancelled, the setup cleared, the DAY summary written");

			// cut-off: a live setup is spent; no setup forms once entryOpen() is false
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 15, 25, 3, 6, 5), sc);
			Step(k, F(s, 0, 15, 30, 1, 4, 3, 3, 6), sc);
			Check(k.State == _Ps17Book.Done && Has(k, "entry-cutoff") && s_scans == 1, p + "a frozen setup at the entry cut-off is spent (entry-cutoff); the touch is not judged after it");
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 15, 30, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None && s_scans == 0, p + "no shape check once entryOpen() is false");

			// roll-window day: no setup is evaluated, logged once
			k = NewBook(); sc = Scans(Cand(s));
			var rw = F(s, 0, 12, 0, 3, 6, 5); rw.RollWindow = true;
			Step(k, rw, sc);
			var rw2 = F(s, 0, 12, 5, 3, 6, 5); rw2.RollWindow = true;
			Step(k, rw2, sc);
			Check(k.State == _Ps17Book.None && s_scans == 0 && !Has(k, "roll-window"), p + "roll-window day: no setup is evaluated (roll-window logged once)");

			// position open: no setup detection, no touch / HL; an HL while a position is open is logged once
			k = NewBook(); sc = Scans(Cand(s));
			var po = F(s, 0, 12, 0, 3, 6, 5); po.Flat = false;
			Step(k, po, sc);
			Check(k.State == _Ps17Book.None && s_scans == 0, p + "no setup detection while a position is open");
			k = NewBook(); sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			var pt = F(s, 0, 12, 5, 1, 4, 3, 3, 6); pt.Flat = false;
			Step(k, pt, sc);
			Check(k.State == _Ps17Book.Frozen, p + "a touch while a position is open is not judged");
			k = Touched(s);
			var ph = F(s, 0, 12, 10, 1.5, 4, 3, 1, 4); ph.Flat = false;
			Step(k, ph, sc);
			Check(k.State == _Ps17Book.HlWait && Has(k, "position-open") && k.FiveCount == 0, p + "an HL while a position is open: position-open, not judged");
			var ph2 = F(s, 0, 12, 15, 2, 4, 3, 1.5, 4); ph2.Flat = false;
			Step(k, ph2, sc);
			Check(!Has(k, "position-open"), p + "position-open is logged once");
			// one entry per day: a fill spends the setup; nothing more that day
			k = Touched(s);
			Step(k, F(s, 0, 12, 10, 1.5, 4, 3, 1, 4), Scans(Cand(s)));
			k.Filled(); s_scans = 0;
			Step(k, F(s, 0, 13, 0, 3, 6, 5), sc = Scans(Cand(s)));
			Check(k.State == _Ps17Book.Done && s_scans == 0, p + "after a fill no new setup that trading day");

			// newer side, no-double and no-profile: scanning continues on later bars
			k = NewBook();
			var nn = Cand(s); nn.Side = 0; nn.Code = "no-newer-side";
			var nd = new _Ps17Eval(); nd.Code = "no-double";
			var np = _Ps17Eval.Fail("no-profile"); np.Coverage = 0.9;
			sc = Scans(nd, np, nn, Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None && k.NoDouble == 1 && k.Events.Count == 0, p + "not Double: counted (noDouble), not logged per bar");
			Step(k, F(s, 0, 12, 5, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None && Has(k, "no-profile"), p + "no-profile logged, next bar");
			Step(k, F(s, 0, 12, 10, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None && Has(k, "no-newer-side") && k.NoNewer == 1, p + "no-newer-side logged, shape checks continue");
			Step(k, F(s, 0, 12, 15, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.Frozen && k.Checks == 4 && k.Doubles == 2, p + "a later qualifying bar freezes the setup");

			// Side applied at the freeze (Rev 1.1): a blocked-side candidate is not frozen (side-off) and a later allowed-side candidate freezes
			k = NewBook();
			if (s > 0) k.ShortAllowed = false; else k.LongAllowed = false;
			sc = Scans(Cand(-s), Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None && Has(k, "side-off") && k.SideOff == 1, p + "Side " + (s > 0 ? "LongOnly" : "ShortOnly") + ": the opposite-side candidate is side-off, not frozen");
			Step(k, F(s, 0, 12, 5, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.Frozen && k.Side == s, p + "a later allowed-side candidate freezes");
		}

		// NextDay (section 4 step 4)
		foreach (int s in new[] { +1, -1 })
		{
			string p = S(s) + " NextDay ";
			_Ps17Book k = NewBook(true);
			var sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None && s_scans == 0, p + "no intraday setup");
			Step(k, F(s, 0, 16, 0, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.Stored && (k.Act & _Ps17Act.StoredNow) != 0 && s_scans == 1, p + "stored on the last RTH value bar");
			Step(k, M(s, 0, 18, 1, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.Stored, p + "carried into the next trading day");
			var op = F(s, 1, 9, 35, 1, 6, 5); op.RthOpen = W + s * 2;
			Step(k, op, sc);
			Check(k.State == _Ps17Book.HlWait, p + "live from the first RTH 5-minute bar when the open is on the new side; that bar can be the touch");
			Step(k, F(s, 1, 9, 40, 1.5, 4, 3, 1, 6), sc);
			Check(k.State == _Ps17Book.HlWait && Has(k, "before-0945") && !Sent(k), p + "an HL before 09:45 ET is skipped (before-0945), kept");
			Step(k, F(s, 1, 9, 45, 2, 4, 3, 1.5, 4), sc);
			Check(Sent(k), p + "the HL at 09:45 is sent");

			k = NewBook(true); sc = Scans(Cand(s));
			Step(k, F(s, 0, 16, 0, 3, 6, 5), sc);
			var wo = F(s, 1, 9, 35, 3, 6, 5); wo.RthOpen = W;
			Step(k, wo, sc);
			Check(k.State == _Ps17Book.Done && Has(k, "open-wrong-side"), p + "an open exactly at the waist (not on the new side) -> open-wrong-side");
			k = NewBook(true); sc = Scans(Cand(s));
			Step(k, F(s, 0, 16, 0, 3, 6, 5), sc);
			Step(k, F(s, 1, 9, 35, 3, 6, 5), sc);   // RthOpen on the old side
			Check(k.State == _Ps17Book.Done && Has(k, "open-wrong-side"), p + "open on the old side -> open-wrong-side");

			k = NewBook(true); sc = Scans(Cand(s));
			var hd = F(s, 0, 16, 0, 3, 6, 5); hd.HalfDay = true;
			Step(k, hd, sc);
			Check(k.State == _Ps17Book.None && s_scans == 0, p + "no setup stored from a half day");
			k = NewBook(true); sc = Scans(Cand(s));
			if (s > 0) k.LongAllowed = false; else k.ShortAllowed = false;
			Step(k, F(s, 0, 16, 0, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None && Has(k, "side-off"), p + "a blocked side stores nothing (side-off)");
			k = NewBook(true); sc = Scans(Cand(s));
			Step(k, F(s, 0, 16, 0, 3, 6, 5), sc);
			Step(k, M(s, 0, 18, 1, 3, 6, 5), sc);
			Step(k, M(s, 1, 18, 1, 3, 6, 5), sc);
			Check(k.State == _Ps17Book.None, p + "valid for the one following session only (no RTH session: expired at the next day reset)");
			k = NewBook(true); sc = Scans(Cand(s));
			Step(k, F(s, 0, 16, 0, 3, 6, 5), sc);
			var rwd = F(s, 1, 9, 35, 1, 6, 5); rwd.RthOpen = W + s * 2; rwd.RollWindow = true;
			Step(k, rwd, sc);
			Check(k.State == _Ps17Book.Done && Has(k, "roll-window"), p + "not carried into a roll-window session");
			k = NewBook(true); sc = Scans(Cand(s));
			Step(k, F(s, 0, 16, 0, 3, 6, 5), sc);
			k.Begin(); k.RollReset();
			Check(k.State == _Ps17Book.Done && Has(k, "roll-window"), p + "rollResetOn(1) clears a stored NextDay setup");
		}

		// a newly frozen setup's freeze records the evaluation and resets the run on ResetRun
		var r = NewBook();
		Step(r, F(1, 0, 12, 0, 3, 6, 5), Scans(Cand(1)));
		r.ResetRun();
		Check(r.State == _Ps17Book.None && r.Day == DateTime.MinValue && r.Setups == 0 && double.IsNaN(r.Waist), "ResetRun clears all state");
	}
}
