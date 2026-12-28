using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// A bar-by-bar model of the strategy's decision order (spec 32 section 4; SourceTests checks that CalcBar keeps this order): the day reset, the
// buffer and the naked update on every closed Data1 bar, the passive touch use while busy, the rejection on the first closed 5-minute bar at or
// after the touch, then touch detection (judged at once when the touch bar also closes the 5-minute bar). It drives the real _Ps21Rules / _Ps21Tracker.
static partial class Program
{
	sealed class Sig { public int Side; public double Level, Entry, Stop, Target; public DateTime Time; }

	sealed class Sim
	{
		public readonly _Ps21Tracker Tr = new _Ps21Tracker();
		public bool ValueEdges, InPos, Sent;
		public double Atr = 4;   // delta = max(2 ticks, 0.4) = 0.5
		public int FloorTicks = 14, Bar;
		public TimeSpan Start = new TimeSpan(9, 45, 0), Cutoff = new TimeSpan(15, 30, 0);
		public _Ps21Level PendingLevel; public int PendingSide; public DateTime PendingTime;
		public DateTime Day = DateTime.MinValue, Last5 = DateTime.MinValue; public double C5 = double.NaN, PrevClose = double.NaN;
		public readonly List<string> Skips = new List<string>();
		public readonly List<Sig> Signals = new List<Sig>();
		public readonly List<_Ps21Level> BusyUsed = new List<_Ps21Level>();

		double Delta(int side) { return side > 0 ? _Ps21Rules.Delta(2, 0.10, Tick, Atr) : _Ps21Rules.Delta(2, 0.10, Tick, Atr); }

		/// <summary>One closed Data1 bar (ET end time). c5 / t5: a 5-minute bar that closes on this bar (NaN = none).</summary>
		public void Step(DateTime et, double high, double low, double close, double c5 = double.NaN)
		{
			Bar++;
			DateTime day = et.Date;
			if (day != Day) { Day = day; PendingLevel = null; }
			Tr.PushBar(Bar, high, low);
			Tr.UpdateNaked(high, low, _Ps21Rules.Eps(Tick));
			bool fresh = !double.IsNaN(c5) && et.Minute % 5 == 0;
			if (fresh) { Last5 = et; C5 = c5; }
			double c1 = PrevClose; PrevClose = close;
			if (double.IsNaN(c1)) return;
			bool window = _Ps21Rules.InTouchWindow(et.TimeOfDay, Start, et.TimeOfDay <= Cutoff);
			bool busy = InPos || Sent || PendingLevel != null;
			if (busy && window) Tr.PassiveUse(ValueEdges, c1, high, low, Delta(+1), Delta(-1), _Ps21Rules.Eps(Tick), BusyUsed);
			if (fresh && PendingLevel != null) Reject(et, close);
			if (!InPos && !Sent && PendingLevel == null && window) Touch(et, high, low, close, c1);
		}

		void Touch(DateTime et, double high, double low, double close, double c1)
		{
			_Ps21Level lv = _Ps21Tracker.Nearest(Tr.Candidates(ValueEdges), c1);
			if (lv == null) { Skips.Add("no-level"); return; }
			int side = _Ps21Rules.SideOf(c1, lv.Price);
			double d = Delta(side);
			if (double.IsNaN(d)) { Skips.Add("warmup"); return; }
			if (!_Ps21Rules.Touched(side, lv.Price, d, high, low, _Ps21Rules.Eps(Tick))) return;
			lv.Used = true; PendingLevel = lv; PendingSide = side; PendingTime = et;
			if (Last5 >= PendingTime) Reject(et, close);
		}

		void Reject(DateTime et, double close)
		{
			if (PendingLevel == null || Last5 < PendingTime) return;
			_Ps21Level lv = PendingLevel; int side = PendingSide; PendingLevel = null;
			if (!_Ps21Rules.Rejected(side, C5, lv.Price)) { Skips.Add("no-rejection"); return; }
			if (et.TimeOfDay > Cutoff) { Skips.Add("entry-cutoff"); return; }
			double stop = _Ps21Rules.Widen(side, close, _Ps21Rules.StopLevel(side, lv.Price, 1, Tick), FloorTicks * Tick);
			if (!_Ps21Rules.StopOk(side, close, stop, Tick)) { Skips.Add("stop-beyond-entry"); return; }
			Signals.Add(new Sig { Side = side, Level = lv.Price, Entry = close, Stop = stop, Target = _Ps21Rules.Target(side, close, stop, 1.0), Time = et });
			Sent = true;
		}
	}

	static DateTime At(int h, int m, int d = 3) { return new DateTime(2024, 6, d, h, m, 0); }

