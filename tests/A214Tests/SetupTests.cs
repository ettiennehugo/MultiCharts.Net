using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The daily setup (spec 41 section 4 steps 1-3) driven through _A214Setup exactly as dailyClose drives it: consecutive daily closes strictly below
// the week-open AVWAP, the reclaim strictly above, the equal close reset, the lowest low of the below days, the slope and the splice test.
static partial class Program
{
	sealed class Sim
	{
		public readonly _A214Setup S = new _A214Setup();
		public readonly List<double> Closes = new List<double>();
		public int DaysBelow = 2;
		public double Atr = 40, Buffer = 0.1;
		public IList<int> ResetBars = new List<int>();
		public bool InTrade, RollDay;
		public double Structural;
		public int Bar = 0;

		// One completed trading date. Returns "signal", a skip reason, or null.
		public string Day(double close, double vwap, double low, bool noRth = false)
		{
			int firstBar = Bar; Bar += 100;
			if (noRth) return null;   // a no-RTH holiday session is not a daily close
			bool held = InTrade;
			Closes.Insert(0, close); if (Closes.Count > 21) Closes.RemoveAt(21);
			if (held) return null;
			if (RollDay) { S.Reset(); return null; }
			if (double.IsNaN(vwap)) return null;
			if (close < vwap) { S.OnBelow(low, firstBar); return null; }
			if (!(close > vwap) || !S.Ready(DaysBelow)) { S.Reset(); return null; }
			int slope = _A214Rules.Slope(Closes);
			if (slope < 0 || !(Atr > 0)) { S.Reset(); return "warmup"; }
			if (slope != 0) { S.Reset(); return "trend-down"; }
			if (_A214Rules.CrossesRoll(S.FirstBelowBar, Bar, ResetBars)) { S.Reset(); return "setup-crosses-roll"; }
			Structural = _A214Rules.StructuralStop(S.LowBelow, Buffer, Atr);
			S.Reset();
			return "signal";
		}

		public void Warm(int n, double start)
		{
			for (int i = 0; i < n; i++) { double c = start + i; Closes.Insert(0, c); if (Closes.Count > 21) Closes.RemoveAt(21); Bar += 100; }
		}
	}

