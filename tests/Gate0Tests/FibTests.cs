using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PowerLanguage.Function;

// G0-F PR-F1 (specs/g0-fib-mtf-spec.md rev 1.5.5 §9.1): off-MC tests of the <fib-core> region of _FibLevels.Function.CS.
// T-F01..F06, F11, F11b, F12, F13 (and the FibRthBucket part of T-F07, the core part of the T-F24 validation).
static partial class Program
{
	static FibCoreSettings FibSet(int pivot, int ranges, double minLegAtr = 0, double pctl = 0, int look = 8, EPivotTieRule tie = EPivotTieRule.Strict, int slots = 1)
	{
		var labels = new[] { "15m", "30m", "60m", "D" }.Take(slots).ToArray();
		return new FibCoreSettings { slotLabels = labels, pivot = pivot, ranges = ranges, lookMult = look, minLegAtr = minLegAtr, minLegPctl = pctl, tick = 0.25, tieRule = tie };
	}
	static readonly DateTime FibT0 = new DateTime(2024, 3, 4, 9, 45, 0);
	// one closed τ-bar per call: bar number n, time T0 + 15·n minutes, a bar of +-0.5 around p
	static bool FeedP(FibCore c, int slot, int n, double p, double v = 100) { return c.Add(slot, n, FibT0.AddMinutes(15 * n), p, p + 0.5, p - 0.5, p, v); }
	// triangle wave: legs of half bars between lo and hi, starting at lo going up
	static double Tri(int i, int half, double lo, double hi)
	{
		int k = i % (2 * half); double f = k <= half ? (double)k / half : (double)(2 * half - k) / half;
		return lo + f * (hi - lo);
	}
	static string LevelsKey(FibCore c)
	{
		var l = new List<FibLevel>(); c.CollectLevels(l);
		return string.Join(";", l.Select(x => x.slot + "/" + x.range + "/" + x.rangeId + "/" + x.ratio + "@" + x.price.ToString("R", CultureInfo.InvariantCulture)));
	}

	static void FibTests()
	{
		FibRatioAndLevelTests();
		FibEngineTests();
		FibNoRepaintTests();
		FibRthBucketTests();
		FibAtr5Tests();
		FibClusterTests();
		FibConfigTests();
		FibWitnessTests();
		FibGate0Tests();   // PR-F2: the Gate-0 side (FibGate0Tests.cs)
	}

	// ---- T-F05: ratios, presets, level formula, rounding ----
	static void FibRatioAndLevelTests()
	{
		Check(Near(FibRatios.Value(EFibRatio.R236), 0.236) && Near(FibRatios.Value(EFibRatio.R500), 0.5) && Near(FibRatios.Value(EFibRatio.R886), 0.886)
			&& Near(FibRatios.Value(EFibRatio.X1272), 1.272) && Near(FibRatios.Value(EFibRatio.X2000), 2.0) && Near(FibRatios.Value(EFibRatio.X2618), 2.618), "T-F05 ratio values");
		Check(FibRatios.All.Length == 10 && FibRatios.All.Count(r => FibRatios.Kind(r) == EFibRatioKind.Retracement) == 6, "T-F05 6 retracements + 4 extensions");
		bool threw = false; try { FibRatios.Value(EFibRatio.R236 | EFibRatio.R382); } catch (ArgumentOutOfRangeException) { threw = true; }
		Check(threw, "T-F05 Value refuses a multi-bit value");
		Check(FibRatios.Mask(EFibRatioSet.Standard, 0) == 0x1F && FibRatios.Mask(EFibRatioSet.Core, 0) == (int)(EFibRatio.R382 | EFibRatio.R500 | EFibRatio.R618)
			&& FibRatios.Mask(EFibRatioSet.StandardExt, 0) == (0x1F | (int)(EFibRatio.X1272 | EFibRatio.X1618))
			&& FibRatios.Mask(EFibRatioSet.Wide, 0) == FibRatios.DefinedMask && FibRatios.Mask(EFibRatioSet.Custom, 5) == 5, "T-F05 preset masks (StandardExt = 7 ratios, Wide = all 10)");
		Check(FibRatios.MaskText(FibRatios.Mask(EFibRatioSet.Core, 0)) == "R382|R500|R618", "T-F05 mask text (output only)");
		Check(Near(FibRatios.Level(EFibRatio.R382, 100, 200), 161.8) && Near(FibRatios.Level(EFibRatio.R618, 100, 200), 138.2)
			&& Near(FibRatios.Level(EFibRatio.X1618, 100, 200), 261.8) && Near(FibRatios.Level(EFibRatio.X1272, 100, 200), 227.2), "T-F05 up-leg L(f) = B - f·D, E(f) = A + f·D");
		Check(Near(FibRatios.Level(EFibRatio.R382, 200, 100), 138.2) && Near(FibRatios.Level(EFibRatio.X1618, 200, 100), 38.2), "T-F05 down-leg");
		Check(FibRatios.Round(100.125, 0.25) == 100.0 && FibRatios.Round(100.375, 0.25) == 100.5 && FibRatios.Round(100.1, 0.25) == 100.0 && FibRatios.Round(100.13, 0.25) == 100.25,
			"T-F05 Math.Round(x / tick) * tick, exact midpoints to even");
		Check(FibRatios.Round(4321.37, 0.25) == Math.Round(4321.37 / 0.25) * 0.25, "T-F05 same expression as Gate 0 registerLevels");
	}

