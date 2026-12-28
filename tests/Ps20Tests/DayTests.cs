using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps20Day with the host's setup step (setupBar in the strategy) reduced to the rules (spec 20 sections 4, 5, 5a, 9): m_open on the 09:31 bar (B1), the
// scan from ZoneStartHHMM (B3) to the 12:00 deadline, the latch without re-scan, the zone failure by close and by post-latch pivot (I1), band edges that keep
// scanning (I4), the 09:45 opening block, the pending stop (entry life from the first send, trigger-passed I3, expiry, zone failure while pending), the
// skips at the arm, the one attempt per day and the DAY outcome. The 5-minute bars close on the Data1 minutes divisible by 5.
static partial class Program
{
	sealed class Pv
	{
		public bool IsHigh; public EPs20PivotLabel Label; public DateTime Extreme, Confirm; public double Price, High, Low;
	}

	sealed class Sim
	{
		public readonly _Ps20Day D = new _Ps20Day();
		public readonly List<string> Log = new List<string>();
		public int ZoneStart = 1000, ZoneEnd = 1200, Valid = 2, Q = 1, TopTicks = 2;
		public bool SideBlocked, GateBlocked, ZoneTarget = true, Top;
		public double TargetMult = 0.5, FloorTicks = 14, RthOpen = 5006, RthHigh = 5015, RthLow = 5003, Val = 5004, Vah = 5012;
		public List<double[]> LongRuns = new List<double[]>(), ShortRuns = new List<double[]>();
		public int Sends;
		public string LastSkip;
		public double Widened = double.NaN;
		public DateTime Day = new DateTime(2024, 6, 4);

		public DateTime T(int hh, int mm) { return Day.Add(new TimeSpan(hh, mm, 0)); }
		public Sim() { D.Roll(Day); }
		public void NewDay(DateTime day) { Day = day; D.Roll(day); }
		void skip(string k) { LastSkip = k; Log.Add(k); }

		/// <summary>One closed Data1 bar at hh:mm (a 5-minute close at mm % 5 == 0 with close5), with an optional newly committed pivot.</summary>
		public void Bar(int hh, int mm, double h, double l, double c, double close5 = double.NaN, Pv pv = null, bool rthValue = true)
		{
			TimeSpan et = new TimeSpan(hh, mm, 0);
			bool new5 = mm % 5 == 0;
			double c5 = new5 ? (double.IsNaN(close5) ? c : close5) : double.NaN;
			if (!D.Opened) { if (!_Ps20Rules.OpenBar(rthValue, et, RthOpen)) return; D.Open(T(hh, mm)); }
			if (D.Done)
			{
				if (D.Used && pv != null && D.Latched && classify(pv) == EPs20Pivot.Signal) skip("attempt-used");
				return;
			}
			if (!D.Latched)
			{
				if (new5 && _Ps20Rules.InScanWindow(et, ZoneStart, ZoneEnd)) scan(hh, mm, c);
				if (!D.Latched && _Ps20Rules.PastZoneEnd(et, ZoneEnd)) { D.Finish("no-zone"); skip("no-zone"); }
				return;
			}
			if (new5)
			{
				D.FiveMinuteClose(); D.Check5m();
				if (_Ps20Rules.BeyondFarEdge(D.Side, c5, D.ZoneLow, D.ZoneHigh)) { zoneFilled(); return; }
			}
			if (pv != null)
			{
				EPs20Pivot k = classify(pv);
				if (k == EPs20Pivot.ZoneFilled) { zoneFilled(); return; }
				if (D.Searching)
				{
					if (k == EPs20Pivot.OutsideBand) D.OutsideBand();
					else if (k == EPs20Pivot.Signal) { D.Lock(pv.Price, pv.Extreme, _Ps20Rules.Trigger(D.Side, pv.High, pv.Low, Tick), _Ps20Rules.ZoneStop(D.Side, D.ZoneLow, D.ZoneHigh, Tick), _Ps20Rules.Target(D.Side, D.Side > 0 ? RthHigh : RthLow, D.Height, TargetMult), D.Side > 0 ? RthHigh : RthLow); Log.Add("signal"); }
				}
			}
			if (D.Pending) { pending(c); return; }
			if (D.Locked && !_Ps20Rules.OpeningBlock(et)) arm(c);
		}

