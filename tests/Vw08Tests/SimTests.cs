using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// A bar-by-bar simulation of the VW-08 host on 1-minute ET bars (spec 34 section 10): the CalcBar order of the strategy (day reset, roll latch, RTH VWAP,
// flat-by test, unfilled check, flat-by exit, signal) driving the real _Vw08Day / _Vw08Rules, the GX cut-off helpers the host's entryOpen() and flatByDue()
// use (ExitSession.CutoffFor / EntryBlocked) and the #159 sizer. Every market order fills at the next bar's open.
static partial class Program
{
	sealed class Fill { public DateTime Time; public int From, To; public double Price; public string Orders; }

	sealed class Vw08Sim
	{
		public readonly _Vw08Day Day = new _Vw08Day();
		public int Pos;
		public int FixedQ = 1;
		public bool ZeroSize, Refuse;
		public Func<DateTime, ExitSession.FlatDay> Calendar = d => ExitSession.FlatDay.Regular;
		public readonly List<Fill> Fills = new List<Fill>();
		public readonly List<string> Log = new List<string>();
		public readonly List<string> Sent = new List<string>();   // orders sent on the last bar
		int m_exitSide, m_exitQty, m_entrySide, m_entryQty;

		public static DateTime TradingDay(DateTime et) { return et.Hour >= 18 ? et.Date.AddDays(1) : et.Date; }

		public void Bar(DateTime et, double o, double h, double l, double c, double v, bool roll = false)
		{
			if ((m_exitQty > 0 || m_entryQty > 0) && !Refuse)
			{
				int from = Pos;
				var names = new List<string>();
				if (m_exitQty > 0 && Math.Sign(Pos) == m_exitSide) { Pos = 0; names.Add(_Vw08Rules.ExitName(m_exitSide)); }
				if (m_entryQty > 0) { Pos = m_entrySide * m_entryQty; names.Add(_Vw08Rules.EntryName(m_entrySide)); }
				Fills.Add(new Fill { Time = et, From = from, To = Pos, Price = o, Orders = string.Join("+", names) });
			}
			m_exitSide = m_exitQty = m_entrySide = m_entryQty = 0;
			Sent.Clear();
			// (0) day reset and the roll latch
			DateTime day = TradingDay(et);
			if (Day.Roll(day) && Day.LastDay != DateTime.MinValue) Log.Add("DAY " + Day.LastDay.ToString("yyyy-MM-dd") + " entries(" + Day.LastEntries + ") reversals(" + Day.LastReversals + ")");
			if (roll) Day.MarkRoll();
			ExitSession.FlatDay fd = Calendar(day);
			TimeSpan end = fd.EndHhmm >= 0 ? new TimeSpan(fd.EndHhmm / 100, fd.EndHhmm % 100, 0) : new TimeSpan(16, 0, 0);
			bool weekday = day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday;
			bool rth = weekday && !fd.Closed && et.Date == day && et.TimeOfDay > new TimeSpan(9, 30, 0) && et.TimeOfDay <= end;
			// (1) the RTH VWAP
			if (rth) Day.Vwap.Add(h, l, c, v);
			// (2) the flat-by test (flatByDue: the first bar at or after the cut-off; the evening session is not due)
			ExitSession.FlatCutoff cut = ExitSession.CutoffFor(day, 1555, fd);
			bool flatDue = weekday && !fd.Closed && et.Date == day && et >= cut.At;
			// (3) unfilled
			int exp;
			if (Day.Unfilled(Math.Sign(Pos), out exp)) Log.Add("SKIP unfilled " + et.ToString("HH:mm"));
			if (flatDue) { if (Pos != 0) { Exit(Math.Sign(Pos), Math.Abs(Pos)); Day.Sent(0); Log.Add("FLAT " + et.ToString("HH:mm")); } return; }
			if (!rth) return;
			// (4) the signal
			double vw = Day.Vwap.Value;
			if (double.IsNaN(vw)) { Log.Add("SKIP warmup " + et.ToString("HH:mm")); return; }
			int prev = Day.Desired;
			int desired = _Vw08Rules.DesiredSide(c, vw, prev);
			Day.Desired = desired;
			bool entryOpen = !(et.Date == day && ExitSession.EntryBlocked(et, TimeSpan.FromMinutes(1), cut.At));
			string gate = _Vw08Rules.GateKey(Day.RollBlocked, entryOpen);
			Vw08Decision d = _Vw08Rules.Decide(Math.Sign(Pos), desired, gate);
			int q = 0;
			if (d.EntrySide != 0)
			{
				int side = d.EntrySide;
				SizeProposal p = _PortSize.Propose(ESizingMode.FixedContracts, FixedQ, 100000, 0.5, 0.01, 0.2, side, c, _Vw08Rules.ReferenceStop(side, c, Tick), double.NaN, Bpv, double.NaN, double.NaN);
				q = ZeroSize ? 0 : p.q;
				if (!string.IsNullOrEmpty(p.invalid)) Log.Add("ERROR size " + p.invalid);
				if (!_Vw08Rules.ApplySize(ref d, q)) Log.Add("SKIP size-0 " + et.ToString("HH:mm"));
			}
			if (d.Skip != null) Log.Add("SKIP " + d.Skip + " " + et.ToString("HH:mm"));
			if (desired != prev) Log.Add("SIGNAL " + _Vw08Rules.SideText(desired) + " " + et.ToString("HH:mm") + " " + _Vw08Rules.ActionWord(d.Action));
			if (d.ExitSide != 0) Exit(d.ExitSide, Math.Abs(Pos));
			if (d.EntrySide != 0)
			{
				m_entrySide = d.EntrySide; m_entryQty = q; Sent.Add(_Vw08Rules.EntryName(d.EntrySide));
				if (d.Action == EVw08Action.Reverse) Day.Reversals++; else Day.Entries++;
			}
			if (d.ExitSide != 0 || d.EntrySide != 0) Day.Sent(d.EntrySide);
		}

