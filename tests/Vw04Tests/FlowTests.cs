using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// VW-04 day state machine (spec 45 sections 4, 5, 5a) driven the way the host drives _Vw04Book. Every scenario is written in short-side prices and run for
// both sides: the long side mirrors prices around 5000 (x -> 10000 - x, high <-> low), so the long mirror is checked rule by rule.
static partial class Program
{
	static readonly DateTime Day1 = new DateTime(2024, 6, 3);

	sealed class Sim
	{
		public readonly int Side;                 // -1 short (trend-up morning), +1 long (trend-down morning)
		public readonly _Vw04Book Bk = new _Vw04Book();
		public int Minute = 9 * 60 + 30;          // ET close of the last Data1 bar
		public double Vwap = 5004, Sigma = 4, Poc = 5001, Atr = 4.0, IbHigh = 5010, IbLow = 4995;   // short-side coordinates
		public bool Profile = true, IbComplete = true;
		public int Q = 3;
		public bool AllowLong = true, AllowShort = true, EntryOpen = true, Blackout, News, RollWindow, Rth = true, GxArmed = true, OneSigma;
		public int Position, Floor = 0;
		public double Tk = Tick;                  // the instrument tick (TickTests runs a stock tick 0.01 too)
		public DateTime Day = Day1;
		public List<string> Last = new List<string>();
		public readonly List<string> All = new List<string>();

		public Sim(int side) { Side = side; }
		public double M(double x) { return Side < 0 ? x : 10000 - x; }
		public bool Has(string key) { foreach (string e in Last) { string[] p = e.Split('|'); if (p[1] == key) return true; } return false; }
		public bool Ever(string key) { foreach (string e in All) { string[] p = e.Split('|'); if (p[1] == key) return true; } return false; }
		public string Dump() { return string.Join(" ; ", Last.ToArray()); }
		public bool Disarmed { get { return (Bk.Act & _Vw04Act.Disarm) != 0; } }
		/// <summary>The last-bar event with this key carries risk$ from the frozen trigger (5000.75) and widened stop (5006, floor 0), in short-side prices.</summary>
		public bool Risk(string key) { string want = " risk$(" + _Vw04Rules.Num(Math.Abs(M(5000.75) - M(5006)) * Bpv) + "/contract)"; foreach (string e in Last) { string[] q = e.Split('|'); if (q[1] == key && q[2].Contains(want)) return true; } return false; }
		public bool Sent { get { return (Bk.Act & _Vw04Act.Send) != 0; } }

		_Vw04Bar Base()
		{
			var b = new _Vw04Bar();
			b.Day = Day; b.CloseEt = TimeSpan.FromMinutes(Minute);
			b.Vwap = M(Vwap); b.Sigma = Sigma;
			b.HasPoc = Profile; b.Poc = Profile ? M(Poc) : double.NaN;
			b.Atr5 = Atr; b.IbComplete = IbComplete; b.IbHigh = Side < 0 ? IbHigh : 10000 - IbLow; b.IbLow = Side < 0 ? IbLow : 10000 - IbHigh;
			b.EntryOpen = EntryOpen; b.Blackout = Blackout; b.News = News; b.RollWindow = RollWindow; b.RthValueBar = Rth;
			b.Position = Position; b.GxArmed = GxArmed; b.AllowLong = AllowLong; b.AllowShort = AllowShort;
			b.OneSigmaLong = OneSigma; b.OneSigmaShort = OneSigma;
			b.Tick = Tk; b.Bpv = Bpv; b.FloorTicks = Floor;
			return b;
		}

		void Run()
		{
			Bk.Act = _Vw04Act.None; Bk.Events.Clear();
			Bk.NewDay(Day);
		}

		void Px(_Vw04Bar b, double high, double low, double close)
		{
			b.High = Side < 0 ? high : 10000 - low; b.Low = Side < 0 ? low : 10000 - high; b.Close = M(close);
		}

