using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Off-MC replay (Tester's 2024 @ES report: 0 PINCH natively): the real _Av03Setup fed by the real _PriceActionEngine AtrZigZag (AnchorK 3, ATR 20) on a
// seeded synthetic 2024 ES-like 60-minute series (Globex 23 bars a day, RTH minute sigma ~1.7 pt / overnight ~0.7 pt, RTH volume 10x overnight). It prints the
// anchor cadence, the spread / ATR14(60m) distribution, the tight / overlap counts and the PINCH count per month, and checks that the setup's tallies agree with an
// independent recount of the spec 46 section 4 step 2 rule (reset on a new anchor). The counts are diagnostics, not pass marks: the rule is the spec's.
static partial class Program
{
	struct RBar { public DateTime T; public double O, H, L, C, V; }

	static List<RBar> ReplayBars(int seed)
	{
		var r = new Random(seed); var bars = new List<RBar>(); double p = 4750;
		for (var d = new DateTime(2024, 1, 2); d <= new DateTime(2024, 12, 31); d = d.AddDays(1))
		{
			if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
			DateTime open = d.AddDays(-1).AddHours(18); double regime = 0.7 + 0.6 * r.NextDouble();
			for (int h = 0; h < 23; h++)
			{
				DateTime t0 = open.AddHours(h); double o = p, hi = p, lo = p, v = 0;
				for (int m = 0; m < 60; m++)
				{
					DateTime tm = t0.AddMinutes(m); double tod = tm.Hour + tm.Minute / 60.0; bool rth = tod >= 9.5 && tod < 16;
					double u1 = 1 - r.NextDouble(), u2 = r.NextDouble();
					p += (rth ? 1.68 : 0.67) * regime * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
					hi = Math.Max(hi, p); lo = Math.Min(lo, p); v += (rth ? 1800 : 180) * (0.5 + r.NextDouble());
				}
				p = Math.Round(p * 4) / 4;
				bars.Add(new RBar { T = t0.AddHours(1), O = o, H = Math.Ceiling(hi * 4) / 4, L = Math.Floor(lo * 4) / 4, C = p, V = Math.Round(v) });
			}
		}
		return bars;
	}

	static void Replay()
	{
		// DIAG60 flags on the fixed SetupTests geometry: AVWAP_H 5010, AVWAP_L 5007.5, ATR14 10 -> ratio 0.25
		var u = Pinched();
		PinchBar(u);
		Check(u.DiagLive && Near(u.DiagRatio, 0.25) && u.DiagTight && u.DiagOverlap && Near(u.DiagUpper, 5010) && Near(u.DiagLower, 5007.5) && Near(u.DiagClose, 5008.75), "DIAG60: live, ratio 0.25, tight, overlap on a pinch bar");
		u.ResetDay(); Feed(u, 5018.75, 5010.25, 5012);
		Check(u.DiagLive && u.DiagTight && !u.DiagOverlap && Near(u.DiagHigh, 5018.75) && Near(u.DiagLow, 5010.25) && u.DayTight == 1 && u.DayOverlap == 0 && u.DayPinchBars == 0, "DIAG60: a bar wholly above the band is tight but not overlap (DIAGDAY tallies follow)");
		u.ResetDay(); Feed(u, 5018.75, 5010, 5012);
		Check(u.DiagOverlap && u.DayPinchBars == 1, "DIAG60: low equal to the upper AVWAP is overlap(1)");
		u = Pinched(); PinchBar(u, 0.2);
		Check(u.DiagLive && !u.DiagTight && u.DiagOverlap && u.RunBars == 0, "DIAG60: ratio 0.25 > PinchAtr 0.2 is not tight (still overlap); the run does not start");
		u = Pinched(2); u.ResetDay(); PinchBar(u);
		Check(!u.DiagLive && double.IsNaN(u.DiagRatio) && u.DayBars == 1 && u.DayLive == 0, "DIAG60: an anchor not usable yet -> live(0), not counted live");
		u = Pinched(); u.ResetDay(); for (int i = 0; i < 7; i++) PinchBar(u);
		Check(u.DayMaxRun == 7 && u.DayPinchBars == 7 && Near(u.DayMinRatio, 0.25), "DIAGDAY: maxRun 7, pinchBars 7, minRatio 0.25");

		// DIAG60 body: ATR-unit ratios, counts and flags only (Ettienne 2026-12-28: no prices)
		u = Pinched(); PinchBar(u);
		string line = u.DiagLine(0.5, 5);
		Check(line.StartsWith("live(1) ratio(0.250) limit(0.500) tight(1) overlap(1) closePos(0.125) hiOff(0.375) loOff(-0.375) run(1/5) anchorReset(1) b1(0) H(", StringComparison.Ordinal),
			"DIAG60 live body: ratio 0.250, limit 0.500, closePos (5008.75 - 5007.5) / 10 = 0.125, hiOff (5013.75 - 5010) / 10 = 0.375, loOff (5003.75 - 5007.5) / 10 = -0.375, anchorReset on the first bar after adoption (" + line + ")");
		Check(System.Text.RegularExpressions.Regex.IsMatch(line, @" H\(\d{4}-\d{2}-\d{2} \d{2}:\d{2} age \d+\) L\(\d{4}-\d{2}-\d{2} \d{2}:\d{2} age \d+\)$"), "DIAG60 anchors: extreme time and age only (" + line + ")");
		PinchBar(u);
		Check(u.DiagLine(0.5, 5).Contains(" run(2/5) anchorReset(0) "), "DIAG60: anchorReset(0) on a later bar with no new anchor");
		u.NewAnchor(true, SetupT0.AddHours(1), LastT(), LastT()); u.Fold(); PinchBar(u);
		Check(u.DiagLine(0.5, 5).Contains(" run(1/5) anchorReset(1) "), "DIAG60: anchorReset(1) when a new anchor reset the run since the previous 60-minute bar");
		u = Pinched(2); PinchBar(u);
		string nl = u.DiagLine(0.5, 5);
		Check(nl.StartsWith("live(0) why(an anchor AVWAP is not usable yet) run(0/5) anchorReset(1) b1(0) H(", StringComparison.Ordinal), "DIAG60 not-live body: live(0) with the reason, no prices (" + nl + ")");
		foreach (string l in new[] { line, nl })
			Check(!System.Text.RegularExpressions.Regex.IsMatch(l, @"\b(close|high|low|upper|lower|spread|atr60|px|avwap)\(|\bpx\b|\bavwap\b|500\d|501\d|\b10\.0"), "DIAG60 prints no price field or price value (" + l + ")");

		// no-break skip detail (Verbose): ATR-unit values only (Ettienne 2026-12-28: no prices)
		u = Pinched(); for (int i = 0; i < 5; i++) PinchBar(u);
		u.Events.Clear(); Feed(u, 5018.75, 5010.25, 5011);
		string nb = null; foreach (_Av03Event e in u.Events) if (e.Key == "no-break") nb = e.Detail;
		Check(nb == "the bar after a qualified run of 5 is neither a pinch bar nor a break: closePos(0.350) needLong(0.000) needShort(0.450)",
			"no-break detail: closePos (5011 - 5007.5) / 10 = 0.350, needLong (5010 + 1.0 - 5011) / 10 = 0.000 (on the threshold), needShort (5011 - (5007.5 - 1.0)) / 10 = 0.450 (" + nb + ")");
		Check(nb != null && !System.Text.RegularExpressions.Regex.IsMatch(nb, @"\b(close|high|low|upper|lower|outer|delta)\(|500\d|501\d"), "no-break detail prints no price field or price value");
		Check(_Av03Setup.NoBreakDetail(7, 5000, 5004, 4998, 0.5, 0.75, 8) == "the bar after a qualified run of 7 is neither a pinch bar nor a break: closePos(0.250) needLong(0.563) needShort(0.344)", "no-break detail: 3 decimals, invariant culture");
		string srcNb = System.IO.File.ReadAllText(System.IO.Path.Combine("Generated", "Av03.cs"));
		Check(srcNb.Contains("Events.Add(new _Av03Event(\"no-break\", 0, b.T, NoBreakDetail(runBars, b.C, upper, lower, dL, dS, atr)));") && srcNb.Contains("else if (e.Key == \"no-break\") logSkip(ETraceLevel.Verbose, \"no-break\", e.Detail + \" at \" + t + \" ET\");"), "no-break: same reason, Verbose logSkip (rate-limited), detail from NoBreakDetail");

		// source: DIAG60 / DIAGDAY are Verbose-gated, once per closed 60-minute bar / trading day, and DIAG60 is only the time plus DiagLine
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine("Generated", "Av03.cs"));
		string h60 = Between(src, "private void onH60(", "private void logDiag60()");
		Check(h60.Contains("if (m_diagDay != DateTime.MinValue && day != m_diagDay) logDiagDay();") && h60.IndexOf("logEvents();", StringComparison.Ordinal) < h60.IndexOf("logDiag60();", StringComparison.Ordinal), "DIAG60 after the step's events on each new 60-minute bar; DIAGDAY on the trading-day change");
		string d60 = Between(src, "private void logDiag60()", "private void logDiagDay()");
		Check(d60.Contains("if (!traceOn(ETraceLevel.Verbose)) return;") && Count(d60, "trace(ETraceLevel.Verbose, ") == 1 && d60.Contains("\" ET) \" + m_st.DiagLine(PinchAtr, PinchBars));") && !d60.Contains("Num("), "DIAG60 is Verbose-gated and prints only the ET time plus DiagLine (no prices)");
		string dd = Between(src, "private void logDiagDay()", "private void logEvents()");
		Check(dd.Contains("if (traceOn(ETraceLevel.Verbose))") && !System.Text.RegularExpressions.Regex.IsMatch(dd, @"Diag(Close|High|Low|Upper|Lower)|\.Atr\b|\.Px\b|Av\.Value"), "DIAGDAY is Verbose-gated and has no prices (counts and minRatio only)");
		foreach (double k in new[] { 0.5, 1.0 })
		{
			var st = new _Av03Setup();
			var eng = new _PriceActionEngine { config = new PriceActionConfig { enabled = true, dataStream = 2, pivotMode = EPivotMode.AtrZigZag, atrMultiple = 3.0, atrLength = 20 } };
			Check(eng.Configure() == null, "replay: AtrZigZag engine configures");
			List<RBar> bars = ReplayBars(1);
			long hk = 0, lk = 0; int priceLike = 0, anchors = 0, live = 0, tight = 0, overlap = 0, tightOverlap = 0, pinch = 0, recount = 0, run = 0, b1 = 0, dayTight = 0, dayOverlap = 0, dayLive = 0, breaks1 = 0, signals = 0;
			var ratios = new List<double>(); var months = new int[12];
			for (int i = 0; i < bars.Count; i++)
			{
				RBar b = bars[i];
				st.AddBar(b.T, b.H, b.L, b.C, b.V);
				eng.Add(i, b.T, b.O, b.H, b.L, b.C, b.V);
				_Pivot ph = eng.LastHigh(0), pl = eng.LastLow(0);
				if (ph != null && ph.extremeTime.Ticks != hk) { hk = ph.extremeTime.Ticks; if (st.NewAnchor(true, ph.extremeTime, ph.confirmTime, b.T) == 1) { anchors++; run = 0; b1 = 0; } }
				if (pl != null && pl.extremeTime.Ticks != lk) { lk = pl.extremeTime.Ticks; if (st.NewAnchor(false, pl.extremeTime, pl.confirmTime, b.T) == 1) { anchors++; run = 0; b1 = 0; } }
				st.Fold(); st.Events.Clear(); st.ResetDay();
				st.Step(k, 5, 2, 0.10, 2, 0.10, Tick);
				foreach (_Av03Event e in st.Events) { if (e.Key == "pinch") { pinch++; months[b.T.Month - 1]++; } if (e.Key == "break1") breaks1++; }
				if (st.Signal != null) signals++;
				dayLive += st.DayLive; dayTight += st.DayTight; dayOverlap += st.DayOverlap;
				string dl = st.DiagLine(k, 5);
				foreach (System.Text.RegularExpressions.Match mm in System.Text.RegularExpressions.Regex.Matches(dl, @"-?\d+\.\d+"))
					if (Math.Abs(double.Parse(mm.Value, System.Globalization.CultureInfo.InvariantCulture)) >= 100) priceLike++;
				if (!st.DiagLive) { run = 0; b1 = 0; continue; }
				live++; ratios.Add(st.DiagRatio);
				if (st.DiagTight) tight++; if (st.DiagOverlap) overlap++; if (st.DiagTight && st.DiagOverlap) tightOverlap++;
				// independent recount of section 4 steps 2-3: pinch = tight + range overlap; on the bar after a qualified run the break test comes first;
				// break 2 consumes its bar on success and may start a new run on failure
				double up = st.DiagUpper, lo = st.DiagLower, d = _Av03Rules.Delta(2, Tick, 0.10, st.Atr);
				bool isPinch = _Av03Rules.IsPinchBar(up, lo, st.DiagHigh, st.DiagLow, st.Atr, k);
				if (b1 != 0) { int side = b1; b1 = 0; run = 0; if (_Av03Rules.Break(side, st.DiagClose, up, lo, d)) continue; }
				else if (run >= 5)
				{
					int side = _Av03Rules.Break(1, st.DiagClose, up, lo, d) ? 1 : _Av03Rules.Break(-1, st.DiagClose, up, lo, d) ? -1 : 0;
					if (side != 0) { b1 = side; run = 0; continue; }
				}
				if (isPinch) { run++; if (run == 5) recount++; } else run = 0;
			}
			ratios.Sort();
			Func<double, double> q = f => ratios.Count == 0 ? double.NaN : ratios[Math.Min(ratios.Count - 1, (int)(f * ratios.Count))];
			Console.WriteLine("  replay PinchAtr " + k + ": bars " + bars.Count + ", anchors " + anchors + " (mean gap " + (bars.Count / Math.Max(1, anchors)) + " bars), live " + live
				+ ", spread/ATR p5 " + q(0.05).ToString("F2") + " p50 " + q(0.5).ToString("F2") + ", tight " + tight + ", overlap " + overlap + ", tight+overlap " + tightOverlap
				+ ", PINCH " + pinch + " per month [" + string.Join(",", months) + "], BREAK1 " + breaks1 + ", signals (break 2) " + signals);
			Check(priceLike == 0, "replay: no DIAG60 body over " + bars.Count + " bars carries a price-sized decimal (" + priceLike + ")");
			Check(anchors > 100, "replay: the AtrZigZag gives a realistic anchor cadence (" + anchors + " anchors)");
			Check(live > bars.Count * 9 / 10, "replay: both AVWAPs live on most bars (" + live + " of " + bars.Count + ")");
			Check(dayLive == live && dayTight == tight && dayOverlap == overlap, "replay: DIAGDAY tallies agree with the per-bar DIAG60 flags");
			Check(pinch == recount, "replay: PINCH events (" + pinch + ") equal the independent recount of the overlap rule with break-first after a qualified run (" + recount + ")");
			Check(pinch > 0 && signals <= breaks1 && breaks1 <= pinch, "replay: the overlap rule qualifies pinch runs (" + pinch + "); break 2 <= break 1 <= PINCH");
		}
	}
}
