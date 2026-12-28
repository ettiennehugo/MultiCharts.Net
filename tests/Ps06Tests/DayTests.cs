using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps06Day with the host's setup step (setupBar in the strategy) reduced to the rules (spec 18 sections 4, 5, 5a, 9): the touch, the adjustment low,
// the inclusive defeat check, the deadline, the first qualifying HL / LH, the 09:45 opening block, the entry life from the first send (I2), trigger-passed (I3),
// value re-entry while pending, the DIAG outcomes (I9) and the one attempt per day. The 5-minute bars close on the Data1 minutes divisible by 5.
static partial class Program
{
	sealed class Pv
	{
		public bool IsHigh; public EPs06PivotLabel Label; public DateTime Extreme, Confirm; public double Price, High, Low;
	}

	sealed class Sim
	{
		public readonly _Ps06Day D = new _Ps06Day();
		public readonly List<string> Log = new List<string>();
		public int SignalEnd = 1030, Valid = 2, Q = 1;
		public bool SideBlocked, GateBlocked, GapTarget = true;
		public double TargetMult = 1.0, FloorTicks = 14;
		public int Sends;
		public string Diag, LastSkip;
		public DateTime Day = new DateTime(2024, 6, 4), LastSend = DateTime.MinValue;
		public double Close5 = double.NaN;

		public DateTime T(int hh, int mm) { return Day.Add(new TimeSpan(hh, mm, 0)); }

		/// <summary>The open bar with a qualifying side (Context already passed).</summary>
		public void Open(int side, double open, double pc, double pct = 0.5)
		{
			D.Roll(Day);
			double gap = Math.Abs(open - pc);
			D.OpenSetup(side, open, pc, gap, Vah, Val, Atr, _Ps06Rules.RetraceLevel(side, open, gap, pct));
		}

		void diag(string o) { if (D.DiagLogged) return; D.MarkDiag(); Diag = o; }
		void skip(string k) { LastSkip = k; Log.Add(k); }

		/// <summary>One closed Data1 bar at hh:mm (a 5-minute close at mm % 5 == 0 with close5), with an optional newly committed pivot.</summary>
		public void Bar(int hh, int mm, double h, double l, double c, double close5 = double.NaN, Pv pv = null)
		{
			TimeSpan et = new TimeSpan(hh, mm, 0);
			bool new5 = mm % 5 == 0;
			double c5 = new5 ? (double.IsNaN(close5) ? c : close5) : double.NaN;
			if (D.Side == 0) return;
			if (D.Done)
			{
				if (D.Used && pv != null && _Ps06Rules.PivotMatches(D.Side, pv.IsHigh, pv.Label) && !_Ps06Rules.PastDeadline(pv.Confirm.TimeOfDay, SignalEnd) && pv.Extreme > D.TouchBarEnd) skip("attempt-used");
				return;
			}
			if (D.Track(h, l, T(hh, mm), et, SignalEnd)) Log.Add("adjust");
			if (new5)
			{
				D.FiveMinuteClose();
				if (_Ps06Rules.DefeatBar(et) && _Ps06Rules.InsideValue(c5, D.Val, D.Vah)) { D.ValueReentry(et); diag("value-reentry"); skip("value-reentry"); return; }
			}
			if (D.Pending) { pending(hh, mm, c); return; }
			if (D.Locked) { if (!_Ps06Rules.OpeningBlock(et)) arm(hh, mm, c); return; }
			if (!D.Adjusted) { if (_Ps06Rules.PastDeadline(et, SignalEnd)) { D.End(); diag("no-retrace"); skip("no-retrace"); } return; }
			if (pv != null && offer(pv)) { if (!_Ps06Rules.OpeningBlock(et)) arm(hh, mm, c); return; }
			if (new5 && _Ps06Rules.PastDeadline(et, SignalEnd)) { D.End(); diag("no-hl"); skip("signal-deadline"); }
		}