		EPs20Pivot classify(Pv pv) { return _Ps20Rules.Classify(D.Side, pv.IsHigh, pv.Label, pv.Extreme, D.LatchTime, pv.Price, D.ZoneLow, D.ZoneHigh, Top, TopTicks, Tick); }

		void scan(int hh, int mm, double c)
		{
			int side; double lo, hi;
			if (!_Ps20Rules.PickZone(LongRuns, ShortRuns, Val, Vah, c, out side, out lo, out hi)) return;
			D.Latch(side, lo, hi, Val, Vah, T(hh, mm).AddMinutes(-1), T(hh, mm));
			Log.Add("zone");
		}

		void zoneFilled() { bool p = D.Pending; D.Finish("zone-filled"); skip(p ? "zone-filled:pending" : "zone-filled"); }

		void arm(double c)
		{
			if (SideBlocked) { D.Spend("side-off"); skip("side-off"); return; }
			if (GateBlocked) { D.Spend("roll-window"); skip("roll-window"); return; }
			if (_Ps20Rules.TriggerPassed(D.Side, c, D.Trigger)) { D.Spend("trigger-passed"); skip("trigger-passed"); return; }
			if (ZoneTarget && !_Ps20Rules.TargetOk(D.Side, D.Target, D.Trigger, Tick)) { D.Spend("no-target"); skip("no-target"); return; }
			if (!_Ps20Rules.StopValid(D.Side, D.Trigger, D.Stop)) { D.Spend("plan-rejected"); skip("plan-rejected"); return; }
			Widened = _Ps20Rules.Widen(D.Side, D.Trigger, D.Stop, FloorTicks * Tick);
			D.Arm();
			if (Q < 1) { D.Cancel("size-0"); skip("size-0"); return; }
			Sends++; Log.Add("arm");
		}

		void pending(double c)
		{
			if (_Ps20Rules.Expired(D.BarsSinceSend, Valid)) { D.Cancel("expired"); skip("expired"); return; }
			if (_Ps20Rules.TriggerPassed(D.Side, c, D.Trigger)) { D.Cancel("trigger-passed"); skip("trigger-passed:resend"); return; }
			if (GateBlocked) { D.Cancel("roll-window"); skip("roll-window:pending"); return; }
			if (Q < 1) { D.Cancel("size-0"); skip("size-0:pending"); return; }
			Sends++;
		}

		public void Fill() { if (D.Pending) D.Filled(); }
	}

	static Sim LongDay() { var s = new Sim(); s.LongRuns.Add(Run(5000, 5002)); return s; }
	static Sim ShortDay() { var s = new Sim(); s.ShortRuns.Add(Run(5018, 5020)); return s; }
	static Pv PvL(Sim s, int eh, int em, int ch, int cm, double price, EPs20PivotLabel lab = EPs20PivotLabel.HL, double hi = 5003.5, double lo = 5001.5) { return new Pv { IsHigh = false, Label = lab, Extreme = s.T(eh, em), Confirm = s.T(ch, cm), Price = price, High = hi, Low = lo }; }
	static Pv PvS(Sim s, int eh, int em, int ch, int cm, double price, EPs20PivotLabel lab = EPs20PivotLabel.LH, double hi = 5018.5, double lo = 5016.5) { return new Pv { IsHigh = true, Label = lab, Extreme = s.T(eh, em), Confirm = s.T(ch, cm), Price = price, High = hi, Low = lo }; }

	/// <summary>The open bars and a latch at 10:00 (long: close 5006 above the 5000-5002 tail; short: close 5010 below the 5018-5020 tail).</summary>
	static void ToLatch(Sim s, int side)
	{
		s.Bar(9, 30, 5007, 5005, 5006); s.Bar(9, 31, 5007, 5005, 5006);
		for (int m = 35; m <= 55; m += 5) s.Bar(9, m, 5007, 5005, side > 0 ? 5006 : 5010);
		s.Bar(10, 0, 5007, 5005, side > 0 ? 5006 : 5010);
	}