	static void Flow()
	{
		// Long: a naked POC 5000 below; the 10:02 bar touches 5000.25 (within 0.5); the 10:05 5-minute bar closes 5001 > 5000: market entry at 5001.
		var s = new Sim();
		s.Tr.Register(1, 1, 5000, 5010, 4990, E);
		s.Step(At(10, 0), 5004, 5003, 5003.5, 5003.5);
		s.Step(At(10, 1), 5003.5, 5002, 5002.25);
		s.Step(At(10, 2), 5002.5, 5000.25, 5000.75);
		Check(s.PendingLevel != null && s.PendingSide == 1 && s.Tr.Find(1, EPs21Kind.Poc).Used && s.Tr.Find(1, EPs21Kind.Poc).Naked, "L flow: the touch within delta opens a pending touch and uses the level (still naked: not traded)");
		s.Step(At(10, 3), 5001.5, 5000.5, 5001);
		s.Step(At(10, 4), 5001.5, 5000.75, 5001.25);
		Check(s.Signals.Count == 0, "L flow: no signal before the 5-minute bar closes");
		s.Step(At(10, 5), 5001.5, 5000.75, 5001, 5001);
		Check(s.Signals.Count == 1 && s.Signals[0].Side == 1 && Near(s.Signals[0].Entry, 5001) && Near(s.Signals[0].Stop, 4997.5) && Near(s.Signals[0].Target, 5004.5),
			"L flow: the 10:05 rejection close 5001 > 5000 -> entry 5001, stop 4999.75 widened to 14 ticks (4997.5), target 1 R (5004.5)");

		// A failed rejection uses the level up for good; the next approach goes to the next nearest level.
		var f = new Sim();
		f.Tr.Register(1, 1, 5000, 5010, 4990, E); f.Tr.Register(2, 2, 4995, 5011, 4989, E);
		f.Step(At(10, 6), 5003, 5002, 5002.5);
		f.Step(At(10, 7), 5002.5, 5000.5, 5000.5);
		f.Step(At(10, 10), 5000.5, 4999.75, 4999.75, 4999.75);
		Check(f.Signals.Count == 0 && f.Skips.Contains("no-rejection") && f.Tr.Find(2, EPs21Kind.Poc).Naked && !f.Tr.Find(2, EPs21Kind.Poc).Used, "flow: the 5-minute close below the level is no-rejection");
		Check(f.Tr.Find(1, EPs21Kind.Poc).Used && !f.Tr.Find(1, EPs21Kind.Poc).Naked, "flow: the failed level stays used (and is now traded)");
		f.Step(At(10, 11), 5003, 4999, 5002);
		f.Step(At(10, 12), 5002, 5001, 5001);
		Check(_Ps21Tracker.Nearest(f.Tr.Candidates(false), 5001).SessionKey == 2, "flow: the next nearest naked unused level is the other profile's POC");

		// A rejection close equal to the level is not a rejection.
		var eq = new Sim();
		eq.Tr.Register(1, 1, 5000, 5010, 4990, E);
		eq.Step(At(10, 11), 5003, 5002, 5002.5);
		eq.Step(At(10, 12), 5002.5, 5000.5, 5001);
		eq.Step(At(10, 15), 5001, 5000.25, 5000, 5000);
		Check(eq.Signals.Count == 0 && eq.Skips.Contains("no-rejection"), "flow: a 5-minute close equal to the level is no-rejection (strict)");

		// The touch bar closes the 5-minute bar: that 5-minute bar is the first at or after the touch, judged on the same bar.
		var tb = new Sim();
		tb.Tr.Register(1, 1, 5000, 5010, 4990, E);
		tb.Step(At(10, 4), 5003, 5002, 5002.5);
		tb.Step(At(10, 5), 5002.5, 5000.5, 5001.5, 5001.5);
		Check(tb.Signals.Count == 1 && tb.PendingLevel == null && Near(tb.Signals[0].Entry, 5001.5), "flow: a touch on the 10:05 bar is confirmed by the 10:05 5-minute close on the same bar");

		// 09:45 boundary: a 09:44 touch is outside (the level is not used); the 09:45 bar opens the touch.
		var w = new Sim();
		w.Tr.Register(1, 1, 5000, 5010, 4990, E);
		w.Step(At(9, 43), 5003, 5002, 5002.5);
		w.Step(At(9, 44), 5002.5, 5000.5, 5001);
		Check(w.PendingLevel == null && !w.Tr.Find(1, EPs21Kind.Poc).Used, "flow: a 09:44 ET touch is outside the window and does not use the level");
		w.Step(At(9, 45), 5001.5, 5000.25, 5001, 5001);
		Check(w.Signals.Count == 1, "flow: the 09:45 ET bar is inside the window (touch and its own 5-minute close)");

		// Warm-up: ATR5 NaN skips (warmup) without using the level.
		var wu = new Sim { Atr = double.NaN };
		wu.Tr.Register(1, 1, 5000, 5010, 4990, E);
		wu.Step(At(10, 21), 5003, 5002, 5002.5);
		wu.Step(At(10, 22), 5002.5, 5000.25, 5001);
		Check(wu.Skips.Contains("warmup") && !wu.Tr.Find(1, EPs21Kind.Poc).Used && wu.PendingLevel == null, "flow: ATR5 warm-up logs warmup and the level is not used up");

		// Short mirror: a naked POC 5000 above, the 11:02 bar High 4999.75 (within 0.5), the 11:05 close 4999 < 5000.
		var sh = new Sim();
		sh.Tr.Register(1, 1, 5000, 5010, 4990, E);
		sh.Step(At(11, 1), 4997.5, 4996.5, 4997);
		sh.Step(At(11, 2), 4999.75, 4997, 4999);
		sh.Step(At(11, 5), 4999.5, 4998.5, 4999, 4999);
		Check(sh.Signals.Count == 1 && sh.Signals[0].Side == -1 && Near(sh.Signals[0].Stop, 5002.5) && Near(sh.Signals[0].Target, 4995.5), "S flow: the rejection close 4999 < 5000 -> short entry 4999, stop widened to 5002.5, target 4995.5");

		// Day reset clears a pending touch (the level stays used).
		var dr = new Sim();
		dr.Tr.Register(1, 1, 5000, 5010, 4990, E);
		dr.Step(At(15, 28), 5003, 5002, 5002.5);
		dr.Step(At(15, 29), 5002.5, 5000.5, 5001);
		Check(dr.PendingLevel != null, "flow: a 15:29 touch is pending");
		dr.Step(At(9, 31, 4), 5001, 5000.75, 5001);
		Check(dr.PendingLevel == null && dr.Tr.Find(1, EPs21Kind.Poc).Used, "flow: the next trading day clears the pending touch; the level stays used");

		// A touch while another touch is pending, or while an entry is pending / a position is open, uses that level (G10a).
		var bz = new Sim();
		bz.Tr.Register(1, 1, 5000, 5010, 4990, E); bz.Tr.Register(2, 2, 4999, 5011, 4989, E);
		bz.Step(At(12, 1), 5003, 5002, 5002.5);
		bz.Step(At(12, 2), 5002.5, 5000.25, 5001);
		Check(bz.PendingLevel != null && bz.PendingLevel.SessionKey == 1, "flow: the nearest level (5000) is the pending touch");
		bz.Step(At(12, 3), 5001, 4999.25, 5000.5);
		Check(bz.Tr.Find(2, EPs21Kind.Poc).Used && bz.BusyUsed.Count == 1, "flow: the other level (4999) touched while the touch is pending is used up (touch-while-busy)");
		var ps = new Sim { InPos = true };
		ps.Tr.Register(1, 1, 5000, 5010, 4990, E);
		ps.Step(At(13, 1), 5003, 5002, 5002.5);
		ps.Step(At(13, 2), 5002.5, 5000.5, 5001);
		Check(ps.Tr.Find(1, EPs21Kind.Poc).Used && ps.PendingLevel == null, "flow: a touch while in a position uses the level up and opens no touch");
		ps.InPos = false;
		ps.Step(At(13, 3), 5001.5, 5000.25, 5001);
		Check(ps.PendingLevel == null && ps.Skips.Contains("no-level"), "flow: after the position the used level is never treated as a first touch (no-level)");
		var ov = new Sim { InPos = true };
		ov.Tr.Register(1, 1, 5000, 5010, 4990, E);
		ov.Step(At(20, 1), 5003, 5002, 5002.5);
		ov.Step(At(20, 2), 5002.5, 5000.5, 5001);
		Check(!ov.Tr.Find(1, EPs21Kind.Poc).Used, "flow: outside the touch window (overnight) proximity does not use a level");

		// LevelSet ValueEdges: the naked VAH 5010 approached from above; the POC 5000 is ignored.
		var ve = new Sim { ValueEdges = true };
		ve.Tr.Register(1, 1, 5000, 5010, 4990, E);
		ve.Step(At(14, 1), 5013, 5012, 5012.5);
		ve.Step(At(14, 2), 5012.5, 5010.5, 5011);
		ve.Step(At(14, 5), 5011.5, 5010.75, 5011.25, 5011.25);
		Check(ve.Signals.Count == 1 && Near(ve.Signals[0].Level, 5010) && ve.Signals[0].Side == 1 && !ve.Tr.Find(1, EPs21Kind.Poc).Used, "flow: LevelSet ValueEdges trades the naked VAH (5010) from above; the POC is not a candidate");
	}
}