		bool offer(Pv pv)
		{
			if (!_Ps06Rules.PivotMatches(D.Side, pv.IsHigh, pv.Label)) return false;
			string why = _Ps06Rules.PivotQualifies(D.Side, pv.Extreme, D.TouchBarEnd, pv.Price, D.AdjExtreme, pv.Confirm.TimeOfDay, SignalEnd);
			if (why != null) { skip("hl-rejected:" + why); return false; }
			D.Lock(pv.Price, pv.Extreme, _Ps06Rules.Trigger(D.Side, pv.High, pv.Low, Tick), _Ps06Rules.PivotStop(D.Side, pv.Price, Tick), _Ps06Rules.Target(D.Side, D.Open, D.Gap, TargetMult));
			Log.Add("signal");
			return true;
		}

		void arm(int hh, int mm, double c)
		{
			diag("signal");
			if (SideBlocked) { D.Spend(); skip("side-off"); return; }
			if (GateBlocked) { D.Spend(); skip("gate"); return; }
			if (_Ps06Rules.TriggerPassed(D.Side, c, D.Trigger)) { D.Spend(); skip("trigger-passed"); return; }
			if (GapTarget && !_Ps06Rules.TargetOk(D.Side, D.Target, D.Trigger, Tick)) { D.Spend(); skip("no-target"); return; }
			D.Arm();
			if (Q < 1) { D.Cancel(); skip("size-0"); return; }
			send(hh, mm); Log.Add("arm");
		}

		void pending(int hh, int mm, double c)
		{
			int valid = Valid;
			if (_Ps06Rules.Expired(D.BarsSinceSend, valid)) { D.Cancel(); skip("expired"); return; }
			if (_Ps06Rules.TriggerPassed(D.Side, c, D.Trigger)) { D.Cancel(); skip("trigger-passed"); return; }
			if (GateBlocked) { D.Cancel(); skip("gate"); return; }
			if (Q < 1) { D.Cancel(); skip("size-0"); return; }
			send(hh, mm);
		}

		void send(int hh, int mm) { Sends++; LastSend = T(hh, mm); }

		/// <summary>Flat 1-minute bars from (h1:m1) to (h2:m2) inclusive with the same OHLC; the 5-minute closes use close5 (default the bar close).</summary>
		public void Run(int h1, int m1, int h2, int m2, double h, double l, double c, double close5 = double.NaN)
		{
			for (int t = h1 * 60 + m1; t <= h2 * 60 + m2 && !D.Done; t++) Bar(t / 60, t % 60, h, l, c, close5);
		}

		public void RunAll(int h1, int m1, int h2, int m2, double h, double l, double c, double close5 = double.NaN)
		{
			for (int t = h1 * 60 + m1; t <= h2 * 60 + m2; t++) Bar(t / 60, t % 60, h, l, c, close5);
		}
	}

	static Pv Hl(Sim s, int eh, int em, int ch, int cm, double price, double high, double low) { return new Pv { IsHigh = false, Label = EPs06PivotLabel.HL, Extreme = s.T(eh, em), Confirm = s.T(ch, cm), Price = price, High = high, Low = low }; }
	static Pv Lh(Sim s, int eh, int em, int ch, int cm, double price, double high, double low) { return new Pv { IsHigh = true, Label = EPs06PivotLabel.LH, Extreme = s.T(eh, em), Confirm = s.T(ch, cm), Price = price, High = high, Low = low }; }

	/// <summary>Long base day: open 5012, prior close 4998 (gap 14), level 5005; prices stay above VAH 5000 (5-minute closes 5006+).</summary>
	static Sim LongDay() { var s = new Sim(); s.Open(+1, 5012, 4998); return s; }
	/// <summary>Short base day: open 4978, prior close 4992 (gap 14), level 4985; prices stay below VAL 4990.</summary>
	static Sim ShortDay() { var s = new Sim(); s.Open(-1, 4978, 4992); return s; }

