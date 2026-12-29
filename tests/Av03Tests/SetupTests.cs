using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The _Av03Setup 60-minute state (spec 46 section 3, section 4 steps 1-3, section 7 rolls) on synthetic closed 60-minute bars. Every bar has
// a 10-point true range, so ATR14(60m) = 10 and delta60 = max(2 ticks, 0.10 x 10) = 1.0. The swing-low anchor bar (tp 5005, v 100) comes
// before the swing-high anchor bar (tp 5010, v 100) and later bars carry no volume, so AVWAP_L = 5007.5 and AVWAP_H = 5010 (spread 2.5).
static partial class Program
{
	static readonly DateTime SetupT0 = new DateTime(2024, 6, 3, 1, 0, 0);
	static int s_h;
	static DateTime NextT() { return SetupT0.AddHours(s_h++); }
	static DateTime LastT() { return SetupT0.AddHours(s_h - 1); }

	static void Feed(_Av03Setup st, double h, double l, double c, double v = 0, double pinchAtr = 0.5, int pinchBars = 5, double daS = 0.10)
	{
		st.AddBar(NextT(), h, l, c, v);
		st.Fold();
		st.Step(pinchAtr, pinchBars, 2, 0.10, 2, daS, Tick);
	}

	static void PinchBar(_Av03Setup st, double pinchAtr = 0.5) { Feed(st, 5013.75, 5003.75, 5008.75, 0, pinchAtr); }
	static void Close(_Av03Setup st, double c) { Feed(st, 5013.75, 5003.75, c); }

	static bool Has(_Av03Setup st, string key) { foreach (_Av03Event e in st.Events) if (e.Key == key) return true; return false; }

	/// <summary>14 bars (ATR14 = 10) with both anchors adopted at the last bar; Events cleared. confirmLagHours delays the swing-high confirmation.</summary>
	static _Av03Setup Pinched(int confirmLagHours = 0)
	{
		var st = new _Av03Setup();
		s_h = 0;
		DateTime tLow = NextT(); st.AddBar(tLow, 5010, 5000, 5005, 100); st.Step(0.5, 5, 2, 0.10, 2, 0.10, Tick);
		DateTime tHigh = NextT(); st.AddBar(tHigh, 5015, 5005, 5010, 100); st.Step(0.5, 5, 2, 0.10, 2, 0.10, Tick);
		for (int i = 0; i < 12; i++) PinchBar(st);
		Check(Has(st, "warmup"), "warmup: no confirmed anchors yet -> warmup");
		Check(st.NewAnchor(false, tLow, LastT(), LastT()) == 1 && st.NewAnchor(true, tHigh, LastT().AddHours(confirmLagHours), LastT()) == 1, "anchors adopted from the ring");
		st.Fold();
		st.Events.Clear();
		return st;
	}

	static void Setup()
	{
		// AVWAPs back-filled from the extreme bar; v = 0 adds nothing
		var st = Pinched();
		Check(Near(st.Atr, 10), "ATR14(60m) = 10 after 14 bars of 10-point true ranges (" + st.Atr + ")");
		Check(Near(st.Low.Av.Value, 5007.5) && st.Low.Av.Bars == 14, "AVWAP_L back-filled from the swing-low extreme bar over 14 ring bars (5007.5)");
		Check(Near(st.High.Av.Value, 5010) && st.High.Av.Bars == 13, "AVWAP_H back-filled from the swing-high extreme bar (5010)");
		PinchBar(st);
		Check(Near(st.Low.Av.Value, 5007.5) && st.Low.Av.Bars == 15, "AVWAP: a later bar with v = 0 adds nothing to the AVWAP");
		Check(st.NewAnchor(true, SetupT0.AddHours(-5), LastT(), LastT()) == 0, "extreme bar not in the ring -> anchor ignored (the host logs a Warning)");

		// usable only from confirmTime
		st = Pinched(2);
		PinchBar(st);
		Check(Has(st, "warmup") && st.RunBars == 0, "usable from confirmTime: a bar before the swing's confirmation is not evaluated (warmup)");
		st.Events.Clear(); PinchBar(st);
		Check(st.RunBars == 1 && !Has(st, "warmup"), "usable from confirmTime: the bar at the confirmation time counts");

		// run of 4 does not qualify; 5 does
		st = Pinched();
		for (int i = 0; i < 4; i++) PinchBar(st);
		Check(st.RunBars == 4 && !Has(st, "pinch"), "pinch: a run of 4 does not qualify");
		Feed(st, 5018.75, 5010.25, 5012);
		Check(st.B1Side == 0 && !Has(st, "break1") && st.RunBars == 0, "pinch: a bar wholly above the band after a run of 4 is not break 1 (the run ends)");
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		Check(st.RunBars == 5 && Has(st, "pinch"), "pinch: a run of 5 qualifies (PINCH event)");

		// pinch-period range = run high - run low
		st = Pinched();
		Feed(st, 5014, 5004, 5008.75); Feed(st, 5013, 5003, 5008.75); PinchBar(st); PinchBar(st); PinchBar(st);
		Check(st.RunBars == 5 && Near(st.RunHigh - st.RunLow, 11), "pinch-period range = highest high 5014 - lowest low 5003 = 11");
		Close(st, 5012); Close(st, 5012);
		Check(st.Signal != null && Near(st.Signal.Range, 11), "signal carries the pinch-period range 11");

		// spread equal to PinchAtr x ATR14 qualifies
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st, 0.25);
		Check(st.RunBars == 5 && Has(st, "pinch"), "pinch: spread 2.5 equal to 0.25 x ATR14 10 qualifies");
		st = Pinched();
		PinchBar(st, 0.24);
		Check(st.RunBars == 0, "pinch: spread 2.5 > 0.24 x ATR14 10 is not a pinch bar");

