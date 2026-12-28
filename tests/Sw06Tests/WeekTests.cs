using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 33 sections 2-5: the RTH 60-minute builder, ATR14(60m), and the week's state (_Sw06Week): the IB, no-weekly-ib, the narrow-IB filter, acceptance,
// the HL / LH, the one attempt, the pending stop's pause / resume and expiry, week-crosses-roll and the week / StartCalc reset.
static partial class Program
{
	/// <summary>Feeds one RTH session of 1-minute bars (ET close from..to inclusive) into the builder; returns the completed hours.</summary>
	static List<_Sw06Hour> Session(_Sw06HourBuilder b, DateTime day, TimeSpan from, TimeSpan to, TimeSpan valueEnd, Func<int, double> price, ref int barNo, TimeSpan? skip = null)
	{
		var hours = new List<_Sw06Hour>();
		for (TimeSpan t = from; t <= to; t = t.Add(TimeSpan.FromMinutes(1)))
		{
			barNo++;
			if (skip.HasValue && t == skip.Value) continue;
			int m = (int)(t - RthStart).TotalMinutes;
			double p = price(m);
			_Sw06Hour h;
			if (b.Add(day, t, RthStart, valueEnd, p, p + 0.5, p - 0.5, p + 0.25, barNo, out h)) hours.Add(h);
		}
		return hours;
	}

	static _Sw06Week IbWeek(double ibHigh, double ibLow)
	{
		var w = new _Sw06Week();
		w.Roll(new DateTime(2024, 6, 3));
		w.AddRthBar(DayOfWeek.Monday, ibHigh, ibLow + 10, 1);
		w.AddRthBar(DayOfWeek.Tuesday, ibHigh - 10, ibLow, 400);
		w.FinalizeIb(false, new List<double>(), 20);
		return w;
	}