	// ---- T-F01..F04, F09-core: hosted engines, warm-up, anchor, lookback, min leg, percentile, roll ----
	static void FibEngineTests()
	{
		var s4 = FibSet(20, 4);
		Check(s4.Strength(1) == 20 && s4.Strength(2) == 40 && s4.Strength(3) == 80 && s4.Strength(4) == 160, "T-F01 doubling ladder s_j = FibPivot·2^(j-1)");
		bool ok = true; try { new FibCore(FibSet(20, 4, 1.5)); new FibCore(FibSet(20, 3, 1.5, 0, 8, EPivotTieRule.LeftInclusive, 4)); } catch (Exception) { ok = false; }
		Check(ok, "T-F01 hosted engine configs validate (layers 1, minBreakoutLayer 0) for 20/40/80/160, both tie rules, 4 slots");
		bool bad = false; try { new FibCore(FibSet(20, 5)); } catch (InvalidOperationException) { bad = true; }
		Check(bad, "T-F01 more than 4 ranges refused");

		// T-F02 warm-up: strength 2 -> window 5 bars, but no pivot before IsWarm (14 TRs) -> first pivot confirms on bar max(14, 5) = 14
		var c = new FibCore(FibSet(2, 1));
		var lines = new List<string>(); c.info = lines.Add;
		int firstConfirm = -1;
		for (int n = 1; n <= 60 && firstConfirm < 0; n++)
		{
			FeedP(c, 0, n, Tri(n, 3, 100, 110));
			var hi = c.LastHigh(0, 1); var lo = c.LastLow(0, 1);
			if (hi != null || lo != null) firstConfirm = Math.Min(hi != null ? hi.confirmBar : int.MaxValue, lo != null ? lo.confirmBar : int.MaxValue);
		}
		Check(firstConfirm == 14 && c.WarmupBars(0, 1) == 14, "T-F02 first pivot confirms at bar max(14, 2s+1) = 14 for s = 2 (got " + firstConfirm + ")");
		Check(lines.Count(x => x.StartsWith("FIB WARMUP tf=15m r=1 need=14", StringComparison.Ordinal)) == 1, "T-F02 FIB WARMUP line once per (tf, range)");
		var c20 = new FibCore(FibSet(20, 1)); int f20 = -1;
		for (int n = 1; n <= 200 && f20 < 0; n++) { FeedP(c20, 0, n, Tri(n, 25, 100, 140)); var hh = c20.LastHigh(0, 1); var ll = c20.LastLow(0, 1); if (hh != null) f20 = hh.confirmBar; else if (ll != null) f20 = ll.confirmBar; }
		Check(f20 >= 41 && c20.WarmupBars(0, 1) == 41, "T-F02 s = 20: no pivot before bar 2s+1 = 41 (first " + f20 + ")");
		var cr = new FibCore(FibSet(2, 1));
		for (int n = 1; n <= 40; n++) FeedP(cr, 0, n, Tri(n, 3, 100, 110));
		Check(cr.LastHigh(0, 1) != null, "T-F02 pivots before the roll");
		long rev = cr.Revision; cr.OnRoll(FibT0.AddDays(1));
		FibSwingInfo none;
		Check(cr.LastHigh(0, 1) == null && cr.LastLow(0, 1) == null && !cr.Range(0, 1, out none) && cr.EmptyReason(0, 1) == EFibEmpty.Warmup && cr.Revision > rev,
			"T-F09 roll: pivots and ranges cleared, revision bumped");
		int afterRoll = -1, fresh = -1; var cf = new FibCore(FibSet(2, 1));
		for (int n = 41; n <= 80; n++)
		{
			FeedP(cr, 0, n, Tri(n, 3, 100, 110)); FeedP(cf, 0, n - 40, Tri(n, 3, 100, 110));
			if (afterRoll < 0 && (cr.LastHigh(0, 1) != null || cr.LastLow(0, 1) != null)) afterRoll = n;
			if (fresh < 0 && (cf.LastHigh(0, 1) != null || cf.LastLow(0, 1) != null)) fresh = n;
		}
		Check(afterRoll >= 40 + 14 && afterRoll == fresh, "T-F02 OnRoll restarts warm-up like a fresh engine: no pivot before 14 bars after the roll (bar " + afterRoll + ", fresh " + fresh + ")");

		// T-F01 tie rules: a flat top (two equal highs) pivots only with LeftInclusive
		double[] flat = { 100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 116, 115, 114, 113, 112 };
		var cs = new FibCore(FibSet(2, 1, 0, 0, 8, EPivotTieRule.Strict)); var cl = new FibCore(FibSet(2, 1, 0, 0, 8, EPivotTieRule.LeftInclusive));
		for (int n = 1; n <= flat.Length; n++) { FeedP(cs, 0, n, flat[n - 1]); FeedP(cl, 0, n, flat[n - 1]); }
		Check(cs.LastHigh(0, 1) == null && cl.LastHigh(0, 1) != null && Near(cl.LastHigh(0, 1).price, 116.5) && cl.LastHigh(0, 1).extremeBar == 18,
			"T-F01 tie rules: Strict never pivots a flat top, LeftInclusive takes the right bar of the pair");

		// T-F03 anchor: zigzag 100..110, legs of 5 bars, s = 2
		var ca = new FibCore(FibSet(2, 1));
		var rangeLines = new List<string>(); ca.journal = rangeLines.Add;
		for (int n = 1; n <= 52; n++) FeedP(ca, 0, n, Tri(n, 5, 100, 110));
		FibSwingInfo sw; bool has = ca.Range(0, 1, out sw);
		var lh = ca.LastHigh(0, 1); var lw = ca.LastLow(0, 1);
		var bP = lh.confirmBar > lw.confirmBar ? lh : lw; var aP = bP.isHigh ? lw : lh;
		Check(has && sw.bBar == bP.extremeBar && Near(sw.bPrice, bP.price) && sw.up == bP.isHigh, "T-F03 B = the most recently confirmed pivot (equal to the engine's LastHigh/LastLow)");
		Check(has && sw.aBar == aP.extremeBar && sw.aBar < sw.bBar && sw.bBar - sw.aBar == 5, "T-F03 A = opposite pivot with the latest extremeBar before B");
		Check(has && sw.lagBars == 2 && sw.createdTime == FibT0.AddMinutes(15 * sw.bConfirmBar) && sw.bConfirmTime == sw.createdTime, "T-F03 lag = s τ-bars; createdTime = confirming τ-bar's time");
		Check(rangeLines.Any(x => x.StartsWith("FIB RANGE tf=15m r=1 id=", StringComparison.Ordinal) && x.Contains(" lagBars=2")), "T-F03 FIB RANGE journal line");
		// lookback: after the last swing, rise monotonically (no new pivots); empty once t - A.extremeBar > 8·s = 16 (inclusive at 16)
		var cb = new FibCore(FibSet(2, 1));
		var dbg = new List<string>(); cb.debug = dbg.Add;
		int last = 0; for (int n = 1; n <= 40; n++) { FeedP(cb, 0, n, Tri(n, 5, 100, 110)); last = n; }
		FibSwingInfo s0; double px = Tri(last, 5, 100, 110);
		int nn = last; bool emptied = false; int emptyAt = -1, aBarSeen = -1, maxNonEmptyAge = -1;
		for (int k = 0; k < 60; k++)
		{
			nn++; px += 1; FeedP(cb, 0, nn, px);
			if (cb.Range(0, 1, out s0)) { aBarSeen = s0.aBar; maxNonEmptyAge = Math.Max(maxNonEmptyAge, nn - s0.aBar); }
			else if (!emptied && aBarSeen > 0) { emptied = true; emptyAt = nn; }
		}
		Check(emptied && cb.EmptyReason(0, 1) == EFibEmpty.Lookback && maxNonEmptyAge == 16 && emptyAt - aBarSeen == 17, "T-F03 lookback 8·s_j inclusive, then empty with no fallback (age max " + maxNonEmptyAge + ", empty at " + (emptyAt - aBarSeen) + ")");
		Check(dbg.Any(x => x == "FIB EMPTY tf=15m r=1 reason=Lookback"), "T-F03 FIB EMPTY line on the transition");

		// T-F04 min leg ATR term
		var pass = new FibCore(FibSet(2, 1, 1.5)); var fail = new FibCore(FibSet(2, 1, 10));
		for (int n = 1; n <= 52; n++) { FeedP(pass, 0, n, Tri(n, 5, 100, 110)); FeedP(fail, 0, n, Tri(n, 5, 100, 110)); }
		FibSwingInfo ps; Check(pass.Range(0, 1, out ps) && ps.legAtr >= 1.5 && Near(ps.legAtr, Math.Abs(ps.bPrice - ps.aPrice) / ps.atr), "T-F04 leg >= 1.5·ATR_τ publishes (legAtr = |D| / engine Atr)");
		Check(!fail.Range(0, 1, out ps) && fail.EmptyReason(0, 1) == EFibEmpty.MinLeg, "T-F04 leg below minLegAtr·ATR_τ is empty (MinLeg)");
		var ring = Enumerable.Range(1, 20).Select(i => (double)(21 - i)).ToArray(); var scratch = new double[20];
		Check(FibRange.LegPercentile(ring, 0, 20, 0.5, scratch) == 10 && FibRange.LegPercentile(ring, 0, 20, 0.01, scratch) == 1 && FibRange.LegPercentile(ring, 0, 20, 0.999, scratch) == 20
			&& FibRange.LegPercentile(ring, 5, 20, 0.25, scratch) == 5, "T-F04 percentile rank ceil(p·n), 1-based, ascending");
		var cp = new FibCore(FibSet(2, 1, 10, 0.9)); var info = new List<string>(); cp.info = info.Add;
		for (int n = 1; n <= 52; n++) FeedP(cp, 0, n, Tri(n, 5, 100, 110));
		int hist = cp.RangeHistoryCount(0, 1);
		Check(hist > 0 && hist < 20 && info.Count(x => x == "FIB CALIB warming tf=15m r=1") == 1, "T-F04 history recorded before the leg filter; n < 20 -> FIB CALIB warming once (n=" + hist + ")");
		var cq = new FibCore(FibSet(2, 1, 0, 0.9)); int nq = 0;
		for (int k = 0; k < 30; k++) for (int i = 0; i < 10; i++) FeedP(cq, 0, ++nq, Tri(i, 5, 100, 110));
		Check(cq.RangeHistoryCount(0, 1) >= 20, "T-F04 history fills (n=" + cq.RangeHistoryCount(0, 1) + ")");
		for (int i = 0; i < 10; i++) FeedP(cq, 0, ++nq, Tri(i, 5, 104, 106));
		for (int i = 0; i < 3; i++) FeedP(cq, 0, ++nq, 105);
		Check(cq.EmptyReason(0, 1) == EFibEmpty.MinLeg, "T-F04 percentile threshold refuses a leg below the p-quantile (reason " + cq.EmptyReason(0, 1) + ")");
		cq.OnRoll(FibT0.AddDays(30));
		Check(cq.RangeHistoryCount(0, 1) == 0, "T-F04 leg history restarts at a roll");

		var lv = new List<FibLevel>(); pass.CollectLevels(lv); pass.Range(0, 1, out ps);
		Check(lv.Count == 7 && lv.All(x => x.rangeId == ps.rangeId && x.price == FibRatios.Round(FibRatios.Level(x.ratio, ps.aPrice, ps.bPrice), 0.25)), "T-F05 a range emits the 7 StandardExt levels, tick-rounded");
		var c3 = new FibCore(FibSet(2, 3, 0, 0, 20)); var w3 = new List<string>(); c3.info = w3.Add;
		for (int n = 1; n <= 300; n++) FeedP(c3, 0, n, Tri(n, 12, 100, 130) + Tri(n, 3, 0, 2));
		FibSwingInfo r1, r3; bool b1 = c3.Range(0, 1, out r1), b3 = c3.Range(0, 3, out r3);
		Check(w3.Count(x => x.StartsWith("FIB WARMUP", StringComparison.Ordinal)) == 3 && b1 && b3 && r1.strength == 2 && r3.strength == 8 && r3.lagBars == 8 && r1.rangeId != r3.rangeId,
			"T-F01 three doubling ranges (2/4/8), each with its own engine, rangeId and lag");
	}