		// overlap (Ettienne 2026-12-28, option A): the bar's range must touch the band 5007.5-5010; the close may sit outside it
		st = Pinched();
		PinchBar(st); Close(st, 5012);
		Check(st.RunBars == 2, "pinch: a close above the band (5012) still counts when the range overlaps it (low 5003.75)");
		Feed(st, 5018.75, 5010, 5012);
		Check(st.RunBars == 3, "pinch overlap boundary: low equal to the upper AVWAP (5010) overlaps");
		Feed(st, 5018.75, 5010.25, 5012);
		Check(st.RunBars == 0, "pinch overlap boundary: low one tick above the upper AVWAP (5010.25) ends the run");
		st = Pinched();
		PinchBar(st); Feed(st, 5007.5, 4998.75, 5005);
		Check(st.RunBars == 2, "pinch overlap boundary: high equal to the lower AVWAP (5007.5) overlaps");
		Feed(st, 5007.25, 4998.75, 5005);
		Check(st.RunBars == 0, "pinch overlap boundary: high one tick below the lower AVWAP (5007.25) ends the run");

		// new anchor resets the run
		st = Pinched();
		PinchBar(st); PinchBar(st); PinchBar(st);
		DateTime ringBar = LastT();
		Check(st.NewAnchor(true, ringBar, ringBar, ringBar) == 1 && st.RunBars == 0, "a new anchor resets the pinch run");

		// long: break 1 right after the run, break 2 the next bar
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		st.Events.Clear(); Close(st, 5012);
		Check(st.B1Side == 1 && Has(st, "break1") && st.Signal == null && st.RunBars == 0, "L break 1: the bar right after a qualified run closes 5012 > upper 5010 + delta60 1.0 (break first: its range still overlaps the band)");
		st.Events.Clear(); Close(st, 5012);
		Check(st.Signal != null && st.Signal.Side == 1 && Has(st, "break2") && Near(st.Signal.Upper, 5010) && Near(st.Signal.Lower, 5007.5) && Near(st.Signal.Delta, 1.0) && Near(st.Signal.Range, 10) && st.Signal.RunBars == 5,
			"L break 2: the next 60-minute close also beyond -> signal (upper 5010, lower 5007.5, delta60 1.0, range 10)");
		st.Events.Clear(); Close(st, 5012);
		Check(st.Signal == null && st.B1Side == 0 && !Has(st, "break1"), "one attempt per qualified run: a further close beyond is not a new break 1");

		// close equal to upper + delta60 is not a break
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		st.Events.Clear(); Feed(st, 5018.75, 5010.25, 5011);
		Check(st.B1Side == 0 && Has(st, "no-break") && st.RunBars == 0, "L: close equal to upper + delta60 (5011) is not a break (no-break, the run ends)");
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		st.Events.Clear(); Close(st, 5011);
		Check(st.B1Side == 0 && !Has(st, "no-break") && st.RunBars == 6, "after a qualified run, a non-break bar that overlaps the band is a pinch bar: the run extends to 6");
		st.Events.Clear(); Close(st, 5012);
		Check(st.B1Side == 1 && Has(st, "break1"), "the bar after an extended run (6) can still be break 1");