	static void Day()
	{
		var day = new DateTime(2024, 6, 4);
		var r = new _Ps06Day();
		Check(r.Roll(day) && !r.Roll(day) && r.Day == day, "Roll: true once per new trading day");
		r.OpenNone();
		Check(r.Opened && r.Side == 0 && r.Done && !r.DefeatLive, "OpenNone: a gap-filter skip leaves no setup for the day");
		Check(r.Roll(day.AddDays(1)) && !r.Opened && !r.Done && !r.Used, "Roll: the next day starts fresh (one attempt per day)");

		// Full long path: touch at 09:53 (touchBarEnd 09:55), HL extreme 10:00 confirmed 10:10 above the adjustment low, armed at 10:10, expiring after 2 five-minute closes.
		var s = LongDay();
		s.Run(9, 31, 9, 52, 5013, 5007, 5009, 5009);
		Check(!s.D.Adjusted && s.Diag == null, "L no touch while the lows stay above the retrace level 5005");
		s.Bar(9, 53, 5008, 5004.5, 5005.5);
		Check(s.D.Adjusted && s.D.TouchEt == Et(9, 53) && s.D.TouchBarEnd == s.T(9, 55) && Near(s.D.AdjExtreme, 5004.5), "L touch at 09:53: touchBarEnd 09:55 (R1), adjustment low 5004.5");
		s.Bar(9, 54, 5007, 5004.75, 5006); s.Bar(9, 55, 5007, 5005, 5006);
		s.Bar(9, 56, 5007, 5004.25, 5006);
		Check(Near(s.D.AdjExtreme, 5004.25), "L the adjustment low follows the lowest Data1 low after the touch (5004.25)");
		s.Run(9, 57, 10, 9, 5009, 5006, 5008);
		s.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(s, 10, 0, 10, 10, 5006, 5008, 5006.5));
		Check(s.D.Locked && s.Diag == "signal" && s.D.Pending && s.D.Used && s.Sends == 1, "L the first qualifying HL locks and arms on its confirmation bar (after 09:45): DIAG signal, attempt used");
		Check(Near(s.D.Trigger, 5008.25) && Near(s.D.Stop, 5005.75) && Near(s.D.Target, 5026), "L trigger 1 tick above the confirming bar (5008.25), stop HL - 1 tick (5005.75), target open + 1.0 x gap (5026)");
		Check(Near(_Ps06Rules.Widen(+1, s.D.Trigger, s.D.Stop, s.FloorTicks * Tick), 5004.75), "L the 2.5-point stop is widened to the 14-tick cost floor (5004.75)");
		s.Run(10, 11, 10, 14, 5008, 5007, 5007.5);
		Check(s.D.BarsSinceSend == 0 && s.Sends == 5, "L re-sent on every closed Data1 bar while pending; no 5-minute close yet");
		s.Bar(10, 15, 5008, 5007, 5007.5);
		Check(s.D.BarsSinceSend == 1 && s.D.Pending, "L the 10:15 close is the first 5-minute close after the send");
		s.Run(10, 16, 10, 19, 5008, 5007, 5007.5);
		s.Bar(10, 20, 5008, 5007, 5007.5);
		Check(!s.D.Pending && s.D.Done && s.LastSkip == "expired" && s.LastSend == s.T(10, 19), "L expired at the second 5-minute close (10:20) after the first send; last resend 10:19");
		s.Bar(10, 25, 5009, 5007, 5008, double.NaN, Hl(s, 10, 15, 10, 25, 5007, 5009, 5007.5));
		Check(s.LastSkip == "attempt-used" && s.Sends == 10, "L one attempt per day: a later HL logs attempt-used and nothing re-arms");

		// I2 example: HL confirmed on the 09:40 close, held by the opening block, first sent on the 09:45 bar, expired at the 09:55 close.
		var b = LongDay();
		b.Bar(9, 31, 5010, 5004, 5006);
		Check(b.D.TouchBarEnd == b.T(9, 35), "touch on the 09:31 bar: touchBarEnd 09:35");
		b.Run(9, 32, 9, 39, 5008, 5005.5, 5007);
		b.Bar(9, 40, 5008, 5006, 5007, double.NaN, Hl(b, 9, 40, 9, 40, 5005.5, 5008, 5006));
		Check(b.D.Locked && !b.D.Pending && b.Sends == 0 && b.Diag == null, "opening block: an HL confirmed at 09:40 is locked but not sent before 09:45");
		b.Run(9, 41, 9, 44, 5007.5, 5006, 5007);
		Check(b.Sends == 0 && b.D.BarsSinceSend == 0, "opening block: no send 09:41-09:44");
		b.Bar(9, 45, 5007.5, 5006, 5007);
		Check(b.D.Pending && b.Sends == 1 && b.LastSend == b.T(9, 45) && b.D.BarsSinceSend == 0 && b.Diag == "signal", "the pre-09:45 HL is first sent on the 09:45 bar; the 09:45 close on the send bar does not count (I2)");
		b.Run(9, 46, 9, 54, 5007.5, 5006, 5007);
		Check(b.D.Pending && b.D.BarsSinceSend == 1, "the 09:50 close is the first 5-minute close after the send");
		b.Bar(9, 55, 5007.5, 5006, 5007);
		Check(!b.D.Pending && b.LastSkip == "expired" && b.LastSend == b.T(9, 54), "I2: a 09:40 HL first sent at 09:45 expires unfilled at the 09:55 close");