	// ---- T-F06: no repaint ----
	static void FibNoRepaintTests()
	{
		var rnd = new Random(20261216); int N = 700; var px = new double[N + 1]; double p = 4000;
		for (int n = 1; n <= N; n++) { p += (rnd.NextDouble() - 0.5) * 6; px[n] = Math.Round(p * 4) / 4; }
		Func<FibCore> mk = () => new FibCore(FibSet(3, 3, 1.0, 0.3));
		var live = mk(); var keys = new string[N + 1];
		for (int n = 1; n <= N; n++) { live.Add(0, n, FibT0.AddMinutes(15 * n), px[n], px[n] + 1.25, px[n] - 1.25, px[n], 100 + n % 7); keys[n] = LevelsKey(live); }
		int bad = 0, nonEmpty = 0; var r2 = new Random(7);
		for (int k = 0; k < 200; k++)
		{
			int T = 1 + r2.Next(N); var c = mk();
			for (int n = 1; n <= T; n++) c.Add(0, n, FibT0.AddMinutes(15 * n), px[n], px[n] + 1.25, px[n] - 1.25, px[n], 100 + n % 7);
			string key = LevelsKey(c); if (key != keys[T]) bad++; if (key.Length > 0) nonEmpty++;
		}
		Check(bad == 0 && nonEmpty > 100, "T-F06 no repaint over 200 random T (mismatches " + bad + ", non-empty " + nonEmpty + ")");
	}