	static void Day()
	{
		// B1: m_open on the 09:31 bar, not the 09:30 bar.
		var b = LongDay();
		b.Bar(9, 30, 5007, 5005, 5006);
		Check(!b.D.Opened, "B1: the 09:30 bar does not open the day");
		b.Bar(9, 31, 5007, 5005, 5006);
		Check(b.D.Opened && b.D.OpenTime == b.T(9, 31), "B1: m_open = the 09:31 bar's close stamp");
		var hol = LongDay(); hol.Bar(9, 31, 5007, 5005, 5006, double.NaN, null, false);
		Check(!hol.D.Opened, "B1: a non-RTH value bar never opens the day");

		// B3: no scan before ZoneStartHHMM, a 10:00 close scans.
		var w = LongDay();
		w.Bar(9, 31, 5007, 5005, 5006);
		for (int m = 35; m <= 55; m += 5) w.Bar(9, m, 5007, 5005, 5006);
		Check(!w.D.Latched, "B3: a tail present at 09:35-09:55 never latches before 10:00");
		w.Bar(10, 0, 5007, 5005, 5006);
		Check(w.D.Latched && w.D.Side == 1 && Near(w.D.ZoneLow, 5000) && Near(w.D.ZoneHigh, 5002) && w.D.LatchTime == w.T(10, 0) && w.D.ProfileThrough == w.T(9, 59), "B3: the 10:00 close latches the long zone 5000-5002 (latch 10:00, profile through 09:59)");
		// A Data1 bar that is not a 5-minute close never scans.
		var nb = LongDay(); nb.Bar(9, 31, 5007, 5005, 5006); nb.Bar(10, 1, 5007, 5005, 5006);
		Check(!nb.D.Latched, "scan only on new closed 5-minute bars");

		// No re-scan after the latch.
		w.LongRuns.Clear(); w.LongRuns.Add(Run(4990, 4995));
		w.Bar(10, 5, 5007, 5005, 5006);
		Check(Near(w.D.ZoneLow, 5000) && Near(w.D.ZoneHigh, 5002), "latch: the zone is never re-scanned");

		// 12:00 deadline: a 12:00 latch is allowed; no latch by 12:00 ends the day at the next Data1 bar (no-zone); 12:05 is never scanned.
		var dl = new Sim();
		dl.Bar(9, 31, 5007, 5005, 5006);
		for (int hh = 10; hh <= 11; hh++) for (int m = 0; m < 60; m += 5) dl.Bar(hh, m, 5007, 5005, 5006);
		dl.LongRuns.Add(Run(5000, 5002));
		dl.Bar(12, 0, 5007, 5005, 5006);
		Check(dl.D.Latched && dl.D.LatchTime == dl.T(12, 0), "deadline: the 12:00 close may latch");
		var nz = new Sim();
		nz.Bar(9, 31, 5007, 5005, 5006); nz.Bar(12, 0, 5007, 5005, 5006);
		Check(!nz.D.Done, "deadline: still scanning on the 12:00 bar");
		nz.LongRuns.Add(Run(5000, 5002));
		nz.Bar(12, 1, 5007, 5005, 5006);
		Check(nz.D.Done && !nz.D.Latched && nz.LastSkip == "no-zone" && nz.D.Outcome() == "no-zone" && !nz.D.Used, "deadline: no latch by 12:00 ends the day (no-zone, no attempt used)");
		nz.Bar(12, 5, 5007, 5005, 5006);
		Check(!nz.D.Latched, "deadline: the 12:05 close is never scanned");

		foreach (int side in new[] { +1, -1 })
		{
			Func<Sim> mk = () => side > 0 ? LongDay() : ShortDay();
			Func<Sim, int, int, int, int, double, Pv> pv = (s, eh, em, ch, cm, px) => side > 0 ? PvL(s, eh, em, ch, cm, px) : PvS(s, eh, em, ch, cm, px);
			double inBand = side > 0 ? 5001.5 : 5018.5, trigger = side > 0 ? 5003.75 : 5016.25, calm = side > 0 ? 5003 : 5017;

			// The full path: latch, HL at 10:10 confirmed 10:20, armed at 10:20, re-sent, expired after 2 five-minute closes.
			var s1 = mk(); ToLatch(s1, side);
			Check(s1.D.Latched && s1.D.Side == side, S(side) + " latch at 10:00");
			s1.Bar(10, 5, calm + 0.5, calm - 0.5, calm); s1.Bar(10, 10, calm + 0.5, calm - 0.5, calm); s1.Bar(10, 15, calm + 0.5, calm - 0.5, calm);
			s1.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(s1, 10, 10, 10, 20, inBand));
			Check(s1.D.Locked && Near(s1.D.Trigger, trigger) && Near(s1.D.Stop, side > 0 ? 4999.75 : 5020.25) && Near(s1.D.Target, side > 0 ? 5016 : 5002) && s1.D.Pending && s1.D.Used && s1.Sends == 1,
				S(side) + " signal: trigger " + s1.D.Trigger + ", zone stop " + s1.D.Stop + ", ZoneTarget " + s1.D.Target + " armed on the confirming bar (attempt used)");
			Check(Near(s1.D.RthExtreme, side > 0 ? 5015 : 5003), S(side) + " the session extreme is frozen at the signal");
			s1.RthHigh = 5030; s1.RthLow = 4990;
			s1.Bar(10, 21, calm + 0.5, calm - 0.5, calm);
			Check(s1.Sends == 2 && s1.D.Pending && Near(s1.D.Target, side > 0 ? 5016 : 5002), S(side) + " pending: re-sent every Data1 bar; the frozen target does not follow the session extreme");
			s1.Bar(10, 25, calm + 0.5, calm - 0.5, calm);
			Check(s1.D.Pending && s1.D.BarsSinceSend == 1, S(side) + " pending after one 5-minute close of the first send");
			s1.Bar(10, 30, calm + 0.5, calm - 0.5, calm);
			Check(!s1.D.Pending && s1.D.Done && s1.LastSkip == "expired" && s1.D.Outcome() == "expired", S(side) + " expired after EntryValidBars (2) 5-minute closes from the first send");
			s1.Bar(10, 45, calm + 0.5, calm - 0.5, calm, double.NaN, pv(s1, 10, 35, 10, 45, inBand));
			Check(s1.LastSkip == "attempt-used" && s1.Sends == 3, S(side) + " one attempt per day: a later qualifying pivot logs attempt-used and sends nothing");
			Check(s1.D.Checks5m >= 5, S(side) + " DAY checks5m counts post-latch 5-minute closes (" + s1.D.Checks5m + ")");

			// The fill.
			var f = mk(); ToLatch(f, side);
			f.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(f, 10, 10, 10, 20, inBand));
			f.Fill();
			Check(f.D.Done && f.D.Used && !f.D.Pending && f.D.Outcome() == "filled", S(side) + " fill: the day is done (filled)");

