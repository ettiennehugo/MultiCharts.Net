using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 17 sections 3, 4, 5 (state): the ETH VWAP accumulation (the 09:30 bar included) and freeze, the day roll, the one attempt, and a bar-by-bar
// driver of the host's order (ETH VWAP -> opening filters at the first RTH bar -> fill / time stop -> pending stop -> signal) built on the real
// _Ts06Rules / _Ts06Day: window edges, the first lower high / higher low, a stop re-sent on 09:45 filling on 09:46, expiry, target-passed and bad-stop
// consuming the day, attempt-used, the 10:15 clock exit and the long mirror.
static partial class Program
{
	sealed class B
	{
		public int H, M; public bool Same, Rth; public double O, Hi, Lo, C, V;
		public TimeSpan T { get { return new TimeSpan(H, M, 0); } }
	}
	static B Ev(int h, int m, double o, double hi, double lo, double c, double v = 100) { return new B { H = h, M = m, Same = false, Rth = false, O = o, Hi = hi, Lo = lo, C = c, V = v }; }
	static B On(int h, int m, double o, double hi, double lo, double c, double v = 100) { return new B { H = h, M = m, Same = true, Rth = false, O = o, Hi = hi, Lo = lo, C = c, V = v }; }
	static B Rt(int h, int m, double o, double hi, double lo, double c, double v = 100) { return new B { H = h, M = m, Same = true, Rth = true, O = o, Hi = hi, Lo = lo, C = c, V = v }; }

	sealed class Opt
	{
		public double Vah = 5010, Val = 4990, Atr = 40, InvLong = 0.3, InvShort = 0.3, Atr5 = 6, StopAtr = 0.5; public bool Atr5Mode; public bool AllowLong = true, AllowShort = true;
		public int Start = 935, End = 945, TimeStop = 1015, FloorTicks = 14;
	}

	/// <summary>The host's CalcBar order for one trading day, on the real rules and day state. Returns the event log ("arm 09:35 4997.75 ..." etc.).</summary>
	static List<string> Drive(List<B> bars, Opt o, out _Ts06Day d)
	{
		var log = new List<string>();
		d = new _Ts06Day();
		d.Roll(new DateTime(2024, 6, 4));
		double onH = 0, onL = 0;
		bool inPos = false, inv = false, sentLast = false;
		int side = 0;
		for (int i = 0; i < bars.Count; i++)
		{
			B b = bars[i];
			string t = b.T.ToString(@"hh\:mm");
			if (!d.Vwap.Frozen && _Ts06Rules.EthBar(b.Rth, b.Same, b.T, Et(9, 30)))
			{
				d.Vwap.Add(b.Hi, b.Lo, b.C, b.V);
				if (onH == 0 || b.Hi > onH) onH = b.Hi;
				if (onL == 0 || b.Lo < onL) onL = b.Lo;
			}
			if (!d.Opened && b.Rth)
			{
				int s;
				string key = _Ts06Rules.Context(true, false, o.Atr, d.Vwap.Value, b.O, o.Vah, o.Val, o.InvLong, o.InvShort, out s);
				if (key != null) { d.Open(0, onH, onL); log.Add("skip " + key); }
				else if (_Ts06Rules.SideOff(s, o.AllowLong, o.AllowShort)) { d.Open(0, onH, onL); log.Add("skip side-off"); }
				else { d.Open(s, onH, onL); log.Add("open " + s); }
			}
			// The resting stop sent on the previous bar fills on this bar when price trades through it.
			if (!inPos && d.Pending && sentLast && (d.Side > 0 ? b.Hi >= d.Trigger : b.Lo <= d.Trigger)) { inPos = true; side = d.Side; d.Filled(); log.Add("fill " + t); }
			sentLast = false;
			if (inPos)
			{
				if (inv) { inPos = false; log.Add("exit " + _Ts06Rules.ExitLabel("INVALIDATE", b.T, o.TimeStop) + " " + t); continue; }   // GX market exit the bar after Invalidate
				if (_Ts06Rules.TimeStopDue(b.T, o.TimeStop)) { inv = true; log.Add("invalidate " + t); }
				continue;
			}
			if (d.Pending)
			{
				if (_Ts06Rules.Expired(b.T, o.End)) { d.Cancel(); log.Add("expired " + t); continue; }
				sentLast = true; log.Add("send " + t);
				continue;
			}
			if (!d.Opened || d.Side == 0 || i == 0 || !_Ts06Rules.InWindow(b.T, o.Start, o.End)) continue;
			B p = bars[i - 1];
			if (!_Ts06Rules.Signal(d.Side, b.Hi, p.Hi, b.Lo, p.Lo)) continue;
			if (d.Used) { log.Add("attempt-used " + t); continue; }
			double trig = _Ts06Rules.Trigger(d.Side, b.Hi, b.Lo, Tick);
			double stop = _Ts06Rules.Stop(d.Side, o.Atr5Mode, trig, d.OnHigh, d.OnLow, o.Atr5, o.StopAtr);
			d.Lock(trig, stop, d.V);
			if (!_Ts06Rules.TargetOk(d.Side, d.V, trig)) { d.Spend(); log.Add("target-passed " + t); continue; }
			if (_Ts06Rules.BadStop(d.Side, o.Atr5Mode, trig, stop)) { d.Spend(); log.Add("bad-stop " + t); continue; }
			double w = _Ts06Rules.Widen(d.Side, trig, stop, o.FloorTicks * Tick);
			d.Arm();
			sentLast = true;
			log.Add("arm " + t + " " + _Ts06Rules.Num(trig) + " " + _Ts06Rules.Num(w) + " " + _Ts06Rules.Num(d.V));
		}
		return log;
	}