	// ---- T-F07 (FibRthBucket part) ----
	static void FibRthBucketTests()
	{
		var got = new List<FibRthBucket.RthBar>(); var b = new FibRthBucket(); b.closed = got.Add;
		var day = new DateTime(2024, 3, 5);
		for (var t = day.AddHours(-5).AddMinutes(1); t <= day.AddHours(17); t = t.AddMinutes(1)) b.Add(t, day, 100, 101, 99, 100, 1);
		var ends = got.Select(x => x.time.ToString("HH:mm", CultureInfo.InvariantCulture)).ToArray();
		Check(string.Join(",", ends) == "10:30,11:30,12:30,13:30,14:30,15:30,16:00", "T-F07 minute data: RTH-anchored ends 10:30..15:30, 16:00 (" + string.Join(",", ends) + ")");
		Check(got.Count == 7 && got.Take(6).All(x => !x.isShort && Near(x.v, 60)) && got[6].isShort && Near(got[6].v, 30) && got[6].start == day.AddHours(15.5), "T-F07 15:30-16:00 is the short bucket, full hours hold 60 bars");
		var g60 = new Gate0Bucket(60); var gEnds = new List<string>();
		for (var t = day.AddHours(9.5).AddMinutes(1); t <= day.AddHours(16); t = t.AddMinutes(1)) { g60.Add(t, 1, 1, 1, 1, 1); if (g60.PostBar(t)) gEnds.Add(t.ToString("HH:mm", CultureInfo.InvariantCulture)); }
		Check(gEnds[0] == "10:00" && ends[0] == "10:30", "T-F07 differs from the clock-aligned Gate0Bucket(60)");
		got.Clear(); var hd = new DateTime(2024, 11, 29);
		for (var t = hd.AddHours(9.5).AddMinutes(1); t <= hd.AddHours(13); t = t.AddMinutes(1)) b.Add(t, hd, 100, 101, 99, 100, 1);
		b.Add(hd.AddHours(18).AddMinutes(1), hd.AddDays(3), 100, 101, 99, 100, 1);
		Check(got.Count == 4 && got[3].time == hd.AddHours(13) && got[3].isShort && got[2].time == hd.AddHours(12.5), "T-F07 half-day: the open bucket closes at the early close, short");
		got.Clear(); var hb = new DateTime(2024, 7, 3);
		for (var t = hb.AddHours(9.5).AddMinutes(1); t <= hb.AddHours(12.5); t = t.AddMinutes(1)) b.Add(t, hb, 100, 101, 99, 100, 1);
		b.Add(hb.AddHours(18).AddMinutes(1), hb.AddDays(1), 100, 101, 99, 100, 1);
		Check(got.Count == 3 && got.All(x => !x.isShort), "T-F07 early close on a bucket boundary gives no short bucket");
		got.Clear(); var td = new DateTime(2024, 3, 6);
		b.Add(td.AddHours(10).AddSeconds(5), td, 100, 100, 100, 100, 1);
		b.Add(td.AddHours(10.5).AddSeconds(-1), td, 105, 105, 105, 105, 1);
		Check(got.Count == 0, "T-F07 tick data: no close while bars stay in the bucket");
		b.Add(td.AddHours(10.5).AddSeconds(1), td, 90, 90, 90, 90, 1);
		Check(got.Count == 1 && got[0].time == td.AddHours(10.5) && Near(got[0].c, 105) && Near(got[0].l, 100) && !got[0].isShort, "T-F07 tick data: PreBar close at the nominal end, closing bar excluded");
		got.Clear(); b.Add(td.AddHours(11).AddSeconds(3), td, 91, 91, 91, 91, 1); b.Flush();
		Check(got.Count == 1 && got[0].time == td.AddHours(11).AddSeconds(3), "T-F07 data ending early: flushed with the last RTH bar's close time");
		got.Clear(); var rd = new DateTime(2024, 3, 7);
		b.Add(rd.AddHours(9.5).AddMinutes(10), rd, 1, 1, 1, 1, 1); b.Add(rd.AddHours(9.5).AddMinutes(11), rd, 2, 2, 2, 2, 1, true);
		Check(got.Count == 1 && got[0].time == rd.AddHours(9.5).AddMinutes(10), "T-F07 roll: the open bucket is closed before the roll bar");
	}

