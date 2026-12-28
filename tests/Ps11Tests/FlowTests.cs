using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// PS-11 day state machine (spec 43 sections 4, 5, 5a) driven the way the host drives _Ps11Book.
static partial class Program
{
	static readonly DateTime Day1 = new DateTime(2024, 6, 3);

	sealed class Sim
	{
		public readonly _Ps11Book Bk = new _Ps11Book();
		public int Minute = 9 * 60 + 30;          // ET close of the last Data1 bar
		public double Poc = 5000, Vah = 5006, Val = 4994, Atr = 2.0;
		public bool Profile = true;
		public int Q = 3;
		public bool AllowLong = true, AllowShort = true, PlainLh, EntryOpen = true, Blackout, News, RollWindow, Rth = true, GxArmed = true;
		public int Position, Stall = 60, Floor = 0;
		public DateTime Day = Day1;
		public List<string> Last = new List<string>();

		public bool Has(string key) { foreach (string e in Last) { string[] p = e.Split('|'); if (p[1] == key) return true; } return false; }
		public string Dump() { return string.Join(" ; ", Last.ToArray()); }

		_Ps11Bar Base()
		{
			var b = new _Ps11Bar();
			b.Day = Day; b.CloseEt = TimeSpan.FromMinutes(Minute);
			b.HasProfile = Profile; b.Poc = Profile ? Poc : double.NaN; b.Vah = Profile ? Vah : double.NaN; b.Val = Profile ? Val : double.NaN;
			b.Atr5 = Atr; b.EntryOpen = EntryOpen; b.Blackout = Blackout; b.News = News; b.RollWindow = RollWindow; b.RthValueBar = Rth;
			b.Position = Position; b.GxArmed = GxArmed; b.AllowLong = AllowLong; b.AllowShort = AllowShort; b.PlainLh = PlainLh;
			b.StallMinutes = Stall; b.Tick = Tick; b.FloorTicks = Floor;
			return b;
		}

		void Run(bool pendingOnly)
		{
			Bk.Act = _Ps11Act.None; Bk.Events.Clear();
			Bk.NewDay(Day);
		}

		/// <summary>One complete RTH 5-minute bar (its last Data1 bar), then the lifecycle / setup as the host orders them.</summary>
		public void Five(double high, double low, double close, int minute)
		{
			Minute = minute;
			Run(false);
			var b = Base();
			b.High = high; b.Low = low; b.Close = close;
			b.FiveDone = true; b.RthFive = true; b.FiveCloseEt = TimeSpan.FromMinutes(minute); b.FiveHigh = high; b.FiveLow = low; b.FiveClose = close;
			Step(b);
		}

		/// <summary>A Data1 bar inside a 5-minute bucket.</summary>
		public void One(double high, double low, double close, int minute)
		{
			Minute = minute;
			Run(false);
			var b = Base();
			b.High = high; b.Low = low; b.Close = close;
			Step(b);
		}

		void Step(_Ps11Bar b)
		{
			if (Bk.Armed)
			{
				Bk.Pending(b);
				if ((Bk.Act & _Ps11Act.Send) != 0) Bk.PendingSize(Q);
			}
			else Bk.SetupWithSize(b, (s, t, st, w) => Q);
			Last = new List<string>(Bk.Events);
		}

		/// <summary>Morning bars 09:35 .. 11:00 with a flat range, establishing the session extremes.</summary>
		public void Morning(double high, double low)
		{
			for (int m = 9 * 60 + 35; m <= 11 * 60; m += 5) Five(high, low, (high + low) / 2, m);
		}
	}

	/// <summary>Short setup at 11:05 (high 5010, hiRef 5010) and LH at 11:10 (high 5008, low 5004, close 5001 &lt; VAH 5002). Trigger 5003.75.</summary>
	static Sim ShortArmed()
	{
		var s = new Sim();
		s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		return s;
	}