		/// <summary>One complete RTH 5-minute bar (its last Data1 bar), then the lifecycle / setup as the host orders them.</summary>
		public void Five(double high, double low, double close, int minute)
		{
			Minute = minute;
			Run();
			var b = Base();
			Px(b, high, low, close);
			b.FiveDone = true; b.RthFive = true; b.FiveCloseEt = TimeSpan.FromMinutes(minute); b.FiveHigh = b.High; b.FiveLow = b.Low; b.FiveClose = b.Close;
			Step(b);
		}

		/// <summary>A Data1 bar inside a 5-minute bucket.</summary>
		public void One(double high, double low, double close, int minute)
		{
			Minute = minute;
			Run();
			var b = Base();
			Px(b, high, low, close);
			Step(b);
		}

		void Step(_Vw04Bar b)
		{
			if (Bk.Armed)
			{
				Bk.Pending(b);
				if ((Bk.Act & _Vw04Act.Send) != 0) Bk.PendingSize(Q);
			}
			else Bk.Setup(b, (s, t, st, w) => Q);
			Last = new List<string>(Bk.Events);
			All.AddRange(Bk.Events);
		}

		/// <summary>A trend-up morning (short coordinates): 09:35 ... 10:30 closes above a rising VWAP; VWAP 5000 at 10:00 and 5004.5 at 10:30 (slope 0.75 &gt; 0.6),
		/// POC 4999 at 10:00 and 5001 at 10:30 (migration 2 = 0.5 x ATR5 4, inclusive).</summary>
		public void Morning(bool reach1030 = true)
		{
			for (int m = 9 * 60 + 35; m <= 10 * 60 + 30; m += 5)
			{
				if (!reach1030 && m == 10 * 60 + 30) break;
				Vwap = 4998 + (m - (9 * 60 + 35)) * 0.1;
				if (m == 10 * 60) { Vwap = 5000; Poc = 4999; }
				if (m == 10 * 60 + 30) { Vwap = 5004.5; Poc = 5001; }
				Five(Vwap + 3, Vwap + 0.5, Vwap + 2, m);
			}
			Vwap = 5004; Poc = 5001;
		}

		/// <summary>10:35 ... 11:30 bars (not counted) with closes below the acceptance band.</summary>
		public void Midday()
		{
			for (int m = 10 * 60 + 35; m <= 11 * 60 + 30; m += 5) Five(5003.5, 4999, 5000, m);
		}

		/// <summary>Acceptance at 11:40 (VWAP 5004, sigma 4, band 5003): 11:35 close 5002, 11:40 close 5001.5. The 11:40 acceptance bar (high 5003.5 &lt; 11:35 high 5006
		/// and &lt; VWAP) meets both LH tests but is not the LH.</summary>
		public void Accept()
		{
			Five(5006, 5000, 5002, 11 * 60 + 35);
			Five(5003.5, 5000.5, 5001.5, 11 * 60 + 40);
		}

		/// <summary>The LH at 11:45: high 5003 (&lt; 5003.5 and &lt; VWAP 5004), low 5001, close 5002. Trigger 5000.75.</summary>
		public void Lh() { Five(5003, 5001, 5002, 11 * 60 + 45); }
	}

	static Sim Armed(int side)
	{
		var s = new Sim(side);
		s.Morning(); s.Midday(); s.Accept(); s.Lh();
		return s;
	}

	static Sim AtLh(int side, Action<Sim> before)
	{
		var s = new Sim(side);
		s.Morning(); s.Midday(); s.Accept();
		before(s);
		s.Lh();
		return s;
	}