	// ---- T-F11b: strategy 5m ATR == Gate 0 m_atr5 ----
	static void FibAtr5Tests()
	{
		foreach (bool tickData in new[] { false, true })
		{
			var g = new Gate0Engine { tick = 0.25, mode = EGate0Mode.EventStudy, variant = 1 }; g.Configure();
			var fa = new FibAtr5(true); var rnd = new Random(tickData ? 5 : 3); double p = 4800; int cmp = 0, bad = 0, finite = 0; var s = new DateTime(2024, 3, 4);
			for (int d = 0; d < 8; d++)
			{
				var day = s.AddDays(d); if (day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday) continue;
				bool first = true;
				for (var t = day.AddHours(-5).AddMinutes(1); t <= day.AddHours(16); t = tickData ? t.AddSeconds(17 + rnd.Next(40)) : t.AddMinutes(1))
				{
					double o = p, c = Math.Round((p + (rnd.NextDouble() - 0.5) * 3) * 4) / 4; p = c;
					bool roll = d == 3 && first; first = false;
					double h = Math.Max(o, c) + 0.25, l = Math.Min(o, c) - 0.25;
					g.Bar(new Gate0Bar(t, day, o, h, l, c, 100, roll));
					fa.Bar(t, o, h, l, c, 100, roll);
					cmp++; bool eq = double.IsNaN(g.Atr5) ? double.IsNaN(fa.Value) : g.Atr5 == fa.Value; if (!eq) bad++; if (!double.IsNaN(fa.Value)) finite++;
				}
			}
			Check(bad == 0 && finite > 100, "T-F11b FibAtr5 == Gate0 m_atr5 on the same " + (tickData ? "tick" : "minute") + " bars incl. a roll (" + cmp + " bars, " + bad + " mismatches)");
		}
		var fut = new FibAtr5(true); var stk = new FibAtr5(false); var dd = new DateTime(2024, 3, 4);
		for (int i = 1; i <= 200; i++) { var t = dd.AddHours(9.5).AddMinutes(i); bool roll = i == 151; double off = i >= 151 ? 50 : 0; fut.Bar(t, 100 + off, 101 + off, 99 + off, 100 + off, 1, roll); stk.Bar(t, 100 + off, 101 + off, 99 + off, 100 + off, 1, roll); }
		Check(fut.Value < stk.Value, "T-F11 strategy 5m ATR resets its previous close on a futures roll only (" + fut.Value + " < " + stk.Value + ")");
		Check(!new FibAtr5(true).Bar(dd.AddHours(9.5), 1, 1, 1, 1, 1, false), "T-F11b a 09:30 bar is not RTH (bar-end in (09:30, 16:00])");
	}