		// break 1 must be the bar right after the run
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		st.Events.Clear(); Feed(st, 5018.75, 5010.25, 5010.5);
		Check(Has(st, "no-break") && st.B1Side == 0, "a bar after the run that is neither a pinch bar nor a break ends the run (no-break)");
		st.Events.Clear(); Close(st, 5012);
		Check(st.B1Side == 0 && !Has(st, "break1"), "break 1 must be the bar right after the run: a later close beyond is not break 1");

		// failed break 2
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		Close(st, 5012); st.Events.Clear();
		PinchBar(st);
		Check(st.Signal == null && Has(st, "no-follow-through") && st.RunBars == 1, "failed break 2 -> no-follow-through; break 2's bar starts a new run when it is a pinch bar");
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		Close(st, 5012); st.Events.Clear();
		Feed(st, 5018.75, 5010.25, 5010.5);
		Check(st.Signal == null && Has(st, "no-follow-through") && st.RunBars == 0 && st.B1Side == 0, "failed break 2 (not a pinch bar) -> no-follow-through, a new qualified run is needed");
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		Close(st, 5012); st.Events.Clear(); Close(st, 5011);
		Check(st.Signal == null && Has(st, "no-follow-through"), "break 2 must also be strictly beyond: close equal to upper + delta60 fails");

		// short mirror
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		st.Events.Clear(); Close(st, 5006);
		Check(st.B1Side == -1 && Has(st, "break1"), "S break 1: close 5006 < lower 5007.5 - delta60 1.0");
		Close(st, 5006);
		Check(st.Signal != null && st.Signal.Side == -1 && Near(st.Signal.Lower, 5007.5) && Near(st.Signal.Upper, 5010) && Near(st.Signal.Delta, 1.0), "S break 2: the next close also below -> short signal");
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		st.Events.Clear(); Feed(st, 5007.25, 4998.75, 5006.5);
		Check(st.B1Side == 0 && Has(st, "no-break"), "S: close equal to lower - delta60 (5006.5) is not a break");
		st = Pinched();
		for (int i = 0; i < 5; i++) Feed(st, 5013.75, 5003.75, 5008.75, 0, 0.5, 5, 0.5);
		st.Events.Clear(); Feed(st, 5007.25, 4998.75, 5006, 0, 0.5, 5, 0.5);
		Check(st.B1Side == 0 && Has(st, "no-break"), "S delta60 uses DeltaAtrShort (0.5 x 10 = 5): close 5006 is not below 5007.5 - 5");
		st = Pinched();
		for (int i = 0; i < 5; i++) Feed(st, 5013.75, 5003.75, 5008.75, 0, 0.5, 5, 0.5);
		Feed(st, 5013.75, 5003.75, 5012, 0, 0.5, 5, 0.5);
		Check(st.B1Side == 1, "L delta60 is independent of DeltaAtrShort (long break 1 still at 5012)");

		// a new anchor during a break cancels it
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		Close(st, 5012); st.Events.Clear();
		Check(st.NewAnchor(false, LastT(), LastT(), LastT()) == 1 && Has(st, "anchor-changed") && st.B1Side == 0 && st.RunBars == 0, "a new anchor during a break cancels it (anchor-changed) and resets the run");

		// roll drops anchors, AVWAPs, the run and any break; within-contract anchors only
		st = Pinched();
		for (int i = 0; i < 5; i++) PinchBar(st);
		Close(st, 5012);
		DateTime preRoll = LastT();
		DateTime rollBar = preRoll.AddMinutes(1);
		Check(st.DropAll(rollBar) && !st.High.Has && !st.Low.Has && st.RunBars == 0 && st.B1Side == 0, "roll: anchors, AVWAPs, the run and the break in progress are dropped");
		Check(!st.DropAll(rollBar), "roll: a second reset with nothing left reports nothing");
		Check(st.NewAnchor(true, preRoll, rollBar.AddHours(1), rollBar.AddHours(1)) == -1, "roll: a later pivot whose extreme is before the roll reset is ignored (within-contract anchors)");
		st.Events.Clear(); PinchBar(st);
		Check(Has(st, "warmup") && st.RunBars == 0, "roll: no pinch until post-roll anchors exist (warmup)");
		Check(st.NewAnchor(true, LastT(), LastT(), LastT()) == 1, "roll: a pivot with its extreme after the roll is adopted");
	}
}
