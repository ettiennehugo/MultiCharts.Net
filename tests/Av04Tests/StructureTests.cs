using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Av04Structure: swings, state, AV1 origin and usability, the handoff test / confirmation / AccelBars window, AV2 at the pullback low, the chain with
// AV1-first precedence, sequence-broken, rolls and warm-up (spec 47 sections 3-4, 5a, 7). Every scenario runs long and as the short mirror (prices 200 - p).
static partial class Program
{
	static readonly DateTime T0 = new DateTime(2024, 6, 3, 10, 0, 0);
	static DateTime T(int i) { return T0.AddHours(i); }
	static double M(int side, double p) { return side > 0 ? p : 200 - p; }
	static _Av04Bar B(int side, int i, double h, double l, double c, double v = 100)
	{
		return side > 0 ? new _Av04Bar(T(i), h, l, c, v) : new _Av04Bar(T(i), 200 - l, 200 - h, 200 - c, v);
	}
	static _Av04Swing Sw(int side, bool high, double px, int i) { return new _Av04Swing(side > 0 ? high : !high, M(side, px), T(i), T(i + 3)); }
	static bool Has(_Av04Structure st, string key, int side)
	{
		foreach (_Av04Event e in st.Events) if (e.Key == key && (side == 0 || e.Side == side)) return true;
		return false;
	}
	static void Step(_Av04Structure st, _Av04Bar b) { st.Events.Clear(); st.AddBar(b); st.Step(); }
	static void Flat(_Av04Structure st, int side, int from, int to) { for (int i = from; i <= to; i++) Step(st, B(side, i, 102, 98, 100)); }

	/// <summary>20 flat bars at 100 (H 102, L 98: ATR60 4), swings H105@2, L95@5 (origin), H110@8 (first HH), L97@11: state UP, AV1 from the 95 low, usable.</summary>
	static _Av04Structure Base(int side)
	{
		var st = new _Av04Structure();
		for (int i = 0; i < 20; i++) st.AddBar(B(side, i, 102, 98, 100));
		st.AddSwing(Sw(side, true, 105, 2)); st.AddSwing(Sw(side, false, 95, 5)); st.AddSwing(Sw(side, true, 110, 8)); st.AddSwing(Sw(side, false, 97, 11));
		st.Events.Clear();
		return st;
	}

	/// <summary>Base + an AV1 test at bar 20, the low at bar 21, a confirming close 111 > 110 at bar 23: AV2 anchored at bar 21.</summary>
	static _Av04Structure Handoff(int side)
	{
		var st = Base(side);
		Step(st, B(side, 20, 102, 98, 100));
		Step(st, B(side, 21, 101, 97, 99));
		Step(st, B(side, 22, 103, 99, 101));
		Step(st, B(side, 23, 112, 108, 111));
		return st;
	}