		void Exit(int side, int qty) { m_exitSide = side; m_exitQty = qty; Sent.Add(_Vw08Rules.ExitName(side)); }

		public bool Has(string prefix) { foreach (string s in Log) if (s.StartsWith(prefix, StringComparison.Ordinal)) return true; return false; }
		public int CountLog(string prefix) { int n = 0; foreach (string s in Log) if (s.StartsWith(prefix, StringComparison.Ordinal)) n++; return n; }
	}

	static DateTime T(DateTime day, int hh, int mm) { return day.Date.AddHours(hh).AddMinutes(mm); }

	/// <summary>A flat bar at price px (H = L = C = O = px) with volume v.</summary>
	static void Flat(Vw08Sim s, DateTime et, double px, double v = 100, bool roll = false) { s.Bar(et, px, px, px, px, v, roll); }

	static void Sim()
	{
		foreach (int side in new[] { 1, -1 }) { Basic(side); Cutoff1554(side); FlatBy(side); SizeZero(side); }
		Overnight();
		Rolls();
		LateSplice();
		EarlyClose();
		Unfilled();
		Warmup();
		RandomParity();
	}

	// Mirror prices around 100 for the short side.
	static double M(int side, double px) { return side > 0 ? px : 200 - px; }

	static void Basic(int side)
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 3, 12);   // Tuesday, no roll
		Flat(s, T(d, 9, 30), M(side, 100));
		Check(double.IsNaN(s.Day.Vwap.Value) && s.Sent.Count == 0, S(side) + " sim: the 09:30 bar is not an RTH value bar (not in the VWAP, no signal)");
		s.Bar(T(d, 9, 31), M(side, 100), M(side, 102), M(side, 99), M(side, 102), 10);
		Check(Near(s.Day.Vwap.Value, M(side, 101), 1e-9), S(side) + " sim: the VWAP resets at the first RTH bar = its typical price");
		Check(s.Sent.Count == 1 && s.Sent[0] == _Vw08Rules.EntryName(side) && s.Has("SIGNAL " + _Vw08Rules.SideText(side) + " 09:31 enter"), S(side) + " sim: the first close beyond the VWAP sends the market entry (no 09:30-09:45 block)");
		Flat(s, T(d, 9, 32), M(side, 102.5), 10);
		Check(s.Pos == side && s.Fills.Count == 1 && Near(s.Fills[0].Price, M(side, 102.5)) && s.Fills[0].Time == T(d, 9, 32), S(side) + " sim: the entry fills at the next bar's open, 1 contract");
		Check(s.Sent.Count == 0, S(side) + " sim: still beyond the VWAP -> hold, nothing sent");
		// Hold on a close equal to the VWAP: a bar at exactly the VWAP leaves it unchanged.
		double vw = s.Day.Vwap.Value;
		Check(vw == M(side, 101.75), S(side) + " sim: the VWAP after two bars is exactly 101.75 (mirrored for short)");
		Flat(s, T(d, 9, 33), vw, 20);
		Check(s.Day.Vwap.Value == vw && s.Sent.Count == 0 && s.Day.Desired == side, S(side) + " sim: a close equal to the VWAP keeps the side (no order)");
		// Opposite close: host exit + opposite entry on the same bar.
		s.Bar(T(d, 9, 34), M(side, 100.5), M(side, 100.5), M(side, 99), M(side, 99), 400);
		Check(s.Sent.Count == 2 && s.Sent[0] == _Vw08Rules.ExitName(side) && s.Sent[1] == _Vw08Rules.EntryName(-side) && s.Has("SIGNAL " + _Vw08Rules.SideText(-side) + " 09:34 reverse"),
			S(side) + " sim: the opposite close sends the host exit " + _Vw08Rules.ExitName(side) + " and the opposite entry " + _Vw08Rules.EntryName(-side) + " on the same bar (B2)");
		Flat(s, T(d, 9, 35), M(side, 98.75), 10);
		Fill f = s.Fills[s.Fills.Count - 1];
		Check(s.Pos == -side && s.Fills.Count == 2 && f.From == side && f.To == -side && f.Time == T(d, 9, 35) && Near(f.Price, M(side, 98.75)) && f.Orders.Contains("+"),
			S(side) + " sim: both legs fill at the same next open (single-bar reversal, Gate 0 parity)");
		Check(s.Day.Reversals == 1 && s.Day.Entries == 1, S(side) + " sim: the day counts 1 entry and 1 reversal");
		// A zero-volume bar is not added to the VWAP, but its close is still compared.
		vw = s.Day.Vwap.Value;
		s.Bar(T(d, 9, 36), M(side, 98.75), M(side, 120), M(side, 98.75), M(side, 120), 0);
		Check(Near(s.Day.Vwap.Value, vw) && s.Sent.Count == 2, S(side) + " sim: a Volume 0 bar is not in the VWAP (G2a); its close above the VWAP still reverses");
		Flat(s, T(d, 9, 37), M(side, 110), 10);
		Check(s.Pos == side && !s.Has("ERROR"), S(side) + " sim: reversed back; no sizer Error with the reference stop (NB1)");
		// The next day starts with a fresh VWAP and the previous day's DAY line.
		Flat(s, T(d, 18, 1), M(side, 150), 1000);
		Check(s.Has("DAY 2024-03-12 entries(1) reversals(2)") && double.IsNaN(s.Day.Vwap.Value) && s.Day.Desired == 0, S(side) + " sim: the 18:00 bar opens the next trading day (DAY line, VWAP reset)");
	}

	static void Cutoff1554(int side)
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 3, 13);
		s.Bar(T(d, 15, 50), M(side, 100), M(side, 101), M(side, 99), M(side, 99), 100);   // first RTH bar of the run: typical 99.67, close 99 -> -side
		Flat(s, T(d, 15, 51), M(side, 99), 10);
		Check(s.Pos == -side, S(side) + " sim 15:54: positioned on the other side");
		s.Bar(T(d, 15, 52), M(side, 99), M(side, 99), M(side, 99), M(side, 99), 10);
		s.Bar(T(d, 15, 53), M(side, 99), M(side, 99.5), M(side, 99), M(side, 99.5), 10);
		Check(s.Sent.Count == 0, S(side) + " sim 15:54: still on the same side at 15:53");
		s.Bar(T(d, 15, 54), M(side, 99.5), M(side, 102), M(side, 99.5), M(side, 102), 10);
		Check(s.Sent.Count == 1 && s.Sent[0] == _Vw08Rules.ExitName(-side) && s.Has("SKIP entry-cutoff 15:54") && s.Has("SIGNAL " + _Vw08Rules.SideText(side) + " 15:54 exit-only"),
			S(side) + " sim 15:54: the opposite close on the 15:54 bar sends only the host exit; the opposite entry is blocked by entryOpen() (O4)");
		Flat(s, T(d, 15, 55), M(side, 102), 10);
		Check(s.Pos == 0 && s.Fills[s.Fills.Count - 1].Time == T(d, 15, 55) && s.Sent.Count == 0 && !s.Has("FLAT"), S(side) + " sim 15:54: flat at the 15:55 open instead of reversing; nothing more at the flat-by");
		Flat(s, T(d, 15, 56), M(side, 110), 10); Flat(s, T(d, 16, 0), M(side, 110), 10);
		Check(s.Pos == 0 && s.Sent.Count == 0, S(side) + " sim 15:54: no entry at or after the flat-by");
	}

	static void FlatBy(int side)
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 3, 14);
		s.Bar(T(d, 15, 50), M(side, 100), M(side, 101), M(side, 99), M(side, 101), 100);
		Flat(s, T(d, 15, 51), M(side, 101), 10);
		Check(s.Pos == side, S(side) + " sim flat-by: positioned before the flat-by");
		s.Bar(T(d, 15, 52), M(side, 101), M(side, 101), M(side, 90), M(side, 90), 10);   // reversal at 15:52 (next bar 15:53 < cut-off): allowed
		Check(s.Sent.Count == 2, S(side) + " sim flat-by: a reversal at 15:52 is still allowed (fill bar 15:53 before the cut-off)");
		Flat(s, T(d, 15, 53), M(side, 90), 10);
		Check(s.Pos == -side, S(side) + " sim flat-by: reversed at 15:53");
		Flat(s, T(d, 15, 54), M(side, 90), 10);
		Flat(s, T(d, 15, 55), M(side, 90), 10);
		Check(s.Sent.Count == 1 && s.Sent[0] == _Vw08Rules.ExitName(-side) && s.Has("FLAT 15:55"), S(side) + " sim flat-by: the 15:55 bar sends the host flat-by exit (flatByDue)");
		Flat(s, T(d, 15, 56), M(side, 130), 10);
		Check(s.Pos == 0 && s.Sent.Count == 0 && s.Fills[s.Fills.Count - 1].Time == T(d, 15, 56), S(side) + " sim flat-by: flat at the 15:56 open; a close beyond the VWAP after the flat-by sends nothing");
		Flat(s, T(d, 16, 15), M(side, 130), 10); Flat(s, T(d, 17, 59), M(side, 130), 10);
		Check(s.Pos == 0 && s.Fills.Count == 3, S(side) + " sim flat-by: no order until the next trading day (3 fills: entry, reversal, flat-by)");
	}

	static void SizeZero(int side)
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 3, 15);
		s.Bar(T(d, 10, 0), M(side, 100), M(side, 101), M(side, 99), M(side, 101), 100);
		Flat(s, T(d, 10, 1), M(side, 101), 10);
		s.ZeroSize = true;
		s.Bar(T(d, 10, 2), M(side, 101), M(side, 101), M(side, 95), M(side, 95), 10);
		Check(s.Sent.Count == 1 && s.Sent[0] == _Vw08Rules.ExitName(side) && s.Has("SKIP size-0 10:02"), S(side) + " sim size-0: the reversal keeps its host exit and drops the entry");
		Flat(s, T(d, 10, 3), M(side, 95), 10);
		Check(s.Pos == 0 && s.Sent.Count == 0, S(side) + " sim size-0: flat; still q 0 -> nothing sent");
		s.ZeroSize = false;
		Flat(s, T(d, 10, 4), M(side, 95), 10);
		Check(s.Sent.Count == 1 && s.Sent[0] == _Vw08Rules.EntryName(-side), S(side) + " sim size-0: the desired side is kept while flat, so the host re-enters it when q is back (Gate 0 keeps its intent)");
	}

	static void Overnight()
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 3, 18);   // Monday; the session opens Sunday 18:00 ET
		Flat(s, new DateTime(2024, 3, 17, 18, 1, 0), 120, 5000);
		Flat(s, T(d, 3, 0), 80, 5000);
		Flat(s, T(d, 9, 30), 90, 5000);
		Check(double.IsNaN(s.Day.Vwap.Value) && s.Sent.Count == 0 && s.Fills.Count == 0 && s.Day.Day == d, "sim: overnight and 09:30 bars are not in the RTH VWAP and send nothing (the chart Session VWAP would include them)");
		s.Bar(T(d, 9, 31), 100, 102, 98, 101, 10);
		Check(Near(s.Day.Vwap.Value, (102 + 98 + 101) / 3.0), "sim: the first RTH bar sets the VWAP alone");
		double vw0 = s.Day.Vwap.Value;
		Flat(s, T(d, 16, 1), 50, 10);
		Check(s.Pos == 1 && Near(s.Day.Vwap.Value, vw0) && s.Sent.Count == 1 && s.Sent[0] == "VW08LX", "sim: a bar after the value end is not in the VWAP and sends no entry; only the flat-by exit");
		var w = new Vw08Sim();
		Flat(w, new DateTime(2024, 3, 16, 11, 0, 0), 100, 10);   // Saturday
		Check(w.Sent.Count == 0 && double.IsNaN(w.Day.Vwap.Value), "sim: a weekend bar is not an RTH bar");
	}

	static void Rolls()
	{
		// Session before the roll (A) trades; roll session (B) and the session after (C) do not; D trades again (G0-b, G2b).
		var s = new Vw08Sim();
		DateTime a = new DateTime(2024, 3, 12), b = a.AddDays(1), c = a.AddDays(2), dd = a.AddDays(3);
		s.Bar(T(a, 10, 0), 100, 101, 99, 101, 100);
		Check(s.Sent.Count == 1, "roll: the session before a roll is not skipped (G2b)");
		Flat(s, T(a, 10, 1), 101, 10);
		Flat(s, T(a, 15, 55), 101, 10); Flat(s, T(a, 15, 56), 101, 10);
		Check(s.Pos == 0, "roll: flat at the end of the session before");
		Flat(s, T(a, 18, 1), 101, 10, true);   // the roll event on the reopen bar of session B
		s.Bar(T(b, 10, 0), 100, 101, 99, 101, 100);
		Check(s.Sent.Count == 0 && s.Has("SKIP roll-window 10:00"), "roll: no entry on the roll session (roll-window skip)");
		Flat(s, T(b, 18, 1), 101, 10);
		s.Bar(T(c, 10, 0), 100, 101, 99, 99, 100);
		Check(s.Sent.Count == 0 && s.Has("SKIP roll-window 10:00") && s.Day.RollPrev, "roll: no entry on the session after the roll");
		Flat(s, T(c, 18, 1), 101, 10);
		s.Bar(T(dd, 10, 0), 100, 101, 99, 99, 100);
		Check(s.Sent.Count == 1 && s.Sent[0] == "VW08SE", "roll: two sessions after the roll trade again");
	}

	static void LateSplice()
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 6, 12);
		s.Bar(T(d, 10, 0), 100, 101, 99, 101, 100);
		Flat(s, T(d, 10, 1), 101, 10);
		Check(s.Pos == 1, "late splice: long before the splice");
		Flat(s, T(d, 11, 0), 101, 10, true);   // rollResetOn(1) on a late splice later in the session (O4)
		Check(s.Day.RollToday && s.Sent.Count == 0, "late splice: the session is latched as a roll session; the long is held");
		s.Bar(T(d, 11, 1), 101, 101, 90, 90, 1000);
		Check(s.Sent.Count == 1 && s.Sent[0] == "VW08LX" && s.Has("SKIP roll-window 11:01"), "late splice: the opposite close exits the long; the short entry is blocked by the roll gate (O4)");
		Flat(s, T(d, 11, 2), 90, 10);
		Flat(s, T(d, 11, 3), 130, 1000);
		Check(s.Pos == 0 && s.Sent.Count == 0, "late splice: no new entry for the rest of the roll session");
		Flat(s, T(d, 18, 1), 101, 10);
		s.Bar(T(d.AddDays(1), 10, 0), 100, 101, 99, 101, 100);
		Check(s.Sent.Count == 0 && s.Day.RollPrev, "late splice: the session after is skipped too");
	}

	static void EarlyClose()
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 11, 29);   // day after Thanksgiving: RTH ends 13:00 ET in this emulation
		s.Calendar = day => day == d ? new ExitSession.FlatDay { EndHhmm = 1300, Reason = "early close" } : ExitSession.FlatDay.Regular;
		s.Bar(T(d, 12, 50), 100, 101, 99, 101, 100);
		Flat(s, T(d, 12, 51), 101, 10);
		Flat(s, T(d, 12, 52), 101, 10); Flat(s, T(d, 12, 53), 101, 10);
		s.Bar(T(d, 12, 54), 101, 101, 90, 90, 1000);
		Check(s.Sent.Count == 1 && s.Sent[0] == "VW08LX" && s.Has("SKIP entry-cutoff 12:54"), "early close: the cut-off moves to 12:55 (12:54 opposite close exits only)");
		Flat(s, T(d, 12, 55), 90, 10);
		Check(s.Pos == 0 && s.Sent.Count == 0, "early close: flat at 12:55; nothing after the early flat-by");
		Flat(s, T(d, 12, 58), 130, 10);
		Check(s.Sent.Count == 0, "early close: no entry after the early flat-by");
	}

	static void Unfilled()
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 3, 19);
		s.Refuse = true;   // e.g. the Portfolio Trader MM refuses the order
		s.Bar(T(d, 10, 0), 100, 101, 99, 101, 100);
		Check(s.Sent.Count == 1, "unfilled: entry sent");
		Flat(s, T(d, 10, 1), 101, 10);
		Check(s.Pos == 0 && s.Has("SKIP unfilled 10:01") && s.Sent.Count == 1, "unfilled: the next bar logs unfilled and re-sends the kept side");
		s.Refuse = false;
		Flat(s, T(d, 10, 2), 101, 10);
		Check(s.Pos == 1 && s.CountLog("SKIP unfilled") == 1, "unfilled: filled on the re-send; one unfilled line");
		// Unfilled on the flat-by bar is checked before the flat-by return.
		var f = new Vw08Sim();
		f.Bar(T(d, 15, 53), 100, 101, 99, 101, 100);
		f.Refuse = true;
		Flat(f, T(d, 15, 54), 101, 10);
		Flat(f, T(d, 15, 55), 101, 10);
		Check(f.Has("SKIP unfilled 15:54") && f.Pos == 0 && !f.Has("FLAT"), "unfilled: logged before any early return; a flat host sends no flat-by exit");
	}

	static void Warmup()
	{
		var s = new Vw08Sim();
		var d = new DateTime(2024, 3, 20);
		s.Bar(T(d, 9, 31), 100, 101, 99, 101, 0);
		Check(s.Has("SKIP warmup 09:31") && s.Sent.Count == 0, "warmup: no RTH bar with volume yet -> warmup skip, nothing sent");
		s.Bar(T(d, 9, 32), 100, 101, 99, 101, 10);
		Check(s.Sent.Count == 1, "warmup: the first bar with volume starts the signal");
	}

	/// <summary>Gate 0 parity on random days: an independent reference (the Gate 0 canary rule: intent from close vs the RTH VWAP of the bars with volume,
	/// nothing at or after 15:55, the opposite close reverses) against the simulated fills, long and short.</summary>
	static void RandomParity()
	{
		var rng = new Random(20261227);
		int days = 0, mismatches = 0, revs = 0, overnight = 0, splitFills = 0;
		for (int k = 0; k < 40; k++)
		{
			var s = new Vw08Sim();
			DateTime d = new DateTime(2024, 4, 1).AddDays(k);
			if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
			days++;
			double px = 5000, sumPv = 0, sumV = 0;
			int intent = 0, refPos = 0, pendingRef = int.MinValue;
			for (DateTime et = T(d, 9, 31); et <= T(d, 16, 0); et = et.AddMinutes(1))
			{
				double o = px;
				px += Math.Round((rng.NextDouble() - 0.5) * 8) * Tick;
				double h = Math.Max(o, px) + Tick, l = Math.Min(o, px) - Tick, c = px, v = rng.Next(0, 10) == 0 ? 0 : rng.Next(1, 500);
				// reference: orders from the previous bar fill at this open
				if (pendingRef != int.MinValue) { refPos = pendingRef; pendingRef = int.MinValue; }
				s.Bar(et, o, h, l, c, v);
				if (v > 0) { sumPv += (h + l + c) / 3.0 * v; sumV += v; }
				if (Math.Sign(s.Pos) != refPos) mismatches++;
				if (et.TimeOfDay >= new TimeSpan(15, 55, 0)) { if (refPos != 0) pendingRef = 0; continue; }
				if (sumV <= 0) continue;
				double vw = sumPv / sumV;
				if (c > vw) intent = 1; else if (c < vw) intent = -1;
				bool lastBar = et.TimeOfDay >= new TimeSpan(15, 54, 0);   // the host's entryOpen(): the fill bar must end before 15:55
				if (intent != 0 && intent != refPos) pendingRef = lastBar ? 0 : intent;
				if (pendingRef == 0 && refPos == 0) pendingRef = int.MinValue;
			}
			revs += s.Day.Reversals;
			if (s.Pos != 0) overnight++;
			foreach (Fill f in s.Fills) if (f.From != 0 && f.To != 0 && f.From != f.To && !f.Orders.Contains("+")) splitFills++;
		}
		Check(days > 20 && mismatches == 0, "parity: " + days + " random days, the simulated position matches the Gate 0 rule reference on every bar (" + mismatches + " mismatches; the 15:54 bar exits instead of reversing, O4)");
		Check(revs > days * 5, "parity: the canary reverses often (" + revs + " reversals in " + days + " days; catalogue ~15 per day)");
		Check(overnight == 0 && splitFills == 0, "parity: never held past the flat-by; every reversal fills both legs at one open");
	}
}