	static void Flow()
	{
		// --- short setup and arm
		var s = new Sim();
		s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		Check(s.Bk.Short.Setup && Near(s.Bk.Short.Ref, 5010) && s.Has("EXTREME"), "short: unratified new high at 11:05 starts the setup (" + s.Dump() + ")");
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(s.Bk.Armed && s.Bk.PSide == -1 && Near(s.Bk.Trigger, 5003.75) && Near(s.Bk.Structural, 5010.25) && Near(s.Bk.Target, 5000) && s.Bk.AttemptUsed
			&& (s.Bk.Act & _Ps11Act.Send) != 0 && s.Bk.SendQty == 3, "short: LH arms the sell-stop 1 tick below the LH low, stop hiRef + 1 tick, target POC (" + s.Dump() + ")");
		Check(!s.Has("trigger-passed"), "trigger-passed never on the first arm on the LH bar");

		// 11:00 bar excluded
		s = new Sim();
		s = new Sim();
		for (int m = 9 * 60 + 35; m < 11 * 60; m += 5) s.Five(5002, 4996, 4999, m);
		s.Five(5010, 5004, 5008, 11 * 60);
		Check(!s.Bk.Short.Setup && !s.Has("EXTREME"), "short: a new high on the 11:00 bar does not start a setup");

		// extension / stall failures
		s = new Sim(); s.Morning(5002, 4996); s.Poc = 5008;
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		Check(!s.Bk.Short.Setup && s.Has("not-extended"), "short: not-extended when the high is < 1.5 x ATR5 above the POC");
		s = new Sim(); s.Morning(5002, 4996); s.Atr = double.NaN;
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		Check(!s.Bk.Short.Setup && s.Has("warmup"), "short: warmup when ATR5 is NaN");
		s = new Sim(); s.Morning(5002, 4996); s.Profile = false;
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		Check(!s.Bk.Short.Setup && s.Has("no-profile"), "short: no-profile when the developing profile is unusable");
		s = new Sim(); s.Morning(5002, 4996); s.PlainLh = true; s.Profile = false; s.Atr = double.NaN;
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		Check(s.Bk.Short.Setup, "ControlArm = PlainLh skips the extension and stall tests");

		// POC following
		s = new Sim(); s.Morning(5002, 4996);
		s.Poc = 5001; s.Five(5002, 4996, 4999, 11 * 60 + 5);   // POC rose at 11:05 (no new high)
		s.Poc = 5000; s.Five(5010, 5004, 5008, 11 * 60 + 10);
		Check(!s.Bk.Short.Setup && s.Has("poc-following"), "short: poc-following when a sample in the window rose (" + s.Dump() + ")");

		// later qualifying new high replaces; failing new high clears
		s = new Sim(); s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5012, 5007, 5011, 11 * 60 + 10);
		Check(s.Bk.Short.Setup && Near(s.Bk.Short.Ref, 5012), "short: a later qualifying new high replaces the setup");
		s.Poc = 5011; s.Five(5014, 5010, 5013, 11 * 60 + 15);
		Check(!s.Bk.Short.Setup && s.Has("new-extreme"), "short: a later new high beyond hiRef clears the setup (" + s.Dump() + ")");
		s = new Sim(); s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Poc = 5008; s.Five(5010, 5006, 5009, 11 * 60 + 10);   // high equals hiRef: not beyond, but a new high vs the previous bar? no
		s.Poc = 5000;
		// a later new high that fails the extension without trading beyond hiRef cannot happen (a new high is above hiRef); the failing bar clears it through new-extreme first