	static void Structure()
	{
		foreach (int side in new[] { 1, -1 })
		{
			string s = S(side) + " ";

			// Warm-up: fewer than 14 60-minute bars -> ATR60 NaN -> warmup, no test.
			var w = new _Av04Structure();
			for (int i = 0; i < 12; i++) w.AddBar(B(side, i, 102, 98, 100));
			w.AddSwing(Sw(side, true, 105, 2)); w.AddSwing(Sw(side, false, 95, 5)); w.AddSwing(Sw(side, true, 110, 8)); w.AddSwing(Sw(side, false, 97, 11));
			Step(w, B(side, 12, 102, 98, 100));
			Check(Has(w, "warmup", 0) && !w.For(side).Testing, s + "warmup: ATR60 NaN before 14 closed 60-minute bars, no test");

			// AV1 at the origin of the rising-lows run, usable from the first HH.
			var o = new _Av04Structure();
			for (int i = 0; i < 20; i++) o.AddBar(B(side, i, 102, 98, 100));
			o.AddSwing(Sw(side, true, 105, 2)); o.AddSwing(Sw(side, false, 95, 5));
			_Av04Side od = o.For(side);
			Check(od.Av1Has && od.Av1Anchor == T(5) && !od.Av1Usable && Near(od.Av1.Value, M(side, 100)), s + "AV1 anchored at the origin swing low's extreme bar, not usable before the first HH");
			o.AddSwing(Sw(side, false, 97, 11));
			Check(od.Av1Anchor == T(5) && !od.Av1Usable, s + "a higher low keeps the origin; still not usable");
			o.AddSwing(Sw(side, true, 105, 14));
			Check(!od.Av1Usable, s + "a swing high equal to the high before the origin is not the first HH");
			o.AddSwing(Sw(side, true, 110, 15));
			Check(od.Av1Usable && od.Av1Anchor == T(5) && Has(o, "av1", side), s + "the first swing high strictly above the high before the origin makes AV1 usable");
			o.Events.Clear();
			o.AddSwing(Sw(side, false, 97, 17));
			Check(Has(o, "sequence-broken", side) && od.Av1Has && od.Av1Anchor == T(17) && !od.Av1Usable, s + "a swing low equal to the previous low ends the sequence: AV1 dropped, the new low is the next origin");

			// State.
			var b = Base(side);
			_Av04Side d = b.For(side);
			Check(b.State == side && d.Av1Usable && d.Av1Anchor == T(5), s + "base: state " + (side > 0 ? "UP" : "DOWN") + ", AV1 usable at the origin");

			// Handoff: test at bar 20 (bar 1), lowest low at bar 21, confirm at bar 23 (bar 4).
			Step(b, B(side, 20, 102, 98, 100));
			Check(d.Testing && d.TestKind == 1 && d.TestBarNo == 1 && Near(d.TestPrior, M(side, 110)) && Has(b, "test", side), s + "AV1 test: low within 0.25 x ATR60 of AV1, prior swing high as of the test bar");
			Step(b, B(side, 21, 101, 97, 99));
			Step(b, B(side, 22, 103, 99, 101));
			Check(d.Testing && d.TestBarNo == 3 && d.TestExtremeTime == T(21) && !d.Av2Has, s + "the test tracks the lowest low; no confirmation yet");
			Step(b, B(side, 23, 112, 108, 111));
			Check(!d.Testing && d.Av2Has && d.Av2Anchor == T(21) && d.Av1Anchor == T(5) && d.SetupLive && Has(b, "handoff", side), s + "confirming close strictly above the prior swing high: AV2 at the lowest low between test and confirmation, AV1 kept");
			Check(d.Av2Values.Count == 3 && Near(d.Av2.Value, M(side, (99 + 101 + (112 + 108 + 111) / 3.0) / 3.0)), s + "AV2 back-filled from the pullback low through the confirming bar (3 values)");
			Check(Has(b, "av2-young", side) && !d.FilterOk, s + "filter: fewer than 7 AV2 values -> av2-young (wait)");

			// Tie on the lowest low takes the later bar.
			var tie = Base(side);
			Step(tie, B(side, 20, 102, 97, 100)); Step(tie, B(side, 21, 101, 97, 99)); Step(tie, B(side, 22, 112, 108, 111));
			Check(tie.For(side).Av2Has && tie.For(side).Av2Anchor == T(21), s + "AV2 anchor: a tie on the lowest low takes the later bar");

			// A confirming close equal to the prior swing high does not confirm.
			var eq = Base(side);
			Step(eq, B(side, 20, 102, 98, 100)); Step(eq, B(side, 21, 111, 107, 110));
			Check(eq.For(side).Testing && !eq.For(side).Av2Has, s + "a 60-minute close equal to the prior swing high does not confirm");
			// The test bar itself can confirm (it is bar 1).
			var self = Base(side);
			Step(self, B(side, 20, 112, 98, 111));
			Check(self.For(side).Av2Has && self.For(side).Av2Anchor == T(20), s + "the test bar is bar 1: its own close above the prior high confirms");

			// AccelBars: confirmation on bar 10 counts; with none by bar 10 the test lapses (bar 11 is outside).
			var c10 = Base(side);
			Step(c10, B(side, 20, 102, 98, 100)); Flat(c10, side, 21, 28);
			Check(c10.For(side).Testing && c10.For(side).TestBarNo == 9, s + "AccelBars: still testing after bar 9");
			Step(c10, B(side, 29, 112, 108, 111));
			Check(c10.For(side).Av2Has, s + "AccelBars: a confirming close on bar 10 counts");
			var c11 = Base(side);
			Step(c11, B(side, 20, 102, 98, 100)); Flat(c11, side, 21, 28);
			Step(c11, B(side, 29, 102, 98, 100));
			Check(!c11.For(side).Testing && Has(c11, "no-acceleration", side), s + "AccelBars: no confirmation by the close of bar 10 -> the test lapses (no-acceleration)");
			Step(c11, B(side, 30, 112, 108, 111));
			Check(!c11.For(side).Av2Has, s + "AccelBars: a confirming close on bar 11 does not confirm the lapsed test");

			// Chain: an AV2 test (AV1 + 0.25 x ATR60 < low <= AV2 + 0.25 x ATR60) rolls AV2 -> AV1.
			var ch = Handoff(side);
			_Av04Side cd = ch.For(side);
			var tradeAv = new _Av04Avwap(); tradeAv.CopyFrom(cd.Av2);   // the AV2 a trade would be entered on
			Step(ch, B(side, 24, 112, 103, 111));
			tradeAv.Add(ch.Ring[ch.Ring.Count - 1].H, ch.Ring[ch.Ring.Count - 1].L, ch.Ring[ch.Ring.Count - 1].C, ch.Ring[ch.Ring.Count - 1].V);
			Check(cd.Av1Anchor == T(21) && cd.Av2Anchor == T(24) && cd.Av1Usable && cd.SetupLive && Has(ch, "handoff", side), s + "chain: a test of AV2 confirmed makes the old AV2 the new AV1 and anchors a new AV2 (fresh setup)");
			Check(Near(tradeAv.Value, cd.Av1.Value) && !Near(tradeAv.Value, cd.Av2.Value), s + "runner: the trade keeps the AV2 it was entered on (now AV1), not the newer AV2");

			// Overlap with AV2 beyond AV1: a bar meeting the AV1 test (and the AV2 test) is an AV1 test: AV1 kept, AV2 replaced.
			var dp = Handoff(side);
			_Av04Side dd = dp.For(side);
			Check(side > 0 ? dd.Av2.Value > dd.Av1.Value : dd.Av2.Value < dd.Av1.Value, s + "overlap setup: AV2 beyond AV1");
			Step(dp, B(side, 24, 112, 100, 111));
			Check(dd.Av1Anchor == T(5) && dd.Av2Anchor == T(24), s + "overlap: low <= AV1 + 0.25 x ATR60 is an AV1 test: AV1 kept, AV2 replaced");

			// A pending AV2 test whose window reaches the AV1 zone becomes an AV1 test.
			var up = Handoff(side);
			_Av04Side ud = up.For(side);
			Step(up, B(side, 24, 106, 103, 105));
			Check(ud.Testing && ud.TestKind == 2, s + "pending AV2 test");
			Step(up, B(side, 25, 106, 100, 104));
			Check(ud.Testing && ud.TestKind == 1, s + "a later window bar inside the AV1 zone makes it an AV1 test (precedence)");
			Step(up, B(side, 26, 112, 108, 111));
			Check(ud.Av1Anchor == T(5) && ud.Av2Anchor == T(25), s + "the upgraded test keeps AV1 and anchors AV2 at the window's lowest low");

			// Sequence broken while AV2 exists: AV1, AV2 and the handoff are dropped.
			var sb = Handoff(side);
			sb.Events.Clear();
			sb.AddSwing(Sw(side, false, 96, 22));
			Check(Has(sb, "sequence-broken", side) && !sb.For(side).Av2Has && !sb.For(side).SetupLive && sb.For(side).Av1Anchor == T(22) && !sb.For(side).Av1Usable, s + "a lower swing low drops AV1 / AV2 / the handoff; the new low is the next origin");

			// No test while the state is not UP (DOWN for the short).
			var ns = Base(side);
			ns.AddSwing(Sw(side, true, 109, 14));   // a lower high: state none
			Step(ns, B(side, 20, 102, 98, 100));
			Check(ns.State == 0 && !ns.For(side).Testing, s + "no test without state " + (side > 0 ? "UP" : "DOWN"));

			// Roll: the structure is dropped; pivots older than the splice are ignored; the ring and ATR60 are kept.
			var rl = Handoff(side);
			double atrBefore = rl.Atr.Value; int ringBefore = rl.Ring.Count;
			rl.Roll(T(23));
			Check(!rl.HasStructure && !rl.For(side).Av1Has && !rl.For(side).Av2Has && rl.Highs.Count == 0 && rl.Lows.Count == 0, s + "roll drops the swing lists, AV1, AV2 and the handoff");
			Check(Near(rl.Atr.Value, atrBefore) && rl.Ring.Count == ringBefore, s + "roll keeps the 60-minute ring and ATR60");
			rl.AddSwing(Sw(side, false, 95, 5));
			Check(rl.Lows.Count == 0 && rl.Highs.Count == 0, s + "a pivot whose extreme is before the roll splice is ignored");

			// An anchor no longer in the ring is ignored with a Warning.
			var ring = new _Av04Structure();
			for (int i = 10; i < 30; i++) ring.AddBar(B(side, i, 102, 98, 100));
			ring.AddSwing(Sw(side, false, 95, 5));
			Check(Has(ring, "anchor-outside-ring", side) && !ring.For(side).Av1Has, s + "an AV1 origin outside the kept 60-minute bars is ignored (Warning)");
		}
		Check(_Av04Rules.RingKeep >= 1500, "the 60-minute ring keeps at least 1,500 bars");
	}
}