			// I1: a latch-bar or pre-latch pivot is not a signal; the strictly later one is.
			var i1 = mk(); ToLatch(i1, side);
			i1.Bar(10, 5, calm + 0.5, calm - 0.5, calm, double.NaN, pv(i1, 10, 0, 10, 5, inBand));
			i1.Bar(10, 10, calm + 0.5, calm - 0.5, calm, double.NaN, pv(i1, 9, 50, 10, 10, inBand));
			Check(!i1.D.Locked && !i1.D.Done, S(side) + " I1: latch-bar and pre-latch pivots are rejected for the signal");
			// I1: a pre-latch pivot beyond the far edge is not a zone failure.
			i1.Bar(10, 15, calm + 0.5, calm - 0.5, calm, double.NaN, pv(i1, 9, 45, 10, 15, side > 0 ? 4999 : 5021));
			Check(!i1.D.Done, S(side) + " I1: a pre-latch pivot beyond the far edge does not end the day");

			// I4: outside the band keeps scanning; the later in-band pivot signals.
			var i4 = mk(); ToLatch(i4, side);
			i4.Bar(10, 10, calm + 0.5, calm - 0.5, calm, double.NaN, pv(i4, 10, 5, 10, 10, side > 0 ? 5003 : 5017));
			i4.Bar(10, 15, calm + 0.5, calm - 0.5, calm, double.NaN, pv(i4, 10, 10, 10, 15, side > 0 ? 5000.5 : 5019.5));
			Check(!i4.D.Locked && !i4.D.Done && i4.D.HlOutsideBand == 2, S(side) + " I4: beyond the band and the far half keep scanning (hlOutsideBand 2)");
			i4.Bar(10, 30, calm + 0.5, calm - 0.5, calm, double.NaN, pv(i4, 10, 20, 10, 30, inBand));
			Check(i4.D.Locked && i4.D.Pending, S(side) + " I4: the first in-band pivot after them signals");
			// TopOfZone: [mid, zH - 2 ticks) keeps scanning.
			var tz = mk(); tz.Top = true; ToLatch(tz, side);
			tz.Bar(10, 10, calm + 0.5, calm - 0.5, calm, double.NaN, pv(tz, 10, 5, 10, 10, side > 0 ? 5001.25 : 5018.75));
			Check(!tz.D.Locked && !tz.D.Done && tz.D.HlOutsideBand == 1, S(side) + " I4 TopOfZone: a pivot 3 ticks inside the zone edge keeps scanning");
			tz.Bar(10, 15, calm + 0.5, calm - 0.5, calm, double.NaN, pv(tz, 10, 10, 10, 15, side > 0 ? 5002.5 : 5017.5));
			Check(tz.D.Locked, S(side) + " TopOfZone: a pivot 2 ticks beyond the zone edge (zH + 2 / zL - 2) qualifies");