	// ---- T-F11 tolerance, T-F12 determinism, T-F13 scores / modes / types / strictness ----
	static void FibClusterTests()
	{
		EFibConfSkip sk;
		Check(Near(FibConfluence.Tolerance(0.30, 4, out sk), 1.2) && sk == EFibConfSkip.None, "T-F11 tol = 0.30 × ATR5, no tick floor");
		Check(double.IsNaN(FibConfluence.Tolerance(0.30, double.NaN, out sk)) && sk == EFibConfSkip.Atr5NaN && double.IsNaN(FibConfluence.Tolerance(0.30, 0, out sk)) && sk == EFibConfSkip.Atr5Zero,
			"T-F11 no clustering while ATR5 is NaN or <= 0");
		var last = EFibConfSkip.None;
		string l1 = FibConfluence.SkipTransition(ref last, EFibConfSkip.Atr5NaN, double.NaN), l2 = FibConfluence.SkipTransition(ref last, EFibConfSkip.Atr5NaN, double.NaN),
			l3 = FibConfluence.SkipTransition(ref last, EFibConfSkip.None, 3.5);
		Check(l1 == "FIB CONF skip reason=Atr5NaN atr5=NaN" && l2 == null && l3 == "FIB CONF skip reason=None atr5=3.5", "T-F11 FIB CONF skip line on transitions only (" + l1 + ")");
		var z = new FibClusterer(); z.Add(100, EFibWitness.FibTf1, 1); z.Add(101.25, EFibWitness.FibTf2, 2);
		int nIn = z.Cluster(1.25, 100), nOut = z.Cluster(1.2, 100);
		Check(nIn == 1 && z.Cluster(1.25, 100) == 1 && z.At(0).tfCount == 2 && Near(z.At(0).lo, 100) && Near(z.At(0).hi, 101.25) && nOut == 2, "T-F11 inclusive boundary: a candidate exactly tol away is inside, beyond it is not");
		Check(z.Cluster(0, 100) == 0, "T-F11 tol 0 never clusters");

		var rnd = new Random(42); var cands = new List<Tuple<double, EFibWitness, long>>();
		for (int i = 0; i < 60; i++) cands.Add(Tuple.Create(4000 + Math.Round(rnd.NextDouble() * 40 * 4) / 4, (EFibWitness)rnd.Next(8), (long)rnd.Next(12)));
		string reference = null; int diff = 0;
		for (int k = 0; k < 100; k++)
		{
			var perm = cands.OrderBy(x => rnd.Next()).ToList(); var cz = new FibClusterer();
			foreach (var x in perm) cz.Add(x.Item1, x.Item2, x.Item3);
			int n = cz.Cluster(1.5, 4020);
			var parts = new List<string>(); for (int i = 0; i < n; i++) { var q = cz.At(i); parts.Add(q.price + "|" + q.lo + "|" + q.hi + "|" + q.tfMask + "|" + q.famMask + "|" + q.nRanges + "|" + q.size); }
			string key = string.Join(";", parts); if (reference == null) reference = key; else if (key != reference) diff++;
		}
		Check(diff == 0, "T-F12 clustering is independent of candidate order (100 permutations)");

		var c = new FibClusterer();
		c.Add(100, EFibWitness.FibTf1, 1); c.Add(100, EFibWitness.FibTf1, 2); c.Add(100.25, EFibWitness.FibTf2, 3); c.Add(100.5, EFibWitness.FibTf3, 4); c.Add(100.5, EFibWitness.FibTf4, 5);
		c.Add(100.25, EFibWitness.VolumeProfile, -1); c.Add(100, EFibWitness.Vwap, 7); c.Add(200, EFibWitness.PriorDay, -1);
		c.Cluster(1.0, 100);
		var top = c.At(0);
		Check(c.ClusterCount == 2 && top.tfCount == 4 && top.famCount == 2 && top.score == 6 && top.nRanges == 5 && top.size == 7 && top.hasFib, "T-F13 tfCount 4 (two ranges of FibTf1 count once), famCount 2, score 6, nRanges 5");
		Check(!c.At(1).hasFib && c.At(1).famCount == 1 && !FibConfluence.Qualifies(c.At(1), EFibConfMode.Any, 1), "T-F13 a cluster without a Fib member never qualifies");
		Check(c.ScoreAt(100.1, 1.0) == 6 && c.ScoreAt(150, 1.0) == 0 && c.ScoreAt(100, 0) == 0, "T-F13 FibScoreAt counts groups within tol without clustering");
		Func<int, int, FibCluster> cl = (tf, fam) => new FibCluster { tfCount = tf, famCount = fam, score = tf + fam, hasFib = tf > 0 };
		Check(FibConfluence.ConfType(2, 0) == EFibConfType.Mtf && FibConfluence.ConfType(1, 1) == EFibConfType.FibFam && FibConfluence.ConfType(3, 2) == EFibConfType.MtfFam
			&& FibConfluence.ConfType(1, 0) == EFibConfType.None && FibConfluence.ConfType(0, 3) == EFibConfType.None, "T-F13 disjoint CONF_MTF / CONF_FIBFAM / CONF_MTF_FAM");
		Check(FibConfluence.Qualifies(cl(2, 0), EFibConfMode.MtfOnly, 2) && !FibConfluence.Qualifies(cl(1, 1), EFibConfMode.MtfOnly, 2)
			&& FibConfluence.Qualifies(cl(1, 1), EFibConfMode.FibPlusFamily, 2) && !FibConfluence.Qualifies(cl(2, 0), EFibConfMode.FibPlusFamily, 2)
			&& FibConfluence.Qualifies(cl(2, 0), EFibConfMode.Any, 2) && FibConfluence.Qualifies(cl(1, 1), EFibConfMode.Any, 2) && !FibConfluence.Qualifies(cl(1, 0), EFibConfMode.Any, 1),
			"T-F13 mode table MtfOnly / FibPlusFamily / Any");
		Check(FibConfluence.Qualifies(cl(2, 1), EFibConfMode.Any, 3) && !FibConfluence.Qualifies(cl(2, 0), EFibConfMode.Any, 3) && !FibConfluence.Qualifies(cl(4, 3), EFibConfMode.Any, 8)
			&& FibConfluence.Qualifies(cl(4, 4), EFibConfMode.Any, 8), "T-F13 FibConfMinScore changes the published set");
		Check(FibConfluence.QualifiesNoFib(cl(0, 2)) && !FibConfluence.QualifiesNoFib(cl(0, 1)) && !FibConfluence.QualifiesNoFib(cl(1, 3)), "T-F13 CONF_NOFIB: witness-only clusters with famCount >= 2");
		Check(FibConfluence.Near(106, 100, 6, 1) && !FibConfluence.Near(106.25, 100, 6, 1) && FibConfluence.Near(94, 100, 6, 1) && !FibConfluence.Near(100, 100, 6, double.NaN),
			"T-F13 FibNearAtr: inclusive at nearAtr·ATR5, nothing near while ATR5 is unusable");
	}