		// LH needs close below VAH
		s = new Sim(); s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5006, 11 * 60 + 10);
		Check(!s.Bk.Armed && !s.Bk.Short.LhFound, "short: a lower high closing at the VAH is not the LH");
		s.Five(5007, 5004, 5004.5, 11 * 60 + 15);
		Check(s.Bk.Armed, "short: the next lower high closing below the VAH is the LH");

		// unarmed LH broken before the arm
		s = new Sim(); s.Morning(5002, 4996); s.Blackout = true;
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(!s.Bk.Armed && s.Bk.Short.LhFound && s.Has("event-blackout") && !s.Bk.AttemptUsed, "short: blackout at the arm keeps the attempt and the LH");
		s.Five(5009, 5005, 5007, 11 * 60 + 15);
		Check(!s.Bk.Short.LhFound && s.Bk.Short.Setup && s.Has("lh-broken") && !s.Bk.AttemptUsed, "short: a 5-minute high above an unarmed LH discards it (lh-broken, attempt kept) (" + s.Dump() + ")");
		s.Blackout = false;
		s.Five(5007, 5003, 5003.5, 11 * 60 + 20);
		Check(s.Bk.Armed && Near(s.Bk.Trigger, 5002.75), "short: a new LH after the break arms (" + s.Dump() + ")");

		// blocked LH retried on a later Data1 bar; trigger-passed on the retried arm
		s = new Sim(); s.Morning(5002, 4996); s.News = true;
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(!s.Bk.Armed && s.Has("news") && !s.Bk.AttemptUsed, "short: news window at the arm keeps the attempt");
		s.News = false;
		s.One(5006, 5004, 5005, 11 * 60 + 11);
		Check(s.Bk.Armed, "short: the blocked LH is retried on the next closed Data1 bar (" + s.Dump() + ")");
		s = new Sim(); s.Morning(5002, 4996); s.EntryOpen = false;
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(!s.Bk.Armed && s.Has("entry-cutoff") && !s.Bk.AttemptUsed, "short: entry cut-off at the arm keeps the attempt");
		s.EntryOpen = true;
		s.One(5004, 5003, 5003.5, 11 * 60 + 11);
		Check(!s.Bk.Armed && s.Has("trigger-passed") && s.Bk.AttemptUsed, "short: trigger-passed on a retried arm uses the attempt (" + s.Dump() + ")");

		// pre-arm new-extreme on a Data1 trade above hiRef
		s = new Sim(); s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.One(5010.25, 5007, 5010, 11 * 60 + 6);
		Check(!s.Bk.Short.Setup && s.Has("new-extreme") && !s.Bk.AttemptUsed, "short: a Data1 trade above hiRef before the arm clears the setup (attempt kept) (" + s.Dump() + ")");
		s.Five(5011, 5007, 5010, 11 * 60 + 10);
		Check(s.Bk.Short.Setup && Near(s.Bk.Short.Ref, 5011), "short: the completed 5-minute bar holding that trade is tested as a new extreme");

		// side-off, size-0, no-target
		s = new Sim(); s.AllowShort = false; s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(!s.Bk.Armed && s.Has("side-off") && s.Bk.AttemptUsed, "short: side-off uses the shared attempt");
		s = new Sim(); s.Q = 0; s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(!s.Bk.Armed && s.Has("size-0") && s.Bk.AttemptUsed, "short: size-0 at the arm uses the attempt");
		s = new Sim(); s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Poc = 5003.75; s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(!s.Bk.Armed && s.Has("no-target") && s.Bk.AttemptUsed, "short: no-target when the POC is not 1 tick below the trigger (" + s.Dump() + ")");

		// floor widening stored
		s = new Sim(); s.Floor = 40; s.Morning(5002, 4996);
		s.Five(5010, 5004, 5008, 11 * 60 + 5);
		s.Five(5008, 5004, 5004.5, 11 * 60 + 10);
		Check(s.Bk.Armed && Near(s.Bk.Widened, 5003.75 + 10), "short: stop widened to the stored floor ticks from the trigger (" + s.Bk.Widened + ")");

		// --- pending lifecycle
		s = ShortArmed();
		s.One(5007, 5004, 5005, 11 * 60 + 11);
		Check(s.Bk.Armed && (s.Bk.Act & _Ps11Act.Send) != 0, "pending: resent on the next RTH bar");
		s.Five(5008.25, 5004, 5005, 11 * 60 + 15);
		Check(!s.Bk.Armed && s.Has("lh-broken") && (s.Bk.Act & _Ps11Act.Disarm) != 0 && s.Bk.AttemptUsed, "pending: lh-broken cancels the pending stop, disarms, attempt used (" + s.Dump() + ")");
		s = ShortArmed();
		s.One(5010.25, 5005, 5009, 11 * 60 + 11);
		Check(!s.Bk.Armed && s.Has("new-extreme") && (s.Bk.Act & _Ps11Act.Disarm) != 0, "pending: new-extreme cancels the pending stop (" + s.Dump() + ")");
		s = ShortArmed();
		s.EntryOpen = false; s.One(5007, 5004, 5005, 15 * 60 + 31);
		Check(!s.Bk.Armed && s.Has("entry-expired") && (s.Bk.Act & _Ps11Act.Disarm) != 0, "pending: cancelled at the entry cut-off");
		s.EntryOpen = true; s.Rth = false; s.One(5007, 5004, 5005, 18 * 60 + 5);
		Check(!s.Bk.Armed && (s.Bk.Act & _Ps11Act.Send) == 0, "pending: not resent at 18:00");
		s = ShortArmed();
		s.RollWindow = true; s.One(5007, 5004, 5005, 11 * 60 + 11);
		Check(!s.Bk.Armed && s.Has("roll-window"), "pending: roll-window day cancels");
		s = ShortArmed();
		s.Blackout = true; s.One(5007, 5004, 5005, 11 * 60 + 11);
		Check(s.Bk.Armed && s.Bk.Paused && (s.Bk.Act & _Ps11Act.Send) == 0, "pending: blackout pauses the resend");
		s.Blackout = false; s.One(5004, 5003, 5003.5, 11 * 60 + 12);
		Check(!s.Bk.Armed && s.Has("trigger-passed"), "pending: trigger-passed on the first resend after a pause cancels (" + s.Dump() + ")");
		s = ShortArmed();
		s.Blackout = true; s.One(5007, 5004, 5005, 11 * 60 + 11);
		s.Blackout = false; s.One(5007, 5004, 5005, 11 * 60 + 12);
		Check(s.Bk.Armed && (s.Bk.Act & _Ps11Act.Send) != 0, "pending: resent after the pause when the trigger is not passed");
		s = ShortArmed();
		s.Q = 0; s.One(5007, 5004, 5005, 11 * 60 + 11);
		Check(!s.Bk.Armed && s.Has("size-0"), "pending: size-0 while pending cancels");

		// same-bar fill and stop-out, judged after exitBar (flat, armed, !GxArmed)
		s = ShortArmed();
		s.GxArmed = false; s.Position = 0;
		s.One(5007, 5003, 5004, 11 * 60 + 11);
		Check(!s.Bk.Armed && s.Has("same-bar-exit") && s.Bk.AttemptUsed && (s.Bk.Act & _Ps11Act.Send) == 0 && !s.Bk.Short.Setup, "same-bar fill and stop-out: attempt stays used, setup cleared, never resent (" + s.Dump() + ")");
		s = ShortArmed();
		s.GxArmed = true; s.One(5007, 5003, 5004, 11 * 60 + 11);
		Check(s.Bk.Armed && (s.Bk.Act & _Ps11Act.Send) != 0, "still armed by GX while flat: the pending stop is resent");

		// rollResetOn(1) cancels a pending stop
		s = ShortArmed();
		s.Bk.Act = _Ps11Act.None; s.Bk.Events.Clear();
		s.Bk.RollReset();
		Check(!s.Bk.Armed && (s.Bk.Act & _Ps11Act.Disarm) != 0 && !s.Bk.Short.Setup, "rollResetOn(1) cancels a pending stop and clears the setup");

		// day reset cancels a pending stop left from the previous day
		s = ShortArmed();
		s.Bk.Act = _Ps11Act.None;
		Check(s.Bk.NewDay(Day1.AddDays(1)) && !s.Bk.Armed && (s.Bk.Act & _Ps11Act.Disarm) != 0 && !s.Bk.AttemptUsed, "day reset cancels a pending stop left from the previous day and clears the attempt");

		// --- long mirror
		s = new Sim(); s.Morning(5004, 4998);
		s.Five(4996, 4990, 4992, 11 * 60 + 5);
		Check(s.Bk.Long.Setup && Near(s.Bk.Long.Ref, 4990) && !s.Bk.Short.Setup, "long: unratified new low starts the long setup (" + s.Dump() + ")");
		s.Five(4996, 4992, 4995.5, 11 * 60 + 10);
		Check(s.Bk.Armed && s.Bk.PSide == +1 && Near(s.Bk.Trigger, 4996.25) && Near(s.Bk.Structural, 4989.75) && Near(s.Bk.Target, 5000), "long: HL arms the buy-stop 1 tick above the HL high, stop loRef - 1 tick (" + s.Dump() + ")");
		s.Five(4996, 4991.75, 4995, 11 * 60 + 15);
		Check(!s.Bk.Armed && s.Has("hl-broken"), "long: hl-broken cancels the pending stop (" + s.Dump() + ")");

		s = new Sim(); s.Morning(5004, 4998); s.Blackout = true;
		s.Five(4996, 4990, 4992, 11 * 60 + 5);
		s.Five(4996, 4992, 4995.5, 11 * 60 + 10);
		s.Five(4995, 4991, 4993, 11 * 60 + 15);
		Check(!s.Bk.Long.LhFound && s.Has("hl-broken") && !s.Bk.AttemptUsed, "long: a 5-minute low below an unarmed HL discards it (attempt kept) (" + s.Dump() + ")");

		// both setups live on one day; ambiguous LH + HL
		s = new Sim(); s.Morning(5004, 4998);
		s.Five(5010, 4990, 5000, 11 * 60 + 5);
		Check(s.Bk.Short.Setup && s.Bk.Long.Setup, "short and long setups can both be live on one day (" + s.Dump() + ")");
		s.Vah = 5006; s.Val = 4994;
		s.Five(5008, 4992, 5000, 11 * 60 + 10);
		Check(!s.Bk.Armed && s.Has("ambiguous-signal") && !s.Bk.AttemptUsed && !s.Bk.Short.LhFound && !s.Bk.Long.LhFound && s.Bk.Short.Setup && s.Bk.Long.Setup,
			"LH and HL on the same 5-minute bar: ambiguous-signal, both discarded, attempt kept (" + s.Dump() + ")");
	}
}
