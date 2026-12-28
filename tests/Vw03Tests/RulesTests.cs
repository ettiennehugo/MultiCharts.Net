using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Vw03Rules and Vw03RthVwap (spec 21 sections 2, 3, 4, 5, 5a, 8.1): the RTH value-bar window, the accumulator and sigma formula, the two-close trigger
// against each bar's own band (locked item 3), the per-bar slope and strict sigma expansion (locked item 2, N2), the warm-up, the stop / target / cost floor,
// stop-beyond-entry and no-target, the Trail exit test, the opening block, ATR5 (B1) and the input ranges. Long and short are checked separately.
static partial class Program
{
	static Vw03Sample Smp(double close, double vwap, double sigma, int hh = 10, int mm = 0)
	{
		return new Vw03Sample { Time = new DateTime(2024, 6, 4, hh, mm, 0), CloseEt = Et(hh, mm), Close = close, Vwap = vwap, Sigma = sigma };
	}

	/// <summary>A day of n samples: VWAP rising (side +1) or falling (side -1) by stepPerBar per sample, sigma growing from sigma0 by sigmaStep, closes beyond
	/// +/- 2.5 sigma on the last two samples (the trigger), inside the band before.</summary>
	static List<Vw03Sample> Trend(int side, int n, double stepPerBar, double sigma0, double sigmaStep, double lastBand = 2.5)
	{
		var s = new List<Vw03Sample>();
		for (int i = 0; i < n; i++)
		{
			double vw = 5000 + side * stepPerBar * i, sg = sigma0 + sigmaStep * i;
			double band = i >= n - 2 ? lastBand : 0.5;
			int mins = 35 + 5 * i;
			s.Add(Smp(vw + side * band * sg, vw, sg, 9 + mins / 60, mins % 60));
		}
		return s;
	}

	static string F(IList<Vw03Sample> s, int side, double atr, out double slope, out double ratio, int n = 6, double slopeAtr = 0.15, double expand = 0.10)
	{
		return _Vw03Rules.Filters(s, side, n, atr, slopeAtr, slopeAtr, expand, expand, out slope, out ratio);
	}