	static bool Logged(List<string> log, string what) { foreach (string s in log) if (s.StartsWith(what, StringComparison.Ordinal)) return true; return false; }
	static string Find(List<string> log, string prefix) { foreach (string s in log) if (s.StartsWith(prefix, StringComparison.Ordinal)) return s; return ""; }

	/// <summary>An overnight session: evening and overnight bars around eth, the 09:30 bar, then flat RTH bars from 09:31 to 10:30 at rth.</summary>
	static List<B> Session(double eth, double ethHi, double ethLo, double bar930Close, double rth)
	{
		var bars = new List<B>
		{
			Ev(18, 1, eth, eth + 1, eth - 1, eth, 50), Ev(22, 0, eth, eth + 1, eth - 1, eth, 50),
			On(3, 0, eth, ethHi, ethLo, eth, 100), On(8, 30, eth, eth + 1, eth - 1, eth, 100),
			On(9, 30, bar930Close, bar930Close + 0.5, bar930Close - 0.5, bar930Close, 200),
		};
		for (int m = 31; m <= 90; m++) bars.Add(Rt(9 + m / 60, m % 60, rth, rth + 1, rth - 1, rth, 300));
		return bars;
	}
	/// <summary>The short base day: V ~4987.3, ON high 5005, ON low 4975, open 5000 (12.7 points above V, inside the prior VA 4990-5010).</summary>
	static List<B> Short() { return Session(4980, 5005, 4975, 4995, 5000); }
	static void Set(List<B> bars, int h, int m, double hi, double lo, double c)
	{
		foreach (B b in bars) if (b.H == h && b.M == m) { b.Hi = hi; b.Lo = lo; b.C = c; b.O = c; return; }
		throw new ArgumentException("no bar " + h + ":" + m);
	}