	static FibHostFacts Facts(bool regular, EGate0BarUnit unit, long size)
	{
		return new FibHostFacts
		{
			data1Regular = regular, data1Unit = unit, data1Size = size, data1Label = unit + (regular ? " Regular" : " Other"), htfStreams = new[] { 2, 3, 4, 5 },
			streams = new[] { new FibStreamFacts(2, true, EFibTfUnit.Minute, 15), new FibStreamFacts(3, true, EFibTfUnit.Minute, 30), new FibStreamFacts(4, true, EFibTfUnit.Day, 1), new FibStreamFacts(5, true, EFibTfUnit.Hour, 1) },
			nonFibGroups = 1 << (int)EFibWitness.Vwap
		};
	}
	// ---- core part of T-F24 / T-F11b: FibConfig.Validate and the MtfOnly Warning ----
	static void FibConfigTests()
	{
		var cfg = new FibConfig { enabled = true };
		Check(cfg.stream1 == 2 && cfg.stream2 == 3 && cfg.stream3 == 4 && cfg.pivot == 20 && cfg.ranges == 3 && cfg.lookMult == 8 && cfg.minLegAtr == 1.5 && cfg.minLegPctl == 0
			&& cfg.ratioSet == EFibRatioSet.StandardExt && cfg.ratioMask == 0 && cfg.mode == EFibConfMode.Any && cfg.tolAtr == 0.30 && cfg.minScore == 2 && cfg.nearAtr == 6.0
			&& cfg.witnessVp && cfg.witnessVwap && cfg.witnessPriorDay && !cfg.witnessDvp && cfg.legCalibN == 50, "FibConfig defaults = spec §10.2");
		Check(new FibConfig { enabled = false, pivot = -1 }.Validate(null) == null, "a disabled FibConfig is never validated");
		Check(cfg.Validate(Facts(true, EGate0BarUnit.Minute, 1)) == null && cfg.Validate(Facts(true, EGate0BarUnit.Tick, 1)) == null && cfg.Validate(Facts(true, EGate0BarUnit.Second, 30)) == null,
			"T-F24/P-32 Data1 Tick 1, Second 30, Regular Minute 1 accepted");
		foreach (var bad in new[] { Tuple.Create(EGate0BarUnit.Minute, 5L), Tuple.Create(EGate0BarUnit.Minute, 15L), Tuple.Create(EGate0BarUnit.Other, 1L), Tuple.Create(EGate0BarUnit.Second, 7L) })
		{
			var sink = new List<string>(); bool threw = false; string msg = "";
			try { cfg.Check(Facts(true, bad.Item1, bad.Item2), sink.Add, null); } catch (FibConfigException ex) { threw = true; msg = ex.Message; }
			Check(threw && sink.Count == 1 && sink[0] == msg && msg.StartsWith(FibConfig.Data1Message, StringComparison.Ordinal), "T-F11b/P-32 Data1 " + bad.Item1 + " " + bad.Item2 + " refused: Error line, then the named exception");
		}
		Check(cfg.Validate(Facts(false, EGate0BarUnit.Minute, 1)) != null, "P-32 non-Regular Minute 1 Data1 refused");
		Func<Action<FibConfig>, string> v = mod => { var c = new FibConfig { enabled = true }; mod(c); return c.Validate(Facts(true, EGate0BarUnit.Minute, 1)); };
		Check(v(c => c.stream1 = 0) == FibConfig.Stream1Required, "rev 1.5.4 FibStream1 = 0 refused with the spec message");
		Check(v(c => c.stream2 = 0) == null && v(c => { c.stream2 = 0; c.stream3 = 0; }) == null, "rev 1.5.4 FibStream2/3 = 0 turn a slot off");
		Check(new FibConfig { stream2 = 0 }.ActiveSlots == 2 && new FibConfig { stream2 = 0, stream3 = 0 }.ActiveSlots == 1 && new FibConfig().Stream(1) == 3, "direct mapping FibStreamN -> slot N; active slot count");
		Check(v(c => c.stream3 = 6) != null && v(c => c.stream3 = 6).Contains("not listed in HtfStreams"), "a stream not in HtfStreams is refused");
		Check(v(c => c.stream3 = 2).Contains("used by another Fib stream"), "a duplicate stream number is refused");
		Check(v(c => c.stream2 = 1).Contains("FibStream2=1"), "Data1 is never a Fib slot");
		var f60 = Facts(true, EGate0BarUnit.Minute, 1); f60.streams = new[] { new FibStreamFacts(2, true, EFibTfUnit.Minute, 60), new FibStreamFacts(3, true, EFibTfUnit.Hour, 1), new FibStreamFacts(4, true, EFibTfUnit.Day, 1) };
		Check(new FibConfig { enabled = true }.Validate(f60).Contains(FibConfig.DuplicateTimeframe), "N-R4-4 Minute 60 and Hour 1 are the same timeframe");
		var f5 = Facts(true, EGate0BarUnit.Minute, 1); f5.streams = new[] { new FibStreamFacts(2, true, EFibTfUnit.Minute, 5), new FibStreamFacts(3, false, EFibTfUnit.Minute, 30), new FibStreamFacts(4, true, EFibTfUnit.Other, 1) };
		string e5 = new FibConfig { enabled = true }.Validate(f5);
		Check(e5.Contains("FibStream1=2 must be a Regular stream") && e5.Contains("FibStream2=3 must be a Regular stream") && e5.Contains("FibStream3=4 must be a Regular stream"), "slot resolution: Regular, Minute >= 15, Hour or Day; every violation in one line");
		Check(v(c => c.minScore = 2) == null && v(c => c.minScore = 8) == null && v(c => c.minScore = 1) != null && v(c => c.minScore = 9) != null, "P-30 FibConfMinScore 2 and 8 accepted, 1 and 9 refused");
		Check(v(c => c.pivot = 1) != null && v(c => c.pivot = 101) != null && v(c => c.ranges = 0) != null && v(c => c.ranges = 5) != null && v(c => c.lookMult = 1) != null && v(c => c.lookMult = 21) != null
			&& v(c => c.minLegAtr = -0.1) != null && v(c => c.minLegPctl = 1) != null && v(c => c.minLegPctl = -0.01) != null && v(c => c.minLegPctl = 0.99) == null
			&& v(c => c.tolAtr = 0) != null && v(c => c.tolAtr = 1.01) != null && v(c => c.tolAtr = 1) == null && v(c => c.nearAtr = 0) != null, "§10.2 out-of-range values refused (no clamping); FibMinLegPctl is a fraction 0 <= x < 1");
		Check(v(c => c.ratioSet = EFibRatioSet.Custom) != null && v(c => { c.ratioSet = EFibRatioSet.Custom; c.ratioMask = 1 << 10; }) != null && v(c => { c.ratioSet = EFibRatioSet.Custom; c.ratioMask = 5; }) == null
			&& v(c => c.ratioMask = 1 << 12) == null, "T-F05 Custom mask 0 / undefined bits refused; the mask is read only when Custom");
		var noFam = Facts(true, EGate0BarUnit.Minute, 1); noFam.nonFibGroups = 0;
		Check(new FibConfig { enabled = true, mode = EFibConfMode.FibPlusFamily }.Validate(noFam).Contains(FibConfig.NoNonFibGroup) && new FibConfig { enabled = true, mode = EFibConfMode.Any }.Validate(noFam) == null,
			"FibPlusFamily without a non-Fib witness group refused");
		var warn = new List<string>();
		new FibConfig { enabled = true, mode = EFibConfMode.MtfOnly, stream2 = 0, stream3 = 0 }.Check(Facts(true, EGate0BarUnit.Minute, 1), null, warn.Add);
		new FibConfig { enabled = true, mode = EFibConfMode.MtfOnly, stream3 = 0 }.Check(Facts(true, EGate0BarUnit.Minute, 1), null, warn.Add);
		Check(warn.Count == 1 && warn[0] == "FIB WARN mode=MtfOnly activeSlots=1 : fewer than 2 active Fib slots, no cluster can qualify", "rev 1.5.5 MtfOnly with < 2 active slots: one startup Warning, no throw");
		var cs = new FibConfig { ratioSet = EFibRatioSet.Core }.CoreSettings(0.25, EPivotTieRule.LeftInclusive, new[] { "15m", "30m", "D" });
		Check(cs.ratioMask == FibRatios.Mask(EFibRatioSet.Core, 0) && cs.SlotCount == 3 && cs.tieRule == EPivotTieRule.LeftInclusive && new FibCore(cs).SlotCount == 3, "FibConfig -> core settings");
	}
	// ---- G0-F PR-F3 §5.1.2: FibWitnessList (the strategy host's witness hook list) ----
	static void FibWitnessTests()
	{
		var w = new FibWitnessList { tick = 0.25 };
		Check(w.Add(EFibWitness.Vwap, 4000.13) && w.Price(0) == 4000.25 && w.Group(0) == EFibWitness.Vwap, "F3 witness rounded to the tick (§1.2)");
		Check(!w.Add(EFibWitness.Vwap, double.NaN) && !w.Add(EFibWitness.PriorDay, 0) && !w.Add(EFibWitness.PriorDay, -1) && !w.Add(EFibWitness.Dvp, double.PositiveInfinity) && w.Count == 1,
			"F3 NaN, 0 (not seen yet), <= 0 and infinite witnesses skipped");
		Check(!w.Add(EFibWitness.FibTf1, 4000) && !w.Add(EFibWitness.FibTf4, 4000) && !w.Add((EFibWitness)99, 4000) && w.Count == 1, "F3 Fib groups and undefined groups are not witnesses");
		for (int i = 0; i < 40; i++) w.Add(EFibWitness.VolumeProfile, 4100 + i);
		Check(w.Count == 41 && w.GroupMask == ((1 << (int)EFibWitness.Vwap) | (1 << (int)EFibWitness.VolumeProfile)), "F3 list grows past its initial capacity; group mask");
		Check(w.RemoveGroup(EFibWitness.VolumeProfile) == 40 && w.Count == 1 && w.Price(0) == 4000.25, "F3 RemoveGroup (futures base replaces the VP entries)");
		var a = new FibWitnessList { tick = 0.25 }; var b = new FibWitnessList { tick = 0.25 };
		a.Add(EFibWitness.PriorDay, 4010); a.Add(EFibWitness.Vwap, 4005.1);
		Check(!a.SameAs(b), "F3 SameAs: different counts differ");
		b.CopyFrom(a);
		Check(a.SameAs(b) && b.Count == 2 && b.Price(1) == 4005.0, "F3 CopyFrom / SameAs on rounded entries");
		b.Clear(); b.Add(EFibWitness.PriorDay, 4010); b.Add(EFibWitness.Vwap, 4005.05);
		Check(a.SameAs(b), "F3 a witness move inside one tick is the same rounded set (no re-cluster)");
		b.Clear(); b.Add(EFibWitness.Vwap, 4005.1); b.Add(EFibWitness.PriorDay, 4010);
		Check(!a.SameAs(b), "F3 SameAs is order-sensitive (the hook adds in a fixed order)");
		var raw = new FibWitnessList();
		Check(raw.Add(EFibWitness.Dvp, 4000.13) && raw.Price(0) == 4000.13, "F3 tick 0 leaves prices unrounded");
	}
}