	static void Rules()
	{
		double slope, ratio;

		// Section 2 (Batch 6 B1 lesson): RTH value bars are ET close in (09:30, 16:00]; an early close ends the window at that day's RTH end.
		TimeSpan o = _Vw03Rules.RthOpenEt, e = _Vw03Rules.RthEndEt;
		Check(!_Vw03Rules.RthValueBar(Et(9, 30), o, e), "RTH: the 09:30 bar (09:29-09:30) is not an RTH value bar");
		Check(_Vw03Rules.RthValueBar(Et(9, 31), o, e), "RTH: the 09:31 bar is the first RTH value bar");
		Check(_Vw03Rules.RthValueBar(Et(16, 0), o, e) && !_Vw03Rules.RthValueBar(Et(16, 1), o, e), "RTH: the 16:00 bar is the last; 16:01 is outside");
		Check(_Vw03Rules.RthValueBar(Et(13, 0), o, Et(13, 0)) && !_Vw03Rules.RthValueBar(Et(13, 1), o, Et(13, 0)), "RTH: an early-close day (13:00) stops the window at 13:00");
		Check(!_Vw03Rules.RthValueBar(Et(4, 0), o, e) && !_Vw03Rules.RthValueBar(Et(18, 5), o, e), "RTH: Globex bars are outside the window");

		// Section 3: the sigma formula (engine, _VpVwapEngine:349): typical price, volume weights, sqrt(max(0, E[p^2] - VWAP^2)).
		var a = new Vw03RthVwap();
		Check(double.IsNaN(a.Vwap) && double.IsNaN(a.Sigma) && a.Count == 0, "accumulator: empty -> VWAP and sigma NaN");
		a.Add(101, 99, 100, 1);     // p 100
		Check(Near(a.Vwap, 100) && Near(a.Sigma, 0), "accumulator: one bar -> VWAP = typical price, sigma 0");
		a.Add(103, 101, 102, 3);    // p 102, weight 3
		Check(Near(a.Vwap, 101.5) && Near(a.Sigma, Math.Sqrt(0.75)) && a.Count == 2, "accumulator: VWAP 101.5, sigma sqrt(0.75) (" + a.Vwap + ", " + a.Sigma + ")");
		var tp = new Vw03RthVwap(); tp.Add(106, 100, 103, 1);
		Check(Near(tp.Vwap, (106 + 100 + 103) / 3.0), "accumulator: typical price (H + L + C) / 3, not the close");
		var z = new Vw03RthVwap(); z.Add(101, 99, 100, 0); z.Add(103, 101, 102, 1);
		Check(Near(z.Vwap, 101) && Near(z.Sigma, 1), "accumulator: a zero-volume bar weighs 1 (max(1, Volume)) -> VWAP 101, sigma 1");
		a.Reset();
		Check(a.Count == 0 && double.IsNaN(a.Vwap), "accumulator: Reset clears the sums");
		var big = new Vw03RthVwap();
		for (int i = 0; i < 400; i++) big.Add(5000.25, 5000.25, 5000.25, 1000);
		Check(Near(big.Vwap, 5000.25) && big.Sigma >= 0 && big.Sigma < 0.01, "accumulator: a flat price keeps sigma at 0 (max(0, ...) guards rounding)");

		// Section 4 step 4 (locked item 3): two consecutive closes, each against its own bar's band, strict.
		var own = new List<Vw03Sample> { Smp(102.5, 100, 1), Smp(103.5, 101, 1) };
		Check(_Vw03Rules.Trigger(own, 2.0, 2.0) == 1, "L trigger: each close above its own bar's VWAP + 2 sigma (102.5 > 102, 103.5 > 103) even though 102.5 is below the current band 103 (the port's reading)");
		var cur = new List<Vw03Sample> { Smp(103.2, 101.5, 1), Smp(103.5, 101, 1) };
		Check(_Vw03Rules.Trigger(cur, 2.0, 2.0) == 0, "L trigger: the earlier close above the current band (103.2 > 103) but not its own (103.2 < 103.5) does not count");
		var ownS = new List<Vw03Sample> { Smp(97.5, 100, 1), Smp(96.5, 99, 1) };
		Check(_Vw03Rules.Trigger(ownS, 2.0, 2.0) == -1, "S trigger: each close below its own bar's VWAP - 2 sigma");
		var curS = new List<Vw03Sample> { Smp(96.8, 98.5, 1), Smp(96.5, 99, 1) };
		Check(_Vw03Rules.Trigger(curS, 2.0, 2.0) == 0, "S trigger: the earlier close below the current band but not its own does not count");
		Check(_Vw03Rules.Trigger(new List<Vw03Sample> { Smp(103, 100, 1.5), Smp(104, 100, 1.5) }, 2.0, 2.0) == 0, "L trigger: a close exactly on the band (103 = 100 + 2 x 1.5) does not count (strict)");
		Check(_Vw03Rules.Trigger(new List<Vw03Sample> { Smp(97, 100, 1.5), Smp(96, 100, 1.5) }, 2.0, 2.0) == 0, "S trigger: a close exactly on the band (97 = 100 - 2 x 1.5) does not count (strict)");
		Check(_Vw03Rules.Trigger(new List<Vw03Sample> { Smp(103.5, 101, 1) }, 2.0, 2.0) == 0, "trigger: one sample is never two consecutive closes");
		Check(_Vw03Rules.Trigger(new List<Vw03Sample> { Smp(102.5, 100, 1), Smp(101, 100, 1), Smp(103.5, 101, 1) }, 2.0, 2.0) == 0, "L trigger: the two closes must be consecutive");
		Check(_Vw03Rules.Trigger(new List<Vw03Sample> { Smp(102.5, 100, 0), Smp(103.5, 101, 1) }, 2.0, 2.0) == 0, "trigger: an invalid sample (sigma 0) breaks the consecutive count");
		Check(_Vw03Rules.Trigger(new List<Vw03Sample> { Smp(102.5, 100, 1), Smp(103.5, double.NaN, double.NaN) }, 2.0, 2.0) == 0, "trigger: a sample without a snapshot (NaN) is invalid");
		Check(_Vw03Rules.Trigger(own, 1.5, 1.5) == 1 && _Vw03Rules.Trigger(new List<Vw03Sample> { Smp(101.8, 100, 1), Smp(102.8, 101, 1) }, 1.5, 1.5) == 1
			&& _Vw03Rules.Trigger(new List<Vw03Sample> { Smp(101.8, 100, 1), Smp(102.8, 101, 1) }, 2.0, 2.0) == 0, "sweep: BandSigma 1.5 takes closes 1.8 sigma out that 2.0 rejects");
		Check(_Vw03Rules.Trigger(new List<Vw03Sample> { Smp(101.8, 100, 1), Smp(102.8, 101, 1) }, 2.0, 1.5) == 0 && _Vw03Rules.Trigger(new List<Vw03Sample> { Smp(98.2, 100, 1), Smp(97.2, 99, 1) }, 2.0, 1.5) == -1,
			"Long / Short pair: BandSigmaShort applies only to the short trigger");

		// Section 4 step 3 (locked item 2, N2): the slope per bar = change / SlopeBars; sigma(t) > sigma(t - n) x (1 + pct), strict; warm-up SlopeBars + 1.
		foreach (int side in new[] { +1, -1 })
		{
			var ok = Trend(side, 7, 0.5, 2.0, 0.1);   // slope 0.5 per bar vs 0.15 x ATR 3 = 0.45; sigma 2.0 -> 2.6 (ratio 1.3)
			Check(F(ok, side, 3, out slope, out ratio) == null && Near(slope, side * 0.5) && Near(ratio, 1.3), S(side) + " filters pass: slope " + slope + " per bar, sigma ratio " + ratio);
			var weak = Trend(side, 7, 0.4, 2.0, 0.1);  // 0.4 per bar < 0.45, but the 6-bar change 2.4 > 0.45 (the port's looser reading)
			Check(F(weak, side, 3, out slope, out ratio) == "no-slope" && Near(Math.Abs(slope) * 6, 2.4), S(side) + " no-slope: 0.4 per bar is below 0.15 x ATR5 although the 6-bar change (2.4) is above it (per bar, divided by 6)");
			var flat = Trend(side, 7, 0.5, 2.0, 0.1);
			Check(F(flat, side, 2, out slope, out ratio, 6, 0.25) == "no-slope" && Near(Math.Abs(slope), 0.5), S(side) + " no-slope: a slope exactly SlopeAtrPerBar x ATR5 (0.25 x 2 = 0.5) is rejected (strict)");
			var wrong = Trend(-side, 7, 0.5, 2.0, 0.1);
			Check(F(wrong, side, 3, out slope, out ratio) == "no-slope", S(side) + " no-slope: VWAP sloping the other way");
			var noexp = Trend(side, 7, 0.5, 2.0, 0.0);
			Check(F(noexp, side, 3, out slope, out ratio) == "no-expansion" && Near(ratio, 1), S(side) + " no-expansion: sigma not expanding");
			var exact = Trend(side, 7, 0.5, 8.0, 0); exact[6].Sigma = 10;   // 8 -> 10: ratio exactly 1.25
			Check(F(exact, side, 3, out slope, out ratio, 6, 0.15, 0.25) == "no-expansion", S(side) + " no-expansion: sigma(t) exactly sigma(t - 6) x (1 + 0.25) is rejected (strict >)");
			var just = Trend(side, 7, 0.5, 8.0, 0); just[6].Sigma = 10.01;
			Check(F(just, side, 3, out slope, out ratio, 6, 0.15, 0.25) == null, S(side) + " sigma expansion just above 1.25 passes");
			var at110 = Trend(side, 7, 0.5, 4.0, 0.41 / 6.0);
			var below110 = Trend(side, 7, 0.5, 4.0, 0.39 / 6.0);
			Check(F(at110, side, 3, out slope, out ratio) == null && F(below110, side, 3, out slope, out ratio) == "no-expansion", S(side) + " default 0.10: sigma 4 -> 4.41 passes, 4 -> 4.39 fails");
			var six = Trend(side, 6, 0.5, 2.0, 0.1);
			Check(F(six, side, 3, out slope, out ratio) == "warmup" && double.IsNaN(slope), S(side) + " warmup: 6 samples < SlopeBars + 1 = 7");
			Check(F(ok, side, double.NaN, out slope, out ratio) == "warmup", S(side) + " warmup: ATR5 NaN (Data2 warm-up)");
			Check(F(ok, side, 0, out slope, out ratio) == "warmup", S(side) + " warmup: ATR5 0");
			var badBase = Trend(side, 7, 0.5, 2.0, 0.1); badBase[0].Sigma = 0;
			Check(F(badBase, side, 3, out slope, out ratio) == "warmup", S(side) + " warmup: the look-back sample t - 6 is invalid");
			var n3 = Trend(side, 4, 0.5, 2.0, 0.2);
			Check(F(n3, side, 3, out slope, out ratio, 3) == null && Near(slope, side * 0.5), S(side) + " SlopeBars 3: four samples are enough, slope per bar over 3");
			var longer = Trend(side, 10, 0.5, 2.0, 0.1);
			Check(F(longer, side, 3, out slope, out ratio) == null && Near(ratio, (2.0 + 0.9) / (2.0 + 0.3)), S(side) + " the look-back is t vs t - SlopeBars, not the first sample (ratio " + ratio + ")");
		}
		var asym = Trend(+1, 7, 0.5, 2.0, 0.1);
		Check(_Vw03Rules.Filters(asym, +1, 6, 3, 0.15, 0.2, 0.1, 0.1, out slope, out ratio) == null && _Vw03Rules.Filters(asym, +1, 6, 3, 0.15, 0.2, 0.5, 0.1, out slope, out ratio) == "no-expansion"
			&& _Vw03Rules.Filters(asym, +1, 6, 3, 0.15, 0.2, 0.1, 0.5, out slope, out ratio) == null && _Vw03Rules.Filters(asym, +1, 6, 3, 0.2, 0.15, 0.1, 0.1, out slope, out ratio) == "no-slope",
			"Long / Short pairs: SlopeAtrPerBarLong / SigmaExpandPctLong decide the long filters; the Short values do not change them");
		var asymS = Trend(-1, 7, 0.5, 2.0, 0.1);
		Check(_Vw03Rules.Filters(asymS, -1, 6, 3, 0.2, 0.17, 0.1, 0.1, out slope, out ratio) == "no-slope" && _Vw03Rules.Filters(asymS, -1, 6, 3, 0.17, 0.15, 0.1, 0.1, out slope, out ratio) == null,
			"Long / Short pairs: SlopeAtrPerBarShort (0.17 x 3 = 0.51 > 0.5) decides the short slope, not SlopeAtrPerBarLong");

		// Sections 5 / 5a: stop VWAP +/- 1 sigma, target VWAP +/- 3 sigma of the signal sample; stop-beyond-entry; no-target; the cost floor.
		Check(Near(_Vw03Rules.BandLevel(+1, 5000, 2, 1.0), 5002) && Near(_Vw03Rules.BandLevel(+1, 5000, 2, 3.0), 5006), "L stop VWAP + 1 sigma (5002), target VWAP + 3 sigma (5006)");
		Check(Near(_Vw03Rules.BandLevel(-1, 5000, 2, 1.0), 4998) && Near(_Vw03Rules.BandLevel(-1, 5000, 2, 3.0), 4994), "S stop VWAP - 1 sigma (4998), target VWAP - 3 sigma (4994)");
		Check(!_Vw03Rules.StopBeyondEntry(+1, 5004.5, 5002, Tick) && !_Vw03Rules.StopBeyondEntry(+1, 5002.25, 5002, Tick) && _Vw03Rules.StopBeyondEntry(+1, 5002.1, 5002, Tick) && _Vw03Rules.StopBeyondEntry(+1, 5001, 5002, Tick),
			"L stop-beyond-entry: a stop exactly 1 tick below the planned entry is fine; less than 1 tick or above it skips");
		Check(!_Vw03Rules.StopBeyondEntry(-1, 4995.5, 4998, Tick) && !_Vw03Rules.StopBeyondEntry(-1, 4997.75, 4998, Tick) && _Vw03Rules.StopBeyondEntry(-1, 4997.9, 4998, Tick) && _Vw03Rules.StopBeyondEntry(-1, 4999, 4998, Tick),
			"S stop-beyond-entry: a stop exactly 1 tick above the planned entry is fine; less than 1 tick or below it skips");
		Check(_Vw03Rules.StopBeyondEntry(+1, double.NaN, 5002, Tick) && _Vw03Rules.StopBeyondEntry(-1, 4995, double.NaN, Tick), "stop-beyond-entry: NaN entry or stop skips");
		Check(_Vw03Rules.TargetOk(+1, 5006, 5005.75, Tick) && !_Vw03Rules.TargetOk(+1, 5006, 5005.9, Tick) && !_Vw03Rules.TargetOk(+1, 5006, 5007, Tick), "L no-target: the target must be at least 1 tick above the planned entry");
		Check(_Vw03Rules.TargetOk(-1, 4994, 4994.25, Tick) && !_Vw03Rules.TargetOk(-1, 4994, 4994.1, Tick) && !_Vw03Rules.TargetOk(-1, 4994, 4993, Tick), "S no-target: the target must be at least 1 tick below the planned entry");
		Check(!_Vw03Rules.TargetOk(+1, double.NaN, 5005, Tick), "no-target: a NaN target (Trail has no target) is not a BandTarget target");
		Check(Near(_Vw03Rules.Widen(+1, 5004.5, 5002, 14 * Tick), 5001) && Near(_Vw03Rules.Widen(+1, 5010, 5002, 14 * Tick), 5002), "L cost floor: a 2.5-point stop widens to 14 ticks (5001); a wider stop stays");
		Check(Near(_Vw03Rules.Widen(-1, 4995.5, 4998, 14 * Tick), 4999) && Near(_Vw03Rules.Widen(-1, 4990, 4998, 14 * Tick), 4998), "S cost floor: widens to 14 ticks above (4999); a wider stop stays");
		Check(Near(_Vw03Rules.Widen(+1, 5004.5, 5002, 0), 5002) && Near(_Vw03Rules.Widen(-1, 4995.5, 4998, 0), 4998), "no cost row (floor 0): the stop is unchanged (Ettienne 2026-12-20)");

		// Section 5 (Trail, N3): a 5-minute close below the live VWAP + StopSigma x sigma (short: above VWAP - StopSigma x sigma), strict; invalid samples never exit.
		Check(_Vw03Rules.TrailExit(+1, Smp(5001.75, 5000, 2), 1.0) && !_Vw03Rules.TrailExit(+1, Smp(5002, 5000, 2), 1.0) && !_Vw03Rules.TrailExit(+1, Smp(5003, 5000, 2), 1.0), "L Trail: a close below live VWAP + 1 sigma exits; exactly on it or above does not");
		Check(_Vw03Rules.TrailExit(-1, Smp(4998.25, 5000, 2), 1.0) && !_Vw03Rules.TrailExit(-1, Smp(4998, 5000, 2), 1.0) && !_Vw03Rules.TrailExit(-1, Smp(4997, 5000, 2), 1.0), "S Trail: a close above live VWAP - 1 sigma exits; exactly on it or below does not");
		Check(!_Vw03Rules.TrailExit(+1, Smp(4990, 5000, 0), 1.0) && !_Vw03Rules.TrailExit(+1, null, 1.0), "Trail: an invalid sample (sigma 0) or no sample never exits");
		Check(_Vw03Rules.TrailExit(+1, Smp(5003.5, 5001, 1.5), 1.0) == false && _Vw03Rules.TrailExit(+1, Smp(5002.4, 5001, 1.5), 1.0), "L Trail uses the LIVE VWAP / sigma of the new sample (5001 + 1.5), not the frozen signal band");

		// Section 4 step 5 (locked item 6): the 09:30-09:45 opening block.
		Check(_Vw03Rules.OpeningBlock(Et(9, 44)) && !_Vw03Rules.OpeningBlock(Et(9, 45)) && !_Vw03Rules.OpeningBlock(Et(10, 5)), "opening block: no entry on a Data1 bar with ET close before 09:45; 09:45 is allowed");

		// Section 4 step 9: Side.
		Check(!_Vw03Rules.SideOff(+1, true, true) && !_Vw03Rules.SideOff(-1, true, true), "Side Both: neither side off");
		Check(!_Vw03Rules.SideOff(+1, true, false) && _Vw03Rules.SideOff(-1, true, false), "Side LongOnly: the short side is off");
		Check(_Vw03Rules.SideOff(+1, false, true) && !_Vw03Rules.SideOff(-1, false, true), "Side ShortOnly: the long side is off");

		// Section 3 (B1, locked item 4): ATR5 = simple mean of the last 14 closed 5-minute true ranges, NaN in warm-up.
		Check(Near(_Vw03Rules.TrueRange(10, 8, 9), 2) && Near(_Vw03Rules.TrueRange(10, 8, 12), 4) && Near(_Vw03Rules.TrueRange(10, 8, 5), 5), "true range: high - low, or the gap to the prior close");
		var hi = new List<double>(); var lo = new List<double>(); var cl = new List<double>();
		for (int k = 0; k < 15; k++) { hi.Add(100 + k); lo.Add(98 + k); cl.Add(99 + k); }   // index 0 = the last closed bar; each bar's prior close is 1 higher
		Check(Near(_Vw03Rules.MeanTrueRange(hi, lo, cl), 2.0), "ATR5: 14 true ranges of 2 -> 2 (the prior close inside the bar)");
		cl[1] = 95;   // bar 0 (98-100) against prior close 95: TR 5
		Check(Near(_Vw03Rules.MeanTrueRange(hi, lo, cl), (2.0 * 13 + 5) / 14), "ATR5: a gap to the prior close counts (simple mean, not Wilder)");
		hi.RemoveAt(14); lo.RemoveAt(14); cl.RemoveAt(14);
		Check(double.IsNaN(_Vw03Rules.MeanTrueRange(hi, lo, cl)), "ATR5: NaN with fewer than 15 closed bars (warm-up), never 0");
		Check(_Vw03Rules.AtrLength == 14, "ATR5 length 14 (spec 21 section 3)");

		// Section 8.1 ranges.
		Check(Ip().Count == 0, "inputs: the locked defaults are valid");
		Check(Ip(bandL: 1.0).Count >= 1 && Ip(bandS: 0.9).Count >= 1 && Ip(bandL: 1.5).Count == 0, "inputs: BandSigma must be > 1 (1.5, the sweep value, is valid)");
		Check(Ip(slopeL: -0.01).Count == 1 && Ip(slopeS: double.NaN).Count == 1 && Ip(slopeL: 0).Count == 0, "inputs: SlopeAtrPerBar >= 0");
		Check(Ip(bars: 0).Count == 1 && Ip(bars: 25).Count == 1 && Ip(bars: 1).Count == 0 && Ip(bars: 24).Count == 0, "inputs: SlopeBars 1 to 24");
		Check(Ip(expL: -0.1).Count == 1 && Ip(expS: 1.5).Count == 1 && Ip(expL: 0).Count == 0 && Ip(expL: 1).Count == 0, "inputs: SigmaExpandPct is a fraction in [0, 1] (1 = 100%, no 0-100 values)");
		Check(Ip(stopL: 2.0).Count == 1 && Ip(stopS: -0.5).Count == 1 && Ip(stopL: 0).Count == 0, "inputs: StopSigma >= 0 and < BandSigma");
		Check(Ip(tgtL: 2.0).Count == 1 && Ip(tgtS: 1.5).Count == 1, "inputs: TargetSigma > BandSigma");
		Check(Ip(news: -1).Count == 1 && Ip(news: 121).Count == 1 && Ip(news: 120).Count == 0, "inputs: NewsExitMinutes 0 to 120");
		Check(Ip(cut: -1).Count == 1 && Ip(cut: 0).Count == 0, "inputs: NoEntryMinutesBeforeFlat >= 0");

		// Section 9: formatting.
		Check(_Vw03Rules.Clock(Et(9, 5)) == "09:05" && _Vw03Rules.Clock(Et(15, 55)) == "15:55", "Clock: invariant HH:mm with the escaped colon");
		Check(_Vw03Rules.Num(double.NaN) == "NaN" && _Vw03Rules.Num(5001.25) == "5001.25" && _Vw03Rules.Num(double.PositiveInfinity) == "+inf", "Num: invariant numbers");
	}

	static List<string> Ip(double bandL = 2.0, double bandS = 2.0, double slopeL = 0.15, double slopeS = 0.15, int bars = 6, double expL = 0.1, double expS = 0.1,
		double stopL = 1.0, double stopS = 1.0, double tgtL = 3.0, double tgtS = 3.0, int news = 0, int cut = 25)
	{
		return _Vw03Rules.InputProblems(bandL, bandS, slopeL, slopeS, bars, expL, expS, stopL, stopS, tgtL, tgtS, news, cut);
	}
}