			// Zone failure by close and by post-latch pivot, before and while pending.
			var zc = mk(); ToLatch(zc, side);
			zc.Bar(10, 5, calm + 0.5, calm - 0.5, calm, side > 0 ? 4999.75 : 5020.25);
			Check(zc.D.Done && zc.LastSkip == "zone-filled" && !zc.D.Used && zc.D.Outcome() == "zone-filled", S(side) + " zone failure: a 5-minute close beyond the far edge ends the day (attempt not used)");
			var ze = mk(); ToLatch(ze, side);
			ze.Bar(10, 5, calm + 0.5, calm - 0.5, calm, side > 0 ? 5000 : 5020);
			Check(!ze.D.Done, S(side) + " zone failure: a 5-minute close exactly at the far edge does not end the day");
			var zp = mk(); ToLatch(zp, side);
			zp.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(zp, 10, 10, 10, 20, inBand));
			Check(zp.D.Pending, S(side) + " pending before the zone failure");
			zp.Bar(10, 23, calm + 0.5, calm - 0.5, calm, double.NaN, new Pv { IsHigh = side < 0, Label = EPs20PivotLabel.Other, Extreme = zp.T(10, 15), Confirm = zp.T(10, 23), Price = side > 0 ? 4999.5 : 5020.5 });
			Check(zp.D.Done && !zp.D.Pending && zp.LastSkip == "zone-filled:pending" && zp.D.Used, S(side) + " zone failure: a post-latch pivot beyond the far edge cancels the pending stop (attempt stays used)");
			var zpc = mk(); ToLatch(zpc, side);
			zpc.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(zpc, 10, 10, 10, 20, inBand));
			zpc.Bar(10, 25, calm + 0.5, calm - 0.5, calm, side > 0 ? 4999 : 5021);
			Check(zpc.D.Done && zpc.LastSkip == "zone-filled:pending", S(side) + " zone failure: a 5-minute close beyond the far edge cancels the pending stop");

			// I3: trigger-passed at the first send and on the resend.
			var tp = mk(); ToLatch(tp, side);
			tp.Bar(10, 20, trigger + 1, trigger - 1, trigger, double.NaN, pv(tp, 10, 10, 10, 20, inBand));
			Check(tp.D.Done && tp.D.Used && tp.LastSkip == "trigger-passed" && tp.Sends == 0, S(side) + " I3: close at the trigger at the first send: no stop, attempt used");
			var tr = mk(); ToLatch(tr, side);
			tr.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(tr, 10, 10, 10, 20, inBand));
			tr.Bar(10, 21, trigger + side * 1, trigger - 1, trigger + side * 0.25);
			Check(tr.D.Done && tr.LastSkip == "trigger-passed:resend" && tr.Sends == 1, S(side) + " I3: close beyond the unfilled trigger on the resend cancels (not re-sent)");

			// Skips at the arm consume the attempt.
			var nt = mk(); ToLatch(nt, side);
			if (side > 0) nt.RthHigh = 5002.5; else nt.RthLow = 5017.5;   // target 5003.5 < 5003.75 + tick (short 5016.5 > 5016.25 - tick)
			nt.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(nt, 10, 10, 10, 20, inBand));
			Check(nt.D.Done && nt.D.Used && nt.LastSkip == "no-target", S(side) + " no-target: the target not 1 tick beyond the planned entry uses the attempt");
			var trl = mk(); ToLatch(trl, side); trl.ZoneTarget = false;
			if (side > 0) trl.RthHigh = 5002.5; else trl.RthLow = 5017.5;
			trl.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(trl, 10, 10, 10, 20, inBand));
			Check(trl.D.Pending, S(side) + " Trail: no target check (no no-target skip)");
			var so = mk(); ToLatch(so, side); so.SideBlocked = true;
			so.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(so, 10, 10, 10, 20, inBand));
			Check(so.D.Done && so.D.Used && so.LastSkip == "side-off" && so.Sends == 0, S(side) + " side-off at the arm uses the attempt");
			var gb = mk(); ToLatch(gb, side); gb.GateBlocked = true;
			gb.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(gb, 10, 10, 10, 20, inBand));
			Check(gb.D.Done && gb.D.Used && gb.LastSkip == "roll-window", S(side) + " a gate at the arm uses the attempt");
			var gp = mk(); ToLatch(gp, side);
			gp.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(gp, 10, 10, 10, 20, inBand));
			gp.GateBlocked = true; gp.Bar(10, 21, calm + 0.5, calm - 0.5, calm);
			Check(gp.D.Done && gp.LastSkip == "roll-window:pending", S(side) + " a gate on the resend cancels the pending stop");
			var sz = mk(); ToLatch(sz, side); sz.Q = 0;
			sz.Bar(10, 20, calm + 0.5, calm - 0.5, calm, double.NaN, pv(sz, 10, 10, 10, 20, inBand));
			Check(sz.D.Done && sz.D.Used && sz.LastSkip == "size-0" && sz.Sends == 0, S(side) + " size-0 at the arm uses the attempt, never a forced 1");
			Check(Near(sz.Widened, side > 0 ? 4999.75 : 5020.25), S(side) + " the zone stop deeper than the 14-tick floor is kept (" + sz.Widened + ")");

			// The opening block: a zone and pivot before 09:45 (ZoneStartHHMM 0935) wait for the 09:45 bar.
			var ob = mk(); ob.ZoneStart = 935;
			ob.Bar(9, 31, 5007, 5005, side > 0 ? 5006 : 5010); ob.Bar(9, 35, 5007, 5005, side > 0 ? 5006 : 5010);
			ob.Bar(9, 40, calm + 0.5, calm - 0.5, calm, double.NaN, pv(ob, 9, 36, 9, 40, inBand));
			Check(ob.D.Locked && !ob.D.Pending && ob.Sends == 0, S(side) + " opening block: locked at 09:40 but no stop before 09:45");
			ob.Bar(9, 45, calm + 0.5, calm - 0.5, calm);
			Check(ob.D.Pending && ob.Sends == 1, S(side) + " opening block: armed on the 09:45 bar");

			// A new trading day starts fresh.
			s1.NewDay(s1.Day.AddDays(1));
			Check(!s1.D.Opened && !s1.D.Latched && !s1.D.Used && !s1.D.Done && s1.D.Checks5m == 0 && s1.D.HlOutsideBand == 0 && s1.D.Outcome() == "no-open", S(side) + " new day: fresh state");
		}

		// DAY outcomes without an explicit result.
		var o = LongDay(); ToLatch(o, 1);
		Check(o.D.Outcome() == "no-hl", "DAY: latched without a qualifying HL reads no-hl");
		var o2 = new Sim(); o2.Bar(9, 31, 5007, 5005, 5006);
		Check(o2.D.Outcome() == "no-zone", "DAY: opened without a zone reads no-zone");
		// A Finish keeps the first recorded result.
		var o3 = new _Ps20Day(); o3.Roll(new DateTime(2024, 6, 4)); o3.Finish("zone-filled"); o3.Finish("expired");
		Check(o3.Outcome() == "zone-filled" && !o3.Used, "DAY: the first outcome is kept; Finish does not use the attempt");
	}
}