	static void Flow()
	{
		foreach (int side in new[] { -1, +1 })
		{
			string p = S(side) + " ";

			// Morning proxy.
			{
				var s = new Sim(side); s.Morning();
				Check(s.Ever("MORNING") && s.Bk.MorningDone && s.Bk.Dir == -side && s.Bk.Side == side, p + "morning proxy decides the side at 10:30 (" + string.Join(" ; ", s.All.ToArray()) + ")");
			}
			{
				var s = new Sim(side); s.Morning(false);
				Check(!s.Bk.MorningDone, p + "no proxy before the 10:30 bar");
				s.Midday(); s.Accept(); s.Lh();
				Check(s.Ever("warmup") && s.Bk.Dir == 0 && !s.Bk.Accepted && !s.Bk.Armed, p + "no 10:30 bar (half day / missing bar) -> warmup, no setup");
			}
			{
				var s = new Sim(side); s.Atr = double.NaN; s.Morning();
				Check(s.Ever("warmup") && s.Bk.Dir == 0, p + "ATR5 NaN at 10:30 -> warmup, no setup");
			}
			{
				var s = new Sim(side); s.Profile = false; s.Morning();
				Check(s.Ever("no-profile") && s.Bk.Dir == 0, p + "developing POC missing -> no-profile, no setup");
			}
			{
				var s = new Sim(side);
				for (int m = 9 * 60 + 35; m <= 10 * 60 + 30; m += 5) { s.Vwap = 5000; s.Poc = 5000; s.Five(5001, 4999, 5000.5, m); }
				Check(s.Ever("no-trend") && s.Bk.Dir == 0 && !s.Bk.AttemptUsed, p + "flat morning -> no-trend once, attempt not used");
				s.Vwap = 5004; s.Midday(); s.Accept(); s.Lh();
				Check(!s.Bk.Armed && !s.Bk.Accepted, p + "no-trend day never arms");
			}

			// Signal window and acceptance.
			{
				var s = new Sim(side); s.Morning();
				for (int m = 10 * 60 + 35; m <= 11 * 60 + 30; m += 5) s.Five(5002, 4999, 5000, m);   // closes below the band before 11:30 never count
				s.Five(5002, 4999, 5000, 11 * 60 + 35);
				Check(!s.Bk.Accepted && s.Bk.Run == 1, p + "closes before 11:30 never count: the run starts at the 11:35 bar (run " + s.Bk.Run + ")");
				s.Five(5002, 4999, 5000, 11 * 60 + 40);
				Check(s.Bk.Accepted && s.Has("ACCEPT"), p + "2 consecutive closes strictly beyond VWAP -/+ 0.25 sigma -> acceptance");
			}
			{
				var s = new Sim(side); s.Morning(); s.Midday();
				s.Five(5006, 5000, 5002, 11 * 60 + 35);
				s.Five(5006, 5000, 5003, 11 * 60 + 40);   // equal to VWAP - 0.25 sigma = 5003
				Check(!s.Bk.Accepted && s.Bk.Run == 0, p + "a close equal to VWAP - 0.25 sigma resets the run");
				s.Five(5006, 5000, 5002, 11 * 60 + 45);
				Check(!s.Bk.Accepted && s.Bk.Run == 1, p + "the run restarts after a reset");
			}
			{
				var s = new Sim(side); s.Morning(); s.Midday(); s.Accept();
				Check(s.Bk.Accepted && !s.Bk.LhFound, p + "the acceptance bar that meets both LH tests is not the LH");
				s.Five(5007, 5000, 5002.5, 11 * 60 + 45);   // third close beyond the band, not an LH (higher high)
				Check(s.Bk.Accepted && !s.Bk.LhFound, p + "acceptance persists over a third close beyond the band");
				s.Five(5008, 5001, 5003.5, 11 * 60 + 50);   // between the band and the VWAP
				Check(s.Bk.Accepted, p + "acceptance persists over a close between VWAP - 0.25 sigma and VWAP");
				s.Five(5009, 5001, 5004, 11 * 60 + 55);     // equal to the VWAP
				Check(!s.Bk.Accepted && s.Has(side < 0 ? "back-above-vwap" : "back-below-vwap") && !s.Bk.AttemptUsed, p + "a close equal to the VWAP loses acceptance, attempt kept");
				s.Five(5003.75, 5000, 5002, 12 * 60);
				Check(!s.Bk.LhFound && !s.Bk.Accepted && s.Bk.Run == 1, p + "after losing acceptance a fresh run is needed (no LH sought)");
			}
			{
				var s = new Sim(side); s.Morning(); s.Midday(); s.Accept();
				s.Five(5005, 5000, 5002, 11 * 60 + 45);   // makes the next prev high 5005
				s.Five(5004, 5000, 5002, 11 * 60 + 50);   // high equal to the VWAP: not an LH
				Check(!s.Bk.LhFound, p + "LH needs a high strictly below the VWAP");
				s.Five(5004, 5000, 5002, 11 * 60 + 55);   // high equal to the previous high (and the VWAP): not an LH
				Check(!s.Bk.LhFound, p + "LH needs a high strictly below the previous high");
				s.Five(5003.75, 5000, 5002, 12 * 60);
				Check(s.Bk.Armed && Near(s.Bk.Trigger, s.M(4999.75)), p + "the next qualifying bar is the LH; trigger 1 tick beyond its 5-minute low");
			}
			{
				var s = new Sim(side); s.Morning(); s.Midday(); s.Accept();
				s.One(5003, 4999, 5002, 11 * 60 + 41);   // a lower 1-minute low inside the next bucket
				s.Five(5003, 5001, 5002, 11 * 60 + 45);
				Check(s.Bk.Armed && Near(s.Bk.Trigger, s.M(5000.75)), p + "sell-stop 1 tick below the LH bar's 5-minute low (not a 1-minute low)");
			}

			// Arm.
			{
				var s = Armed(side);
				Check(s.Bk.Armed && s.Sent && s.Has("ARM") && s.Bk.PSide == side && s.Bk.AttemptUsed && s.Bk.SendQty == 3, p + "LH arms the stop on the LH bar (" + s.Dump() + ")");
				Check(Near(s.Bk.Trigger, s.M(5000.75)) && Near(s.Bk.Structural, s.M(5006)) && Near(s.Bk.Widened, s.M(5006)) && Near(s.Bk.Target, s.M(4995)), p + "trigger, stop VWAP + 0.5 sigma and IB-extreme target");
				Check(Near(s.Bk.PLhHigh, side < 0 ? 5003 : 10000 - 5001) && Near(s.Bk.PLhLow, side < 0 ? 5001 : 10000 - 5003), p + "the armed LH bar extremes are kept for the pending checks");
				s.Vwap = 5010; s.Sigma = 9; s.IbLow = 4900;
				s.One(5002, 5001, 5001.5, 11 * 60 + 46);
				Check(s.Sent && Near(s.Bk.Trigger, s.M(5000.75)) && Near(s.Bk.Structural, s.M(5006)) && Near(s.Bk.Target, s.M(4995)), p + "trigger, stop and target frozen at the arm; resent while pending");
			}
			{
				var s = AtLh(side, x => x.Floor = 40);
				Check(s.Bk.Armed && Near(s.Bk.Structural, s.M(5006)) && Near(s.Bk.Widened, s.M(5010.75)), p + "stop widened to the stored floor (40 ticks) from the trigger");
			}
			{
				var s = AtLh(side, x => x.OneSigma = true);
				Check(s.Bk.Armed && Near(s.Bk.Target, s.M(5000)), p + "OneSigma target VWAP -/+ 1 sigma");
			}
			{
				var s = AtLh(side, x => { x.OneSigma = true; x.Sigma = 4; x.Vwap = 5004; });
				Check(s.Bk.Armed, p + "OneSigma 0.75 beyond the trigger arms");
			}
			{
				var s = AtLh(side, x => x.IbLow = 5000.75);
				Check(!s.Bk.Armed && s.Has("no-target") && s.Bk.AttemptUsed, p + "no-target when the target is not 1 tick beyond the trigger, attempt used");
			}
			{
				var s = AtLh(side, x => x.IbComplete = false);
				Check(!s.Bk.Armed && s.Has("no-ib") && s.Bk.AttemptUsed, p + "no-ib, attempt used");
			}
			{
				var s = AtLh(side, x => x.Q = 0);
				Check(!s.Bk.Armed && s.Has("size-0") && s.Bk.AttemptUsed && !s.Sent, p + "size-0 at the arm, attempt used");
			}
			{
				var s = AtLh(side, x => { if (side < 0) x.AllowShort = false; else x.AllowLong = false; });
				Check(!s.Bk.Armed && s.Has("side-off") && s.Bk.AttemptUsed, p + "side-off uses the shared daily attempt");
				s.AllowShort = s.AllowLong = true;
				s.Five(5003.5, 5000, 5002, 11 * 60 + 50); s.Five(5003.25, 5001, 5002, 11 * 60 + 55);
				Check(!s.Bk.Armed && s.Has("attempt-used"), p + "a later LH after the attempt is used: attempt-used");
			}
			foreach (string blk in new[] { "event-blackout", "news", "entry-cutoff", "roll-window" })
			{
				var s = AtLh(side, x => { if (blk == "event-blackout") x.Blackout = true; else if (blk == "news") x.News = true; else if (blk == "entry-cutoff") x.EntryOpen = false; else x.RollWindow = true; });
				Check(!s.Bk.Armed && s.Has(blk) && !s.Bk.AttemptUsed && s.Bk.LhFound, p + blk + " at the arm keeps the attempt and the LH stays pending");
			}
			// LH blocked at the arm by event-blackout / news: arms on the next closed Data1 bar once the block clears.
			foreach (bool news in new[] { false, true })
			{
				var s = AtLh(side, x => { if (news) x.News = true; else x.Blackout = true; });
				s.One(5002.5, 5001, 5002, 11 * 60 + 46);
				Check(!s.Bk.Armed && s.Bk.LhFound, p + (news ? "news" : "blackout") + " still on: still pending");
				s.Blackout = false; s.News = false;
				s.Vwap = 5004.5;
				s.One(5002.5, 5001, 5002, 11 * 60 + 47);
				Check(s.Bk.Armed && s.Sent && s.Has("ARM") && Near(s.Bk.Structural, s.M(5006.5)), p + (news ? "news" : "blackout") + " cleared: the pending LH arms on the next closed Data1 bar, stop computed then");
			}
			{
				var s = AtLh(side, x => x.Blackout = true);
				s.Blackout = false;
				s.One(5001.5, 5000.5, 5000.75, 11 * 60 + 46);   // close at the trigger
				Check(!s.Bk.Armed && s.Has("trigger-passed") && s.Bk.AttemptUsed, p + "trigger-passed checked at the later arm, attempt used");
			}
			{
				var s = AtLh(side, x => x.Blackout = true);
				s.Five(5003.25, 5001, 5002, 11 * 60 + 50);    // breaks the unarmed LH (high 5003.25 > 5003), not an LH itself (above the previous high)
				Check(!s.Bk.Armed && s.Has(side < 0 ? "lh-broken" : "hl-broken") && !s.Bk.LhFound && !s.Bk.AttemptUsed, p + "an unarmed LH broken while blocked is discarded, attempt kept");
				s.Blackout = false;
				s.Five(5003, 5001.5, 5002, 11 * 60 + 55);
				Check(s.Bk.Armed && Near(s.Bk.Trigger, s.M(5001.25)), p + "a new LH is sought while acceptance holds and arms");
			}
			{
				var s = AtLh(side, x => x.Blackout = true);
				s.Five(5003.5, 5001, 5004, 11 * 60 + 50);     // back through the VWAP while the LH is blocked
				Check(!s.Bk.LhFound && !s.Bk.Accepted && s.Has(side < 0 ? "back-above-vwap" : "back-below-vwap"), p + "acceptance lost while the LH is pending: LH discarded");
			}

			// Audit blocker (same class as AV-07 03c3874): LH blocked by event-blackout / news, then a re-arm after VWAP drifts onto the frozen trigger.
			// Short: trigger 5000.75, VWAP 5000.5, sigma 0.5 -> structural stop 5000.75 = trigger. With floor 14 the widened stop still passes.
			foreach (bool news in new[] { false, true })
				foreach (int floor in new[] { 14, 0 })
				{
					var s = AtLh(side, x => { if (news) x.News = true; else x.Blackout = true; x.Floor = floor; });
					Check(!s.Bk.Armed && s.Bk.LhFound && !s.Bk.AttemptUsed, p + "LH blocked, pending before the re-arm");
					s.Blackout = false; s.News = false;
					s.Vwap = 5000.5; s.Sigma = 0.5;
					s.One(5002.5, 5001, 5002, 11 * 60 + 46);
					Check(!s.Bk.Armed && !s.Sent && s.Has("stop-beyond-entry") && !s.Has("ARM") && s.Bk.AttemptUsed && !s.Bk.LhFound,
						p + (news ? "news" : "blackout") + " re-arm with the structural stop on the trigger (floor " + floor + "): stop-beyond-entry, no arm, attempt used (" + s.Dump() + ")");
				}

			// Pending-stop lifecycle.
			{
				var s = Armed(side);
				s.Five(5003.25, 5001, 5002, 11 * 60 + 50);
				Check(!s.Bk.Armed && s.Disarmed && s.Has(side < 0 ? "lh-broken" : "hl-broken") && s.Bk.AttemptUsed, p + "LH broken after the arm cancels (disarm), attempt stays used");
				Check(s.Risk(side < 0 ? "lh-broken" : "hl-broken"), p + "pending lh-broken / hl-broken cancel logs risk$ from the frozen stop (" + s.Dump() + ")");
				s.Five(5003, 5001.5, 5002, 11 * 60 + 55);
				Check(!s.Bk.Armed, p + "no re-arm after a cancel");
			}
			{
				var s = Armed(side);
				s.Five(5003, 5001, 5004, 11 * 60 + 50);
				Check(!s.Bk.Armed && s.Disarmed && s.Has(side < 0 ? "back-above-vwap" : "back-below-vwap"), p + "a 5-minute close at the VWAP cancels the pending stop (disarm)");
				Check(s.Risk(side < 0 ? "back-above-vwap" : "back-below-vwap"), p + "pending back-above / back-below-vwap cancel logs risk$ (" + s.Dump() + ")");
			}
			{
				var s = Armed(side); s.RollWindow = true; s.One(5002, 5001, 5002, 11 * 60 + 46);
				Check(!s.Bk.Armed && s.Disarmed && s.Has("roll-window"), p + "pending roll-window day cancels the pending stop (disarm)");
				Check(s.Risk("roll-window"), p + "pending roll-window cancel logs risk$ (" + s.Dump() + ")");
			}
			{
				var s = Armed(side); s.EntryOpen = false; s.One(5002, 5001, 5002, 15 * 60 + 30);
				Check(!s.Bk.Armed && s.Disarmed && s.Has("entry-expired") && !s.Sent, p + "pending stop cancelled at the entry cut-off (disarm)");
				Check(s.Risk("entry-expired"), p + "pending entry-expired cancel at the cut-off logs risk$ (" + s.Dump() + ")");
			}
			{
				var s = Armed(side); s.Rth = false; s.One(5002, 5001, 5002, 18 * 60 + 1);
				Check(!s.Bk.Armed && s.Disarmed && !s.Sent, p + "pending stop not resent outside RTH (18:00), cancelled and never carried overnight");
				Check(s.Has("entry-expired") && s.Risk("entry-expired"), p + "pending entry-expired cancel outside RTH logs risk$ (" + s.Dump() + ")");
			}
			{
				var s = Armed(side); s.Q = 0; s.One(5002, 5001, 5002, 11 * 60 + 46);
				Check(!s.Bk.Armed && s.Disarmed && s.Has("size-0"), p + "size-0 while pending cancels (disarm)");
				Check(s.Risk("size-0") && s.Dump().Contains("binding cap"), p + "pending size-0 cancel names the binding cap and logs risk$ (" + s.Dump() + ")");
			}
			{
				var s = Armed(side); s.Day = Day1.AddDays(1); s.One(5002, 5001, 5002, 18 * 60 + 1);
				Check(!s.Bk.Armed && s.Disarmed && s.Has("entry-expired") && !s.Bk.AttemptUsed && !s.Bk.MorningDone, p + "the day reset cancels the pending stop (disarm) and clears the day");
				Check(s.Risk("entry-expired"), p + "day-reset entry-expired cancel logs risk$ from the frozen stop (" + s.Dump() + ")");
			}
			{
				var s = Armed(side); double t = s.Bk.Trigger, w = s.Bk.Widened; s.Bk.Act = _Vw04Act.None; s.Bk.PlanRejected();
				Check(!s.Bk.Armed && (s.Bk.Act & _Vw04Act.Disarm) != 0 && s.Bk.Events[s.Bk.Events.Count - 1].Contains("|plan-rejected|") && s.Bk.Events[s.Bk.Events.Count - 1].Contains(" risk$(" + _Vw04Rules.Num(Math.Abs(t - w) * Bpv) + "/contract)"), p + "plan-rejected cancel logs risk$ from the frozen stop (" + string.Join(" ; ", s.Bk.Events.ToArray()) + ")");
			}
			{
				var s = Armed(side); s.Blackout = true; s.One(5002, 5001, 5002, 11 * 60 + 46);
				Check(s.Bk.Armed && !s.Sent && s.Bk.Paused, p + "blackout pauses the pending stop (no resend)");
				s.Blackout = false; s.One(5001, 5000.5, 5000.5, 11 * 60 + 47);
				Check(!s.Bk.Armed && s.Disarmed && s.Has("trigger-passed"), p + "trigger-passed on the first resend after a pause cancels (disarm)");
				Check(s.Risk("trigger-passed"), p + "pending trigger-passed cancel on the resend logs risk$ (" + s.Dump() + ")");
			}
			{
				var s = Armed(side); s.News = true; s.One(5002, 5001, 5002, 11 * 60 + 46);
				Check(s.Bk.Armed && !s.Sent, p + "news window pauses the pending stop");
				s.News = false; s.One(5002, 5001, 5002, 11 * 60 + 47);
				Check(s.Bk.Armed && s.Sent && !s.Bk.Paused, p + "resend after the pause when the trigger is not passed");
			}
			{
				var s = Armed(side); s.GxArmed = false; s.One(5002, 5000, 5001, 11 * 60 + 46);
				Check(!s.Bk.Armed && !s.Sent && s.Has("same-bar-exit") && s.Bk.AttemptUsed, p + "same-bar fill and exit while flat (armed, !GxArmed) never resends");
				s.GxArmed = true; s.Five(5003.5, 5000, 5002, 11 * 60 + 50); s.Five(5003, 5001, 5002, 11 * 60 + 55);
				Check(!s.Bk.Armed, p + "no re-arm after a same-bar fill and exit");
			}
			{
				var s = Armed(side); s.Position = side; s.One(5002, 5000, 5001, 11 * 60 + 46);
				Check(!s.Bk.Armed && s.Bk.AttemptUsed && !s.Disarmed, p + "a fill ends the pending stop without a disarm");
			}
			{
				var s = Armed(side); s.Bk.Act = _Vw04Act.None; s.Bk.RollReset();
				Check(!s.Bk.Armed && (s.Bk.Act & _Vw04Act.Disarm) != 0 && !s.Bk.MorningDone && s.Bk.Dir == 0 && !s.Bk.Accepted && s.Bk.AttemptUsed, p + "rollResetOn(1) cancels the pending stop and clears the morning state, acceptance and LH; the attempt stays used");
				Check(s.Bk.Events[s.Bk.Events.Count - 1].Contains("|roll-window|") && s.Bk.Events[s.Bk.Events.Count - 1].Contains(" risk$(" + _Vw04Rules.Num(Math.Abs(s.M(5000.75) - s.M(5006)) * Bpv) + "/contract)"), p + "roll-reset cancel of the pending stop logs risk$ from the frozen stop (" + string.Join(" ; ", s.Bk.Events.ToArray()) + ")");
			}
			{
				var s = new Sim(side); s.Morning(); s.Midday(); s.Accept();
				s.Bk.Act = _Vw04Act.None; s.Bk.Events.Clear(); s.Bk.RollReset();
				Check(!s.Bk.Accepted && s.Bk.Dir == 0 && !s.Bk.AttemptUsed && s.Bk.Events.Count == 1 && !s.Bk.Events[0].Contains("risk$"), p + "rollResetOn(1) before the arm clears the setup, attempt kept, no risk$ (no frozen stop)");
				s.Lh();
				Check(!s.Bk.Armed, p + "no arm after a roll reset cleared the morning");
			}
		}
	}
}
