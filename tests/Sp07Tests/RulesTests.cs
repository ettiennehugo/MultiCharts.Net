using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Pure _Sp07Rules and _Sp07Buckets checks (spec 40 sections 2, 3, 4, 5, 5a, 8).
static partial class Program
{
	static DateTime T(int d, int hh, int mm) { return new DateTime(2024, 6, d, hh, mm, 0); }

	static void Rules()
	{
		// Level check.
		Check(_Sp07Rules.LevelCheck(false, Vah, Val, false) == "warmup", "level: no prior profile -> warmup");
		Check(_Sp07Rules.LevelCheck(true, 5000, 5000, false) == "warmup" && _Sp07Rules.LevelCheck(true, 4999, 5000, false) == "warmup", "level: VAH not above VAL -> warmup");
		Check(_Sp07Rules.LevelCheck(true, double.NaN, Val, false) == "warmup", "level: NaN VAH -> warmup");
		Check(_Sp07Rules.LevelCheck(true, Vah, Val, true) == "prior-crosses-roll", "level: prior profile across a splice -> prior-crosses-roll");
		Check(_Sp07Rules.LevelCheck(true, Vah, Val, false) == null, "level: usable prior profile");

		// delta = max(2 ticks, 0.10 x ATR5).
		Check(Near(_Sp07Rules.Delta(2, Tick, 0.10, 4.0), 0.5), "delta: 2 ticks when 0.10 x ATR5 is smaller");
		Check(Near(_Sp07Rules.Delta(2, Tick, 0.10, 20.0), 2.0), "delta: 0.10 x ATR5 when larger");
		Check(double.IsNaN(_Sp07Rules.Delta(2, Tick, 0.10, double.NaN)), "delta: NaN while ATR5 is NaN");

		// ATR5 from 24-hour 5-minute bars with the I14 gap rule.
		var t = new List<DateTime>(); var h = new List<double>(); var l = new List<double>(); var c = new List<double>();
		for (int k = 0; k <= 14; k++) { t.Add(T(3, 10, 0).AddMinutes(-5 * k)); h.Add(100 + 2); l.Add(100); c.Add(101); }
		Check(Near(_Sp07Rules.MeanTrueRange(t, h, l, c, 14), 2.0), "ATR5: simple mean of 14 contiguous true ranges = 2");
		h[0] = 110;   // TR = max(110, 101) - min(100, 101) = 10
		Check(Near(_Sp07Rules.MeanTrueRange(t, h, l, c, 14), (10 + 13 * 2) / 14.0), "ATR5: a wider newest bar raises the mean");
		c[1] = 90;    // previous close 90: TR = 110 - 90 = 20
		Check(Near(_Sp07Rules.MeanTrueRange(t, h, l, c, 14), (20 + 13 * 2) / 14.0), "ATR5: true range uses the previous close");
		t[1] = t[1].AddMinutes(-60);   // gap (halt): high - low of the bar = 10
		Check(Near(_Sp07Rules.MeanTrueRange(t, h, l, c, 14), (10 + 13 * 2) / 14.0), "ATR5: I14 gap rule uses high - low when bars are not 5 minutes apart");
		Check(!_Sp07Rules.Contiguous(T(3, 10, 0), T(3, 9, 50)) && _Sp07Rules.Contiguous(T(3, 10, 0), T(3, 9, 55)), "ATR5: contiguity is exactly 5 minutes");
		t.RemoveAt(0); h.RemoveAt(0); l.RemoveAt(0); c.RemoveAt(0);
		Check(double.IsNaN(_Sp07Rules.MeanTrueRange(t, h, l, c, 14)), "ATR5: NaN in warm-up (fewer than 15 bars)");

		// Buckets.
		Check(_Sp07Rules.BucketEnd(T(3, 9, 31)) == T(3, 9, 35) && _Sp07Rules.BucketEnd(T(3, 9, 35)) == T(3, 9, 35) && _Sp07Rules.BucketEnd(T(3, 18, 0)) == T(3, 18, 0), "bucket: ET clock bucket end");
		var b = new _Sp07Buckets();
		DateTime end; double bh, bl, bc;
		Check(!b.Add(T(3, 9, 31), 5, 4, 4.5, out end, out bh, out bl, out bc), "bucket: 09:31 does not complete");
		b.Add(T(3, 9, 32), 6, 3, 5, out end, out bh, out bl, out bc);
		b.Add(T(3, 9, 33), 5.5, 4, 5, out end, out bh, out bl, out bc);
		b.Add(T(3, 9, 34), 5, 4, 5, out end, out bh, out bl, out bc);
		Check(b.Add(T(3, 9, 35), 5, 4.5, 4.75, out end, out bh, out bl, out bc) && end == T(3, 9, 35) && Near(bh, 6) && Near(bl, 3) && Near(bc, 4.75), "bucket: completes on the 09:35 bar with high / low / close");
		Check(!b.Add(T(3, 9, 36), 7, 6, 6.5, out end, out bh, out bl, out bc), "bucket: next bucket starts");
		Check(!b.Add(T(3, 9, 41), 8, 7, 7.5, out end, out bh, out bl, out bc), "bucket: a bucket whose ending bar (09:40) is missing does not complete");
		Check(b.Add(T(3, 9, 45), 9, 8, 8.5, out end, out bh, out bl, out bc) && Near(bh, 9) && Near(bl, 7), "bucket: the incomplete bucket is dropped when the next bucket starts");

		// RTH built bars: start >= 09:30 and close <= RTH value end.
		TimeSpan end16 = new TimeSpan(16, 0, 0);
		Check(!_Sp07Rules.RthFive(T(3, 9, 30), end16, false), "RTH: the bar closing 09:30 starts before 09:30");
		Check(_Sp07Rules.RthFive(T(3, 9, 35), end16, false) && _Sp07Rules.RthFive(T(3, 16, 0), end16, false), "RTH: 09:35 and 16:00 bars count");
		Check(!_Sp07Rules.RthFive(T(3, 16, 5), end16, false), "RTH: 16:05 does not count");
		Check(_Sp07Rules.RthFive(T(3, 13, 0), new TimeSpan(13, 0, 0), false) && !_Sp07Rules.RthFive(T(3, 13, 5), new TimeSpan(13, 0, 0), false), "RTH: early close 13:00 ends the RTH bars");
		Check(!_Sp07Rules.RthFive(T(3, 11, 0), end16, true), "RTH: a no-RTH date has no RTH bars");
		Check(!_Sp07Rules.AfterRthOpen(new TimeSpan(9, 30, 0)) && _Sp07Rules.AfterRthOpen(new TimeSpan(9, 31, 0)), "level bar: first Data1 close strictly after 09:30");
		Check(_Sp07Rules.OpeningBlock(new TimeSpan(9, 44, 0)) && !_Sp07Rules.OpeningBlock(new TimeSpan(9, 45, 0)), "gate: before 09:45 ET");

		foreach (int side in new[] { +1, -1 })
		{
			double d = 0.5;
			// Poke equality counts.
			Check(side > 0 ? _Sp07Rules.PokeHit(side, Vah + d, 0, Vah, Val, d) : _Sp07Rules.PokeHit(side, 0, Val - d, Vah, Val, d), S(side) + " poke: extreme equal to edge +/- delta counts");
			Check(!(side > 0 ? _Sp07Rules.PokeHit(side, Vah + d - Tick, 0, Vah, Val, d) : _Sp07Rules.PokeHit(side, 0, Val - d + Tick, Vah, Val, d)), S(side) + " poke: one tick short is no poke");
			Check(!_Sp07Rules.PokeHit(side, 9999, 0, Vah, Val, double.NaN), S(side) + " poke: none while delta is NaN");
			Check(_Sp07Rules.BeyondClose(side, side > 0 ? Vah + Tick : Val - Tick, Vah, Val) && !_Sp07Rules.BeyondClose(side, side > 0 ? Vah : Val, Vah, Val), S(side) + " close on the edge is not beyond");
			Check(_Sp07Rules.InsideClose(side, side > 0 ? Vah - Tick : Val + Tick, Vah, Val) && !_Sp07Rules.InsideClose(side, side > 0 ? Vah : Val, Vah, Val), S(side) + " close on the edge is not inside");
			Check(_Sp07Rules.StrictlyInside(5005, Val, Vah) && !_Sp07Rules.StrictlyInside(Val, Val, Vah) && !_Sp07Rules.StrictlyInside(Vah, Val, Vah), S(side) + " awaitInside clears only on val < c < vah");
			double edge = side > 0 ? Vah : Val;
			Check(_Sp07Rules.RebreakClose(side, edge + side * d + side * Tick, edge, d) && !_Sp07Rules.RebreakClose(side, edge + side * d, edge, d), S(side) + " re-break close strictly beyond edge + delta; equality resets");
			// HL / LH.
			if (side > 0)
			{
				Check(_Sp07Rules.HlBar(side, true, 5011, 5013, 5010.5, 5014, Vah), "L HL: low above previous low and above VAH");
				Check(!_Sp07Rules.HlBar(side, true, 5010, 5013, 5009, 5014, Vah), "L HL: low at or below VAH is not an HL");
				Check(!_Sp07Rules.HlBar(side, true, 5011, 5013, 5011, 5014, Vah), "L HL: low equal to previous low is not an HL");
				Check(!_Sp07Rules.HlBar(side, false, 5011, 5013, double.NaN, double.NaN, Vah), "L HL: no previous RTH bar");
				Check(_Sp07Rules.HlBroken(side, 5010.75, 5012, 5011, 5013) && !_Sp07Rules.HlBroken(side, 5011, 5012, 5011, 5013), "L hl-broken: low strictly below the HL low");
				Check(_Sp07Rules.BackInside(side, Vah - Tick, Vah) && !_Sp07Rules.BackInside(side, Vah, Vah), "L back-inside: close strictly below VAH");
				Check(Near(_Sp07Rules.Trigger(side, 5013, 5011, Tick), 5013.25), "L trigger: HL high + 1 tick");
				Check(_Sp07Rules.TriggerPassed(side, 5013.25, 5013.25) && !_Sp07Rules.TriggerPassed(side, 5013, 5013.25), "L trigger-passed at close >= trigger");
				Check(Near(_Sp07Rules.StructuralStop(side, 5006, Tick), 5005.75), "L stop: failure low - 1 tick");
				Check(Near(_Sp07Rules.Widen(side, 5013.25, 5005.75, 3.5), 5005.75) && Near(_Sp07Rules.Widen(side, 5013.25, 5012, 3.5), 5009.75), "L floor widening only when shorter");
				Check(_Sp07Rules.StopOk(side, 5013.25, 5013, Tick) && !_Sp07Rules.StopOk(side, 5013.25, 5013.25, Tick), "L stop-beyond-entry");
				Check(Near(_Sp07Rules.Target(side, 5013.25, 1.0, 10), 5023.25), "L target: trigger + 1.0 W");
			}
			else
			{
				Check(_Sp07Rules.HlBar(side, true, 4996, 4999, 4995, 4999.5, Val), "S LH: high below previous high and below VAL");
				Check(!_Sp07Rules.HlBar(side, true, 4996, 5000, 4995, 5001, Val), "S LH: high at or above VAL is not an LH");
				Check(!_Sp07Rules.HlBar(side, true, 4996, 4999, 4995, 4999, Val), "S LH: high equal to previous high is not an LH");
				Check(_Sp07Rules.HlBroken(side, 4996, 4999.25, 4996, 4999) && !_Sp07Rules.HlBroken(side, 4996, 4999, 4996, 4999), "S hl-broken: high strictly above the LH high");
				Check(_Sp07Rules.BackInside(side, Val + Tick, Val) && !_Sp07Rules.BackInside(side, Val, Val), "S back-inside: close strictly above VAL");
				Check(Near(_Sp07Rules.Trigger(side, 4999, 4996, Tick), 4995.75), "S trigger: LH low - 1 tick");
				Check(_Sp07Rules.TriggerPassed(side, 4995.75, 4995.75) && !_Sp07Rules.TriggerPassed(side, 4996, 4995.75), "S trigger-passed at close <= trigger");
				Check(Near(_Sp07Rules.StructuralStop(side, 5004, Tick), 5004.25), "S stop: failure high + 1 tick");
				Check(Near(_Sp07Rules.Widen(side, 4995.75, 5004.25, 3.5), 5004.25) && Near(_Sp07Rules.Widen(side, 4995.75, 4997, 3.5), 4999.25), "S floor widening only when shorter");
				Check(Near(_Sp07Rules.Target(side, 4995.75, 1.0, 10), 4985.75), "S target: trigger - 1.0 W");
			}
			Check(_Sp07Rules.TargetOk(side, 100, 100 + side * Tick, Tick) && !_Sp07Rules.TargetOk(side, 100, 100, Tick), S(side) + " no-target when not 1 tick beyond");
			Check(_Sp07Rules.SideOff(side, side < 0, side > 0) && !_Sp07Rules.SideOff(side, true, true), S(side) + " side-off");
		}
		Check(_Sp07Rules.WindowExtra(true) == 1 && _Sp07Rules.WindowExtra(false) == 0, "window: TwoSessions adds one RTH session");
		Check(_Sp07Rules.SameBarFillExit(true, false, 0) && !_Sp07Rules.SameBarFillExit(true, true, 0) && !_Sp07Rules.SameBarFillExit(true, false, 1) && !_Sp07Rules.SameBarFillExit(false, false, 0), "B2: same-bar fill and exit = flat, armed, !GxArmed");

		// Input validation (G13).
		Check(_Sp07Rules.InputProblems(2, 2, 0.10, 0.10, 1.0, 1.0, 0, 25).Count == 0, "inputs: defaults valid");
		Check(_Sp07Rules.InputProblems(-1, 2, 0.10, 0.10, 1.0, 1.0, 0, 25)[0].StartsWith("DeltaMinTicksLong", StringComparison.Ordinal), "inputs: negative DeltaMinTicksLong named");
		Check(_Sp07Rules.InputProblems(2, -1, 0.10, 0.10, 1.0, 1.0, 0, 25).Count == 1, "inputs: negative DeltaMinTicksShort");
		Check(_Sp07Rules.InputProblems(2, 2, -0.1, 0.10, 1.0, 1.0, 0, 25).Count == 1 && _Sp07Rules.InputProblems(2, 2, 0.1, double.NaN, 1.0, 1.0, 0, 25).Count == 1, "inputs: negative / NaN DeltaAtr");
		Check(_Sp07Rules.InputProblems(2, 2, 0.10, 0.10, 0, 1.0, 0, 25)[0].StartsWith("TargetWidthLong", StringComparison.Ordinal) && _Sp07Rules.InputProblems(2, 2, 0.10, 0.10, 1.0, -1, 0, 25).Count == 1, "inputs: TargetWidth <= 0");
		Check(_Sp07Rules.InputProblems(2, 2, 0.10, 0.10, 1.0, 1.0, 0, -1)[0].StartsWith("NoEntryMinutesBeforeFlat", StringComparison.Ordinal), "inputs: negative cut-off");
		Check(_Sp07Rules.InputProblems(2, 2, 0.10, 0.10, 1.0, 1.0, 121, 25).Count == 1, "inputs: NewsExitMinutes above 120");
		Check(_Sp07Rules.Clock(new TimeSpan(9, 5, 0)) == "09:05", "time(): HH:mm");
	}
}