		// Value re-entry (inclusive) at VAH on the touch bar: DIAG value-reentry, no HL locked.
		var v = LongDay();
		v.Run(9, 31, 9, 34, 5011, 5007, 5009);
		v.Bar(9, 35, 5009, 5000, 5000, 5000);
		Check(v.D.Done && v.Diag == "value-reentry" && v.D.HasValueClose && v.D.ValueCloseEt == Et(9, 35) && !v.D.Locked && !v.D.Used, "value re-entry: a 5-minute close exactly at VAH (5000) on the touch bar ends the day before any HL; DIAG value-reentry");
		var v2 = LongDay();
		v2.Run(9, 31, 9, 34, 5011, 5007, 5009);
		v2.Bar(9, 35, 5009, 5000, 5000.25, 5000.25);
		Check(!v2.D.Done && v2.Diag == null, "1 tick above VAH (5000.25) is not inside value");
		// Value re-entry while pending cancels the stop (no fill).
		var vp = LongDay();
		vp.Bar(9, 53, 5008, 5004.5, 5006);
		vp.Run(9, 54, 10, 9, 5009, 5006, 5008);
		vp.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(vp, 10, 0, 10, 10, 5006, 5008, 5006.5));
		vp.Run(10, 11, 10, 14, 5008, 5006, 5007);
		vp.Bar(10, 15, 5008, 4999, 4999.5, 4999.5);
		Check(!vp.D.Pending && vp.D.Done && vp.LastSkip == "value-reentry" && vp.Diag == "signal", "value re-entry while pending cancels the stop (DIAG stays signal)");
		// Value re-entry while the locked HL waits for 09:45: the outcome is value-reentry, never armed.
		var vw = LongDay();
		vw.Bar(9, 31, 5010, 5004, 5006);
		vw.Run(9, 32, 9, 39, 5008, 5005.5, 5007);
		vw.Bar(9, 40, 5008, 5006, 5007, double.NaN, Hl(vw, 9, 40, 9, 40, 5005.5, 5008, 5006));
		vw.Bar(9, 41, 5007, 5001, 5002); vw.Bar(9, 42, 5003, 4999, 5000); vw.Bar(9, 43, 5001, 4998, 4999); vw.Bar(9, 44, 5000, 4998, 4999);
		Check(Near(vw.D.Extreme, 4998), "DIAG extreme follows the deepest low until the DIAG line (4998)");
		vw.Bar(9, 45, 5000, 4998.5, 4999.5);
		Check(vw.D.Done && vw.Diag == "value-reentry" && vw.Sends == 0 && !vw.D.Used, "a 5-minute close inside value before 09:45 ends the locked setup unarmed (DIAG value-reentry)");
		Check(Near(_Ps06Rules.ExtremeVsValueTicks(+1, vw.D.Extreme, Vah, Val, Tick), -8), "DIAG extremeVsValueTicks -8 (2 points inside VAH)");
		// A fill ends the defeat check (no post-fill invalidation, locked item 5).
		var f = LongDay();
		f.Bar(9, 53, 5008, 5004.5, 5006);
		f.Run(9, 54, 10, 9, 5009, 5006, 5008);
		f.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(f, 10, 0, 10, 10, 5006, 5008, 5006.5));
		f.D.Filled();
		f.Bar(10, 15, 5008, 4999, 4999.5, 4999.5);
		Check(f.D.Done && !f.D.DefeatLive && f.LastSkip != "value-reentry", "after the fill a 5-minute close inside value is not a defeat (no post-fill invalidation)");

		// no-retrace: no touch by 10:30 ends the day on the 10:31 bar; a touch on the 10:30 bar counts.
		var n = LongDay();
		n.Run(9, 31, 10, 30, 5012, 5006, 5009);
		Check(!n.D.Done, "no touch through 10:30: still searching");
		n.Bar(10, 31, 5010, 5003, 5004);
		Check(n.D.Done && n.Diag == "no-retrace" && !n.D.Adjusted, "no-retrace: the 10:31 bar ends the day without a touch (a 10:31 touch does not count); DIAG no-retrace");
		var t30 = LongDay();
		t30.Run(9, 31, 10, 29, 5012, 5006, 5009);
		t30.Bar(10, 30, 5010, 5005, 5006);
		Check(t30.D.Adjusted && t30.D.TouchEt == Et(10, 30) && !t30.D.Done, "a touch on the 10:30 bar counts");
		t30.Bar(10, 35, 5010, 5006, 5008);
		Check(t30.D.Done && t30.Diag == "no-hl" && t30.LastSkip == "signal-deadline", "touched, no HL by 10:30: the 10:35 5-minute close ends the day (signal-deadline, DIAG no-hl)");

		// HL confirmed at 10:30 arms; at 10:35 it is rejected and the deadline ends the day.
		var h30 = LongDay();
		h30.Bar(10, 0, 5008, 5004.5, 5006);
		h30.Run(10, 1, 10, 29, 5009, 5006, 5008);
		h30.Bar(10, 30, 5008, 5006.5, 5007.5, double.NaN, Hl(h30, 10, 20, 10, 30, 5006, 5008, 5006.5));
		Check(h30.D.Pending && h30.Diag == "signal", "an HL confirmed on the 10:30 close arms");
		var h35 = LongDay();
		h35.Bar(10, 0, 5008, 5004.5, 5006);
		h35.Run(10, 1, 10, 34, 5009, 5006, 5008);
		h35.Bar(10, 35, 5008, 5006.5, 5007.5, double.NaN, Hl(h35, 10, 25, 10, 35, 5006, 5008, 5006.5));
		Check(!h35.D.Locked && h35.Diag == "no-hl" && h35.Log.Contains("hl-rejected:after-deadline"), "an HL confirmed on the 10:35 close is rejected (after-deadline); the day ends no-hl");

		// I1: the touch's own 5-minute bar and an HL at / below the adjustment low are rejected; the next qualifying HL is the first that counts.
		var i1 = LongDay();
		i1.Bar(9, 53, 5008, 5004.5, 5006);
		i1.Run(9, 54, 9, 59, 5009, 5005, 5008);
		i1.Bar(10, 0, 5009, 5006, 5008, double.NaN, Hl(i1, 9, 55, 10, 0, 5004.5, 5008, 5006));
		Check(!i1.D.Locked && i1.Log.Contains("hl-rejected:before-touch-bar"), "I1: an HL whose extreme is the touch's 5-minute bar (09:55) is rejected");
		i1.Bar(10, 5, 5009, 5006, 5008, double.NaN, Hl(i1, 10, 0, 10, 5, 5004.5, 5009, 5006));
		Check(!i1.D.Locked && i1.Log.Contains("hl-rejected:not-beyond-adjustment"), "I1: an HL at the adjustment low (5004.5) is rejected");
		i1.Bar(10, 10, 5009, 5006.5, 5008, double.NaN, new Pv { IsHigh = false, Label = EPs06PivotLabel.Other, Extreme = i1.T(10, 5), Confirm = i1.T(10, 10), Price = 5004, High = 5009, Low = 5006.5 });
		Check(!i1.D.Locked && !i1.D.Done, "an LL after the touch does not end the setup");
		i1.Bar(10, 15, 5009, 5006.5, 5008, double.NaN, Hl(i1, 10, 10, 10, 15, 5006, 5009, 5006.5));
		Check(i1.D.Locked && i1.D.Pending && Near(i1.D.Trigger, 5009.25), "I1: the first HL after touchBarEnd and above the adjustment low locks (trigger 5009.25)");

		// I3: trigger-passed at the first send and on the resend.
		var tp = LongDay();
		tp.Bar(9, 53, 5008, 5004.5, 5006);
		tp.Run(9, 54, 10, 9, 5009, 5006, 5008);
		tp.Bar(10, 10, 5009, 5006.5, 5008.5, double.NaN, Hl(tp, 10, 0, 10, 10, 5006, 5008, 5006.5));
		Check(tp.LastSkip == "trigger-passed" && tp.D.Used && tp.D.Done && tp.Sends == 0 && tp.Diag == "signal", "I3: a Data1 close at or above the trigger at the first send sends nothing (trigger-passed, attempt used)");
		var tr = LongDay();
		tr.Bar(9, 53, 5008, 5004.5, 5006);
		tr.Run(9, 54, 10, 9, 5009, 5006, 5008);
		tr.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(tr, 10, 0, 10, 10, 5006, 5008, 5006.5));
		tr.Bar(10, 11, 5008, 5007, 5008.25);
		Check(tr.LastSkip == "trigger-passed" && !tr.D.Pending && tr.Sends == 1, "I3: an unfilled stop with the close at the trigger on a resend bar is cancelled, not re-sent");

		// no-target, size-0, side-off and a gate at the arm use the attempt.
		// The confirming 5-minute bar's high 5026 puts the trigger at 5026.25, above the target open + 1.0 x gap = 5026.
		var nt = LongDay();
		nt.Bar(9, 53, 5008, 5004.5, 5006); nt.Run(9, 54, 10, 9, 5009, 5006, 5008);
		nt.Bar(10, 10, 5026, 5006.5, 5020, double.NaN, Hl(nt, 10, 0, 10, 10, 5006, 5026, 5006.5));
		Check(nt.LastSkip == "no-target" && nt.D.Used && nt.Sends == 0 && Near(nt.D.Trigger, 5026.25), "no-target: a target (5026) not 1 tick above the planned entry (5026.25) skips and uses the day");
		var nt2 = LongDay(); nt2.GapTarget = false;
		nt2.Bar(9, 53, 5008, 5004.5, 5006); nt2.Run(9, 54, 10, 9, 5009, 5006, 5008);
		nt2.Bar(10, 10, 5026, 5006.5, 5020, double.NaN, Hl(nt2, 10, 0, 10, 10, 5006, 5026, 5006.5));
		Check(nt2.D.Pending && nt2.Sends == 1, "ExitMode Trail: no no-target check (no target)");
		var z = LongDay(); z.Q = 0;
		z.Bar(9, 53, 5008, 5004.5, 5006); z.Run(9, 54, 10, 9, 5009, 5006, 5008);
		z.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(z, 10, 0, 10, 10, 5006, 5008, 5006.5));
		Check(z.LastSkip == "size-0" && z.D.Used && !z.D.Pending && z.Sends == 0, "size-0: sizer q 0 at the arm uses the attempt, nothing sent, never a forced 1");
		var so = LongDay(); so.SideBlocked = true;
		so.Bar(9, 53, 5008, 5004.5, 5006); so.Run(9, 54, 10, 9, 5009, 5006, 5008);
		so.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(so, 10, 0, 10, 10, 5006, 5008, 5006.5));
		Check(so.LastSkip == "side-off" && so.D.Used && so.Diag == "signal", "side-off at the arm uses the attempt; the DIAG line is still written (signal)");
		var g = LongDay();
		g.Bar(9, 53, 5008, 5004.5, 5006); g.Run(9, 54, 10, 9, 5009, 5006, 5008);
		g.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(g, 10, 0, 10, 10, 5006, 5008, 5006.5));
		g.GateBlocked = true; g.Bar(10, 11, 5008, 5007, 5007.5);
		Check(g.LastSkip == "gate" && !g.D.Pending && g.D.Used, "a gate (roll window / blackout / news / cut-off) on a resend cancels the pending stop; the attempt stays used");

		// Short mirror: touch of 4985 at 09:52 (touchBarEnd 09:55), LH extreme 10:05 below the adjustment high, confirmed 10:10.
		var sh = ShortDay();
		sh.Run(9, 31, 9, 51, 4983, 4977, 4980, 4980);
		sh.Bar(9, 52, 4985.5, 4981, 4983);
		Check(sh.D.Adjusted && sh.D.TouchBarEnd == sh.T(9, 55) && Near(sh.D.AdjExtreme, 4985.5), "S touch at 09:52: adjustment high 4985.5, touchBarEnd 09:55");
		sh.Run(9, 53, 10, 9, 4984, 4981, 4982);
		sh.Bar(10, 10, 4984, 4982, 4982.5, double.NaN, Lh(sh, 10, 5, 10, 10, 4984, 4984, 4982));
		Check(sh.D.Pending && Near(sh.D.Trigger, 4981.75) && Near(sh.D.Stop, 4984.25) && Near(sh.D.Target, 4964) && sh.Diag == "signal", "S sell-stop 1 tick below the confirming bar (4981.75), stop LH + 1 tick (4984.25), target open - 1.0 x gap (4964)");
		var sv = ShortDay();
		sv.Run(9, 31, 9, 39, 4983, 4977, 4980, 4980);
		sv.Bar(9, 40, 4991, 4985, 4990, 4990);
		Check(sv.D.Done && sv.Diag == "value-reentry", "S value re-entry: a 5-minute close exactly at VAL (4990) ends the day");
		var sp = ShortDay();
		sp.Bar(9, 53, 4985.5, 4981, 4983); sp.Run(9, 54, 10, 9, 4984, 4981, 4982);
		sp.Bar(10, 10, 4984, 4982, 4981.75, double.NaN, Lh(sp, 10, 5, 10, 10, 4984, 4984, 4982));
		Check(sp.LastSkip == "trigger-passed" && sp.Sends == 0, "S trigger-passed: a close at or below the sell-stop trigger at the first send");
		var sn = ShortDay();
		sn.Run(9, 31, 10, 30, 4983, 4977, 4980);
		sn.Bar(10, 31, 4986, 4980, 4984);
		Check(sn.Diag == "no-retrace", "S no-retrace on the 10:31 bar");

		// Retrace 0.38 (sweep): the level is shallower (5006.68), so a 5006.5 low touches; with 0.50 it does not.
		var r38 = new Sim(); r38.Open(+1, 5012, 4998, 0.38);
		r38.Bar(9, 53, 5008, 5006.5, 5007);
		var r50 = LongDay();
		r50.Bar(9, 53, 5008, 5006.5, 5007);
		Check(r38.D.Adjusted && !r50.D.Adjusted, "RetracePct 0.38 touches at 5006.5 (level 5006.68), 0.50 does not (level 5005)");

		// SignalEndHHMM 1100 extends the touch window.
		var e11 = LongDay(); e11.SignalEnd = 1100;
		e11.Run(9, 31, 10, 44, 5012, 5006, 5009);
		e11.Bar(10, 45, 5010, 5004, 5006);
		Check(e11.D.Adjusted && !e11.D.Done, "SignalEndHHMM 1100: a 10:45 touch counts");

		// EntryValidBars 1: expires at the first 5-minute close after the send.
		var e1 = LongDay(); e1.Valid = 1;
		e1.Bar(9, 53, 5008, 5004.5, 5006); e1.Run(9, 54, 10, 9, 5009, 5006, 5008);
		e1.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(e1, 10, 0, 10, 10, 5006, 5008, 5006.5));
		e1.Run(10, 11, 10, 15, 5008, 5007, 5007.5);
		Check(e1.LastSkip == "expired" && e1.LastSend == e1.T(10, 14), "EntryValidBars 1: expired at the 10:15 close (first 5-minute close after the 10:10 send)");

		// Fill-and-stop on one bar (armed && !GxArmed in the host): Cancel uses the attempt; nothing re-arms.
		var fs = LongDay();
		fs.Bar(9, 53, 5008, 5004.5, 5006); fs.Run(9, 54, 10, 9, 5009, 5006, 5008);
		fs.Bar(10, 10, 5008, 5006.5, 5007.5, double.NaN, Hl(fs, 10, 0, 10, 10, 5006, 5008, 5006.5));
		fs.D.Cancel();
		fs.Bar(10, 15, 5009, 5006, 5008, double.NaN, Hl(fs, 10, 10, 10, 15, 5007, 5009, 5007));
		Check(fs.D.Used && fs.D.Done && !fs.D.Pending && fs.Sends == 1 && fs.LastSkip == "attempt-used", "fill-and-stop on one bar: the attempt is used, a later HL logs attempt-used");

		// Exactly one DIAG line per gap day.
		var once = LongDay();
		once.Run(9, 31, 9, 34, 5011, 5007, 5009);
		once.Bar(9, 35, 5009, 5000, 5000, 5000);
		string first = once.Diag;
		once.D.MarkDiag();
		Check(first == "value-reentry" && once.D.DiagLogged, "one DIAG per day: DiagLogged after the first outcome");
	}
}