	static void Setup()
	{
		// 2 closes below then a close above, rising SMA -> signal
		var a = new Sim(); a.Warm(21, 4900);
		Check(a.Day(4990, 5000, 4985) == null && a.S.Below == 1, "setup: first close below counts 1");
		Check(a.Day(4988, 5000, 4980) == null && a.S.Below == 2 && a.S.Ready(2), "setup: second close below, ready");
		Check(a.Day(5005, 5000, 4990) == "signal", "setup: 2 closes below then a close above with the SMA rising -> signal");
		Check(Near(a.Structural, 4980 - 0.1 * 40), "setup: stop = lowest low of the below days (4980) - 0.1 x ATR20d (" + a.Structural + ")");
		Check(a.S.Below == 0, "setup: the below count resets after the signal");

		// 1 close below -> no signal
		var b = new Sim(); b.Warm(21, 4900);
		b.Day(4990, 5000, 4985);
		Check(b.Day(5005, 5000, 4990) == null && b.S.Below == 0, "setup: 1 close below then a close above -> no signal");

		// DaysBelow = Three
		var c = new Sim(); c.Warm(21, 4900); c.DaysBelow = 3;
		c.Day(4990, 5000, 4985); c.Day(4988, 5000, 4980);
		Check(c.Day(5005, 5000, 4990) == null, "setup: DaysBelow Three, 2 closes below then above -> no signal");
		c.Day(4990, 5000, 4985); c.Day(4988, 5000, 4982); c.Day(4986, 5000, 4975);
		Check(c.Day(5005, 5000, 4990) == "signal" && Near(c.Structural, 4975 - 4), "setup: DaysBelow Three, 3 closes below then above -> signal, lowest low 4975");

		// more closes below keep the lowest low
		var d = new Sim(); d.Warm(21, 4900);
		d.Day(4990, 5000, 4985); d.Day(4980, 5000, 4970); d.Day(4985, 5000, 4978);
		Check(d.Day(5005, 5000, 4990) == "signal" && Near(d.Structural, 4970 - 4), "setup: a third close below keeps the setup and the lowest low");

		// close equal to the AVWAP resets
		var e = new Sim(); e.Warm(21, 4900);
		e.Day(4990, 5000, 4985); e.Day(4988, 5000, 4980);
		Check(e.Day(5000, 5000, 4990) == null && e.S.Below == 0, "setup: a close equal to the AVWAP is neither below nor a reclaim and resets the count");
		Check(e.Day(5005, 5000, 4990) == null, "setup: after the equal close the next close above is not a reclaim");
		var e2 = new Sim(); e2.Warm(21, 4900);
		e2.Day(4990, 5000, 4985); e2.Day(5000, 5000, 4980); e2.Day(4990, 5000, 4985);
		Check(e2.Day(5005, 5000, 4990) == null, "setup: an equal close breaks the consecutive below count");

		// slope down -> trend-down
		var f = new Sim(); for (int i = 0; i < 21; i++) { f.Closes.Insert(0, 5100 - i); f.Bar += 100; }
		f.Day(4990, 5000, 4985); f.Day(4988, 5000, 4980);
		Check(f.Day(5005, 5000, 4990) == "trend-down" && f.S.Below == 0, "setup: slope down -> trend-down, count reset");

		// fewer than 21 closes -> warmup
		var g = new Sim(); g.Warm(10, 4900);
		g.Day(4990, 5000, 4985); g.Day(4988, 5000, 4980);
		Check(g.Day(5005, 5000, 4990) == "warmup", "setup: fewer than 21 closes -> warmup");
		var g2 = new Sim(); g2.Warm(21, 4900); g2.Atr = double.NaN;
		g2.Day(4990, 5000, 4985); g2.Day(4988, 5000, 4980);
		Check(g2.Day(5005, 5000, 4990) == "warmup", "setup: ATR20d not ready -> warmup");

		// in a trade: ignored
		var h = new Sim(); h.Warm(21, 4900);
		h.Day(4990, 5000, 4985); h.Day(4988, 5000, 4980); h.InTrade = true;
		Check(h.Day(5005, 5000, 4990) == null, "setup: a reclaim while a trade is open is ignored");

		// roll date: no signal
		var k = new Sim(); k.Warm(21, 4900);
		k.Day(4990, 5000, 4985); k.Day(4988, 5000, 4980); k.RollDay = true;
		Check(k.Day(5005, 5000, 4990) == null && k.S.Below == 0, "setup: a completed date with a roll gives no signal");

		// holiday session not a daily close
		var m = new Sim(); m.Warm(21, 4900);
		m.Day(4990, 5000, 4985);
		Check(m.Day(5005, 5000, 4990, true) == null && m.S.Below == 1, "setup: a no-RTH holiday session is not a daily close (count unchanged)");
		m.Day(4988, 5000, 4980);
		Check(m.Day(5005, 5000, 4990) == "signal", "setup: the holiday session does not break the below count");

		// setup across a splice
		var n = new Sim(); n.Warm(21, 4900);
		n.Day(4990, 5000, 4985);
		int firstBelow = n.S.FirstBelowBar;
		n.ResetBars = new List<int> { firstBelow + 150 };
		n.Day(4988, 5000, 4980);
		Check(n.Day(5005, 5000, 4990) == "setup-crosses-roll", "setup: below days and reclaim spanning a splice -> setup-crosses-roll");
		var n2 = new Sim(); n2.Warm(21, 4900);
		n2.Day(4990, 5000, 4985);
		n2.ResetBars = new List<int> { n2.S.FirstBelowBar - 10 };
		n2.Day(4988, 5000, 4980);
		Check(n2.Day(5005, 5000, 4990) == "signal", "setup: a splice before the first below day does not block");

		// week change of the AVWAP: the latched value is compared per day
		var w = new Sim(); w.Warm(21, 4900);
		w.Day(4990, 5000, 4985); w.Day(4988, 5000, 4980);
		Check(w.Day(4995, 4990, 4980) == "signal", "setup: the reclaim is judged against that day's latched week AVWAP");
	}
}