	static void Week()
	{
		// ---- the 60-minute builder (section 2, G4) ----
		var b = new _Sw06HourBuilder();
		int bar = 0;
		DateTime wed = new DateTime(2024, 6, 5), thu = new DateTime(2024, 6, 6);
		List<_Sw06Hour> hs = Session(b, wed, Et(9, 31), Et(16, 0), ValueEnd, m => 5000 + m, ref bar);
		Check(hs.Count == 6 && hs[0].EndEt == Et(10, 30) && hs[5].EndEt == Et(15, 30), "a normal RTH session gives 6 complete 60-minute bars ending 10:30 ... 15:30; the 15:30-16:00 stub is not one (" + hs.Count + ")");
		Check(Near(hs[0].Open, 5001) && Near(hs[0].High, 5060.5) && Near(hs[0].Low, 5000.5) && Near(hs[0].Close, 5060.25), "the 10:30 bar aggregates (09:30, 10:30]: open of 09:31, max high, min low, close of 10:30");
		Check(hs[0].StartBar == 1 && hs[0].EndBar == 60 && hs[1].StartBar == 60 && hs[1].EndBar == 120, "StartBar = previous hour's end bar (or the first Data1 bar), EndBar = the closing Data1 bar");
		List<_Sw06Hour> hs2 = Session(b, thu, Et(9, 31), Et(13, 15), Et(13, 15), m => 5000, ref bar);
		Check(hs2.Count == 3 && hs2[2].EndEt == Et(12, 30) && hs2[0].StartBar == hs[5].EndBar, "early close 13:15: 10:30, 11:30, 12:30 complete; the 12:30-13:15 bucket is partial; the first hour links to the previous session's last hour");
		var b2 = new _Sw06HourBuilder(); int bar2 = 0;
		List<_Sw06Hour> hs3 = Session(b2, wed, Et(9, 31), Et(12, 0), ValueEnd, m => 5000, ref bar2, Et(10, 30));
		Check(hs3.Count == 1 && hs3[0].EndEt == Et(11, 30), "a missing 10:30 Data1 bar drops the (09:30, 10:30] bucket; the boundary does not move (11:30 still completes)");
		b2.Reset(); bar2 = 0;
		Check(Session(b2, wed, Et(15, 31), Et(16, 0), ValueEnd, m => 5000, ref bar2).Count == 0, "the 15:30-16:00 stub alone never completes");

		// ---- ATR14(60m) (section 3) ----
		var atr = new _Sw06Atr();
		for (int i = 0; i < 13; i++) atr.Add(10, 8, 9, false);
		Check(double.IsNaN(atr.Value) && atr.Count == 13, "ATR14(60m) NaN until 14 complete bars");
		atr.Add(10, 8, 9, false);
		Check(Near(atr.Value, 2), "ATR14(60m) = mean true range of the last 14 bars (" + atr.Value + ")");
		atr.Add(30, 20, 25, true);
		Check(Near(atr.Value, 2) && atr.Count == 14, "a 60-minute bar spanning a roll is skipped");
		atr.Add(26, 24, 25, false);
		Check(Near(atr.Value, (13 * 2 + 2) / 14.0), "after a skipped roll bar the next true range uses that bar's close (25), not the pre-roll close");
		atr.Reset();
		Check(double.IsNaN(atr.Value) && atr.Count == 0, "ATR reset (StartCalc)");

		// ---- the weekly IB (section 4 step 2, locked item 1; G3) ----
		var w = new _Sw06Week();
		Check(w.Roll(new DateTime(2024, 6, 3)) && !w.Roll(new DateTime(2024, 6, 3)), "Roll: true on a new week key only");
		w.AddRthBar(DayOfWeek.Monday, 5300, 5290, 10);
		w.AddRthBar(DayOfWeek.Tuesday, 5295, 5260, 500);
		w.AddRthBar(DayOfWeek.Wednesday, 5400, 5100, 900);
		w.FinalizeIb(false, new List<double>(), 20);
		Check(w.IbValid && w.Skip == null && Near(w.IbHigh, 5300) && Near(w.IbLow, 5260) && Near(w.Mid, 5280) && Near(w.Width, 40) && w.FirstBar == 10, "IB = Monday-Tuesday RTH high / low; Wednesday bars do not extend it; FirstBar = the week's first RTH value bar");
		var hol = new _Sw06Week();
		hol.Roll(new DateTime(2024, 1, 15));                                 // MLK Monday: no RTH value bars
		hol.AddRthBar(DayOfWeek.Tuesday, 4800, 4780, 50);
		hol.FinalizeIb(false, new List<double>(), 20);
		Check(!hol.IbValid && hol.Skip == "no-weekly-ib" && hol.Blocked, "Monday holiday (no RTH bars) -> no-weekly-ib, the week is skipped");
		var narrow = new _Sw06Week(); narrow.Roll(new DateTime(2024, 6, 3));
		narrow.AddRthBar(DayOfWeek.Monday, 5300, 5290, 1); narrow.AddRthBar(DayOfWeek.Tuesday, 5295, 5260, 2);
		var hist = new List<double>(); for (int i = 0; i < 20; i++) hist.Add(30);
		narrow.FinalizeIb(true, hist, 20);
		Check(narrow.Skip == "ib-not-narrow" && Near(narrow.NarrowMedian, 30), "NarrowIbFilter on: W 40 > median 30 -> ib-not-narrow");
		var narrowOk = new _Sw06Week(); narrowOk.Roll(new DateTime(2024, 6, 3));
		narrowOk.AddRthBar(DayOfWeek.Monday, 5300, 5290, 1); narrowOk.AddRthBar(DayOfWeek.Tuesday, 5295, 5275, 2);
		narrowOk.FinalizeIb(true, hist, 20);
		Check(narrowOk.Skip == null && !narrowOk.Blocked, "NarrowIbFilter on: W 25 <= median 30 qualifies");

		// ---- acceptance and HL, long (section 4 steps 3-4) ----
		foreach (int side in new[] { +1, -1 })
		{
			double ibH = 5300, ibL = 5260, a = 10;   // ATR 10 -> delta60 1.0
			Func<double, double> px = d => side > 0 ? ibH + d : ibL - d;   // d points beyond the broken edge
			var x = IbWeek(ibH, ibL);
			_Sw06HourResult r = x.OnHour(DayOfWeek.Tuesday, px(5) + 1, px(5) - 1, px(5), a, Tick, 0.10, 0.10);
			r = x.OnHour(DayOfWeek.Tuesday, px(5) + 1, px(5) - 1, px(5), a, Tick, 0.10, 0.10);
			Check(!(side > 0 ? x.AcceptedLong : x.AcceptedShort), S(side) + " Tuesday 60-minute closes beyond the IB do not count toward acceptance");
			r = x.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);
			Check(!(r.AcceptLong || r.AcceptShort) && (side > 0 ? x.CountLong : x.CountShort) == 1, S(side) + " first acceptance close counts 1");
			r = x.OnHour(DayOfWeek.Wednesday, px(4), px(1), px(3), a, Tick, 0.10, 0.10);
			Check(side > 0 ? r.AcceptLong && x.AcceptedLong : r.AcceptShort && x.AcceptedShort, S(side) + " two consecutive Wednesday closes beyond the edge + delta60 latch the acceptance");
			Check(!(r.HlLong || r.HlShort), S(side) + " the acceptance bar itself is not the HL / LH");
			// next bar: low (short: high) not beyond the previous bar's -> no HL; then a qualifying one.
			r = x.OnHour(DayOfWeek.Wednesday, side > 0 ? px(5) : px(0.5), side > 0 ? px(0.5) : px(5), px(0.75), a, Tick, 0.10, 0.10);
			Check(!(r.HlLong || r.HlShort), S(side) + " a bar whose low (short: high) is not beyond the previous bar's is not the HL / LH");
			Check(side > 0 ? x.AcceptedLong : x.AcceptedShort, S(side) + " acceptance stays latched after a close back toward the edge");
			r = x.OnHour(DayOfWeek.Thursday, side > 0 ? px(6) : px(1), side > 0 ? px(1) : px(6), px(4), a, Tick, 0.10, 0.10);
			Check(side > 0 ? r.HlLong && !r.HlShort : r.HlShort && !r.HlLong, S(side) + " HL / LH: low (high) beyond the previous bar's and beyond the IB edge, on Thursday");
			r = x.OnHour(DayOfWeek.Friday, side > 0 ? px(8) : px(2), side > 0 ? px(2) : px(8), px(6), a, Tick, 0.10, 0.10);
			Check(!(r.HlLong || r.HlShort), S(side) + " no HL / LH on Friday");

			// non-consecutive closes do not accept; exactly at edge + delta60 is not an acceptance close.
			var y = IbWeek(ibH, ibL);
			y.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);
			y.OnHour(DayOfWeek.Wednesday, px(3), px(-1), px(1), a, Tick, 0.10, 0.10);   // exactly edge + delta60: resets
			r = y.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);
			Check(!(side > 0 ? y.AcceptedLong : y.AcceptedShort) && (side > 0 ? y.CountLong : y.CountShort) == 1, S(side) + " non-consecutive closes (one exactly at the edge + delta60) are not accepted");
			// the pair may span Wednesday 15:30 -> Thursday 10:30 (G4a).
			var z = IbWeek(ibH, ibL);
			z.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);   // Wednesday 15:30
			r = z.OnHour(DayOfWeek.Thursday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);   // Thursday 10:30
			Check(side > 0 ? r.AcceptLong : r.AcceptShort, S(side) + " an acceptance pair spanning Wednesday 15:30 -> Thursday 10:30 counts");
			// delta60 floor of 2 ticks with a tiny ATR.
			var f = IbWeek(ibH, ibL);
			f.OnHour(DayOfWeek.Wednesday, px(1), px(0), px(0.5), 0.4, Tick, 0.10, 0.10);
			r = f.OnHour(DayOfWeek.Wednesday, px(1), px(0), px(0.5), 0.4, Tick, 0.10, 0.10);
			Check(!(r.AcceptLong || r.AcceptShort) && Near(r.Delta60, 0.5), S(side) + " delta60 floored at 2 ticks (0.5): closes 0.5 beyond are not accepted");
			r = f.OnHour(DayOfWeek.Wednesday, px(1), px(0), px(0.75), 0.4, Tick, 0.10, 0.10);
			r = f.OnHour(DayOfWeek.Wednesday, px(1), px(0), px(0.75), 0.4, Tick, 0.10, 0.10);
			Check(side > 0 ? r.AcceptLong : r.AcceptShort, S(side) + " closes 0.75 beyond (> 2 ticks) are accepted");
			// warmup: ATR NaN resets the counts.
			var u = IbWeek(ibH, ibL);
			u.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);
			r = u.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), double.NaN, Tick, 0.10, 0.10);
			Check(r.Warmup && !(r.AcceptLong || r.AcceptShort) && u.CountLong == 0 && u.CountShort == 0, S(side) + " ATR14(60m) NaN: warmup, counts reset");
			// a blocked week (week-crosses-roll) gives no events.
			var c = IbWeek(ibH, ibL);
			c.MarkCrossed();
			c.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);
			r = c.OnHour(DayOfWeek.Wednesday, px(3), px(0), px(2), a, Tick, 0.10, 0.10);
			Check(c.Blocked && !(r.AcceptLong || r.AcceptShort), S(side) + " week-crosses-roll blocks acceptance (ResetBars after the week's first RTH bar)");
		}

		// ---- the attempt and the pending stop (sections 4 step 7, 5; G5, NB2) ----
		var p = IbWeek(5300, 5260);
		Check(!p.Used, "a fresh week has its attempt");
		// an entry-cutoff skip at the arm: the host calls nothing on the week -> the attempt is kept, and a later HL can still arm.
		p.OnHour(DayOfWeek.Wednesday, 5304, 5301.5, 5303, 10, Tick, 0.1, 0.1);
		p.OnHour(DayOfWeek.Wednesday, 5305, 5302, 5304, 10, Tick, 0.1, 0.1);
		_Sw06HourResult e1 = p.OnHour(DayOfWeek.Wednesday, 5307, 5303, 5306, 10, Tick, 0.1, 0.1);   // HL on the 15:30 bar (cut-off skip: not spent)
		_Sw06HourResult e2 = p.OnHour(DayOfWeek.Thursday, 5309, 5304, 5308, 10, Tick, 0.1, 0.1);    // a later HL on Thursday is still offered
		Check(e1.HlLong && e2.HlLong && !p.Used, "cut-off skip at the arm keeps the week's attempt (G5): a later Thursday HL is offered again");
		p.Arm(+1, 5309.25, 5280, 5349.25, new DateTime(2024, 6, 6));
		Check(p.Used && p.Pending && p.BarsSinceSend == 0 && p.ArmDay == new DateTime(2024, 6, 6), "Arm uses the attempt; the entry life starts at the first send");
		p.Pause();
		Check(p.Paused && p.Pending, "the 15:30 cut-off pauses the pending stop (not cancelled, GX stays armed)");
		Check(p.Resume() && !p.Paused && !p.Resume(), "the first resend after a pause is flagged once (NB2)");
		Check(_Sw06Rules.TriggerPassed(+1, 5310, p.Trigger) && !_Sw06Rules.TriggerPassed(+1, 5309, p.Trigger), "NB2: resumed with the close past the trigger -> cancel trigger-passed; still short of it -> re-send");
		p.HourWhilePending();
		Check(!_Sw06Rules.Expired(p.BarsSinceSend, 2), "one 60-minute bar after the send: still valid");
		p.HourWhilePending();
		Check(_Sw06Rules.Expired(p.BarsSinceSend, 2), "two 60-minute bars after the send: expired");
		p.Cancel();
		Check(!p.Pending && p.Used, "a cancelled or expired stop does not give the attempt back");
		var s = IbWeek(5300, 5260);
		s.Arm(-1, 5249.75, 5280, 5209.75, new DateTime(2024, 6, 5));
		s.Pause(); s.Resume();
		Check(_Sw06Rules.TriggerPassed(-1, 5249.5, s.Trigger) && !_Sw06Rules.TriggerPassed(-1, 5250, s.Trigger), "NB2 short mirror: close <= trigger cancels, above re-sends");
		s.Filled();
		Check(!s.Pending && s.Used, "a fill uses the attempt");
		var sp = IbWeek(5300, 5260);
		sp.Spend();
		Check(sp.Used && !sp.Pending, "a skip at the arm (size-0, no-target, stop-beyond-entry, trigger-passed, side-off, gate) uses the attempt");
		Check(sp.Roll(new DateTime(2024, 6, 10)) && !sp.Used && !sp.IbFinal && double.IsNaN(sp.IbHigh) && sp.FirstBar == -1 && !sp.HasPrev && !sp.AcceptedLong && !sp.Crossed, "week reset: IB, acceptance, HL, attempt, pending and roll state cleared");
		sp.Reset();
		Check(sp.Key == DateTime.MinValue && sp.Skip == null, "StartCalc reset");

		// ---- integrated: two RTH days build the IB, Wednesday accepts and arms (the builder, ATR and week together) ----
		var ib = new _Sw06HourBuilder(); var at = new _Sw06Atr(); var wk = new _Sw06Week(); int n = 0;
		wk.Roll(new DateTime(2024, 6, 3));
		Func<int, double> flat = m => 5280 + (m % 7);
		foreach (DateTime d in new[] { new DateTime(2024, 6, 3), new DateTime(2024, 6, 4) })
			foreach (_Sw06Hour h in Session(ib, d, Et(9, 31), Et(16, 0), ValueEnd, flat, ref n)) { at.Add(h.High, h.Low, h.Close, false); wk.OnHour(d.DayOfWeek, h.High, h.Low, h.Close, at.Value, Tick, 0.1, 0.1); }
		wk.AddRthBar(DayOfWeek.Monday, 5286.5, 5279.5, 1); wk.AddRthBar(DayOfWeek.Tuesday, 5286.5, 5279.5, 391);
		wk.FinalizeIb(false, new List<double>(), 20);
		Check(wk.IbValid && Near(wk.Width, 7) && at.Count == 12 && double.IsNaN(at.Value), "two sessions: IB built, 12 complete 60-minute bars, ATR14(60m) still warming");
		bool accepted = false, hl = false;
		foreach (_Sw06Hour h in Session(ib, new DateTime(2024, 6, 5), Et(9, 31), Et(16, 0), ValueEnd, m => 5290 + m / 10.0, ref n))
		{
			at.Add(h.High, h.Low, h.Close, false);
			_Sw06HourResult r = wk.OnHour(DayOfWeek.Wednesday, h.High, h.Low, h.Close, at.Value, Tick, 0.1, 0.1);
			accepted |= r.AcceptLong; hl |= r.HlLong;
		}
		Check(accepted && hl && wk.AcceptedLong, "Wednesday trending above the IB: acceptance once ATR14(60m) is warm, then the HL");
	}
}