	static void Day()
	{
		// ETH VWAP accumulation and freeze (section 3; the 09:30 bar included).
		var vw = new _Ts06EthVwap();
		Check(double.IsNaN(vw.Value) && vw.Bars == 0 && !vw.Frozen, "VWAP: empty is NaN");
		vw.Add(12, 6, 9, 100); vw.Add(15, 9, 12, 300);
		Check(Near(vw.Value, (9 * 100 + 12 * 300) / 400.0) && vw.Bars == 2, "VWAP: volume-weighted typical price");
		vw.Add(30, 30, 30, 0);
		Check(Near(vw.Value, (9 * 100 + 12 * 300 + 30) / 401.0), "VWAP: a zero-volume bar counts with volume 1");
		vw.Freeze();
		Check(!vw.Add(1000, 1000, 1000, 1e6) && Near(vw.Value, (9 * 100 + 12 * 300 + 30) / 401.0) && vw.Bars == 3, "VWAP: frozen at the open, later bars are ignored");
		vw.Reset();
		Check(double.IsNaN(vw.Value) && !vw.Frozen, "VWAP: reset each trading day");

		// The day state.
		var st = new _Ts06Day();
		Check(st.Roll(new DateTime(2024, 6, 3)) && !st.Roll(new DateTime(2024, 6, 3)), "day: Roll is true only on a new trading day");
		st.Vwap.Add(10, 10, 10, 1); st.Open(-1, 12, 8); st.Lock(9, 12, 10); st.Arm();
		Check(st.Opened && st.Vwap.Frozen && Near(st.V, 10) && st.Side == -1 && Near(st.OnHigh, 12) && Near(st.OnLow, 8) && st.Used && st.Pending && st.Locked, "day: Open freezes V, records the extremes and the side; Arm uses the attempt");
		st.Cancel();
		Check(!st.Pending && st.Used, "day: a cancel keeps the attempt used");
		Check(st.Roll(new DateTime(2024, 6, 4)) && !st.Opened && !st.Used && !st.Pending && !st.Locked && st.Side == 0 && double.IsNaN(st.V) && st.Vwap.Bars == 0, "day: a new trading day resets everything, including the VWAP sums");
		st.Arm(); st.Filled();
		Check(!st.Pending && st.Used, "day: a fill keeps the attempt used");
		st.Roll(new DateTime(2024, 6, 5)); st.Spend();
		Check(st.Used && !st.Pending, "day: Spend uses the attempt without a resting stop");

		_Ts06Day d;
		// V from the driver includes the 09:30 bar and excludes RTH bars.
		var s0 = Short();
		Drive(s0, new Opt(), out d);
		double exp = (4980 * 50 + 4980 * 50 + (5005 + 4975 + 4980) / 3.0 * 100 + 4980 * 100 + 4995 * 200) / 500.0;
		Check(Near(d.V, exp) && d.Vwap.Bars == 5, "driver: V = VWAP of the 5 ETH bars including 09:30 (" + d.V + "), RTH bars excluded");
		Check(Near(d.OnHigh, 5005) && Near(d.OnLow, 4975), "driver: ON high / low from the ETH bars (as Session.ethHigh / ethLow)");
		var s0b = Short(); Set(s0b, 9, 30, 5006, 5004, 5005);
		Drive(s0b, new Opt(), out d);
		Check(Near(d.OnHigh, 5006) && d.Vwap.Bars == 5 && d.V > exp, "driver: the 09:30 bar moves V and the ON high (it is an ETH bar)");

		// 1. Short base day: open 5000, V ~4987.8 (inventory long by > 12), first lower high 09:35 -> sell-stop 1 tick below, fills 09:36, 10:15 time stop -> TIME at 10:16.
		var s1 = Short();
		Set(s1, 9, 34, 5003, 4999, 5002); Set(s1, 9, 35, 5002, 4998, 4998.5); Set(s1, 9, 36, 4999, 4995, 4996);
		var l1 = Drive(s1, new Opt(), out d);
		Check(Logged(l1, "open -1"), "S base: overnight inventory long, open inside value -> short side");
		Check(Find(l1, "arm ") == "arm 09:35 4997.75 5005 " + _Ts06Rules.Num(d.V), "S base: the 09:35 lower high arms the sell-stop 4997.75, stop the ON high 5005, target V (" + Find(l1, "arm ") + ")");
		Check(Logged(l1, "fill 09:36") && Logged(l1, "invalidate 10:15") && Logged(l1, "exit TIME 10:16") && !Logged(l1, "attempt-used"), "S base: fill 09:36, GxInvalidate on the 10:15 bar, GX exit 10:16 labelled TIME");

		// 2. A lower high at 09:34 is before the window; 09:35 is the first signal bar.
		var s2 = Short();
		Set(s2, 9, 33, 5004, 5001, 5002); Set(s2, 9, 34, 5003, 5000, 5001);
		var l2 = Drive(s2, new Opt(), out d);
		Check(!Logged(l2, "arm 09:34") && Logged(l2, "arm 09:35"), "window: the 09:34 lower high is ignored; the flat 09:35 bar (High 5001 < 5003) is the first signal");

		// 3. A stop re-sent on 09:45 fills on 09:46 (Rev 1.1 I7).
		var s3 = Short();
		Set(s3, 9, 43, 5003, 5000.5, 5001); Set(s3, 9, 44, 5002, 5000, 5000.5); Set(s3, 9, 45, 5002, 5000.5, 5001); Set(s3, 9, 46, 5000.5, 4997, 4998);
		var l3 = Drive(s3, new Opt(), out d);
		Check(Logged(l3, "arm 09:44 4999.75") && Logged(l3, "send 09:45") && Logged(l3, "fill 09:46") && !Logged(l3, "expired"), "pending: armed 09:44, re-sent on 09:45, fills on 09:46 (no expiry)");

		// 4. Expiry: armed 09:36, never filled -> cancelled on the 09:46 bar; no send after 09:45.
		var s4 = Short();
		Set(s4, 9, 35, 5003, 5000.5, 5001); Set(s4, 9, 36, 5002, 5000.5, 5001);
		for (int m = 37; m <= 46; m++) Set(s4, 9, m, 5001.5, 5000.5, 5001);
		var l4 = Drive(s4, new Opt(), out d);
		Check(Logged(l4, "arm 09:36") && Logged(l4, "send 09:45") && Logged(l4, "expired 09:46") && !Logged(l4, "send 09:46") && !Logged(l4, "fill"), "pending: unfilled by 09:45 -> expired on the 09:46 bar, the attempt stays used");
		Check(d.Used && !d.Pending, "pending: after expiry the attempt is used");

		// 5. target-passed consumes the day; a later lower high logs attempt-used.
		var s5 = Short();
		Set(s5, 9, 34, 4990, 4986, 4987); Set(s5, 9, 35, 4989, 4985, 4986); Set(s5, 9, 36, 4988.5, 4984, 4985); Set(s5, 9, 37, 4988, 4983, 4984);
		var l5 = Drive(s5, new Opt(), out d);
		Check(Logged(l5, "target-passed 09:35") && Logged(l5, "attempt-used 09:36") && !Logged(l5, "arm"), "target-passed: V not below the planned entry uses the day; the next lower high logs attempt-used");

		// 6. bad-stop: price rallies above the whole overnight range; the ON high is below the planned short entry (OvernightExtreme only).
		var s6 = Short();
		Set(s6, 9, 34, 5012, 5009, 5011); Set(s6, 9, 35, 5011, 5008, 5009);
		var l6 = Drive(s6, new Opt(), out d);
		Check(Logged(l6, "bad-stop 09:35") && !Logged(l6, "arm"), "bad-stop: the ON high 5005 is below the planned entry 5007.75 -> skip, attempt used");
		var l6b = Drive(s6, new Opt { Atr5Mode = true }, out d);
		Check(!Logged(l6b, "bad-stop") && Logged(l6b, "arm 09:35 5007.75 5011.25"), "bad-stop: StopMode Atr5 arms the same signal (entry + 0.5 x ATR5 6 = 5010.75, widened to 14 ticks 5011.25)");

		// 7. Atr5 mode with a wide ATR5: the stop is entry + 0.5 x ATR5 (no widening).
		var l7 = Drive(s1, new Opt { Atr5Mode = true, Atr5 = 10 }, out d);
		Check(Logged(l7, "arm 09:35 4997.75 5002.75"), "Atr5: entry 4997.75 + 0.5 x 10 = 5002.75 (wider than the floor)");

		// 8. Long mirror: overnight inventory short (V above the open by > 12), first higher low arms a buy-stop 1 tick above.
		var s8 = Session(5020, 5025, 4995, 5005, 5000);
		Set(s8, 9, 34, 5001, 4997, 4998); Set(s8, 9, 35, 5002, 4998, 5001.5); Set(s8, 9, 36, 5004, 5001, 5003.5);
		var l8 = Drive(s8, new Opt(), out d);
		Check(Logged(l8, "open 1") && Find(l8, "arm ") == "arm 09:35 5002.25 4995 " + _Ts06Rules.Num(d.V), "L mirror: higher low 09:35 -> buy-stop 5002.25, stop the ON low 4995, target V (" + Find(l8, "arm ") + ")");
		Check(Logged(l8, "fill 09:36") && Logged(l8, "exit TIME 10:16"), "L mirror: fill 09:36, 10:15 clock exit labelled TIME");

		// 9. Side: ShortOnly blocks the long mirror; LongOnly blocks the short base day.
		Check(Logged(Drive(s8, new Opt { AllowLong = false }, out d), "skip side-off") && !Logged(Drive(s8, new Opt { AllowLong = false }, out d), "arm"), "Side ShortOnly: the long setup is side-off");
		Check(Logged(Drive(s1, new Opt { AllowShort = false }, out d), "skip side-off"), "Side LongOnly: the short setup is side-off");

		// 10. Filters: an open outside value, too little inventory.
		Check(Logged(Drive(s1, new Opt { Vah = 4998, Val = 4980 }, out d), "skip open-outside-value"), "filter: the open 5000 above the prior VAH 4998 -> open-outside-value");
		Check(Logged(Drive(s1, new Opt { InvShort = 0.5 }, out d), "skip no-inventory"), "filter: 12.7 points below 0.5 x ATR20d (20) -> no-inventory");
		Check(Logged(Drive(s1, new Opt { Atr = double.NaN }, out d), "skip warmup"), "filter: ATR20d not warm -> warmup");

		// 11. A position held to the target before 10:15 never sees the time stop in the driver; one attempt per day even after an exit.
		var s11 = Short();
		Set(s11, 9, 34, 5003, 4999, 5002); Set(s11, 9, 35, 5002, 4998, 4998.5); Set(s11, 9, 36, 4999, 4995, 4996); Set(s11, 9, 40, 4996, 4993, 4994); Set(s11, 9, 41, 4995, 4992, 4993);
		var l11 = Drive(s11, new Opt(), out d);
		Check(Logged(l11, "fill 09:36") && !Logged(l11, "arm 09:4") && Regex1(l11, "arm ") == 1, "attempts: one arm per day (later lower highs while in position never re-arm)");
	}

	static int Regex1(List<string> log, string prefix) { int n = 0; foreach (string s in log) if (s.StartsWith(prefix, StringComparison.Ordinal)) n++; return n; }
}
