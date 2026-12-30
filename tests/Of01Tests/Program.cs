using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PowerLanguage.Function;
using OF = Extracted.OrderFlow;

class Program
{
	static int s_pass, s_fail;
	const double T = 0.25;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-9) { return !double.IsNaN(a) && !double.IsNaN(b) && Math.Abs(a - b) <= eps; }
	static string Src() { return File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_OF_01_StackedImbalanceRetest.Strategy.CS"))); }
	static string Code() { return Regex.Replace(Src(), @"//[^\n]*", ""); }

	// GX spec rev 1.3 / 1.4 §4.14.4 (tick rounding phase 2): the limit entry rounded the harder way, StopOk on the rounded structural AND the rounded
	// band / floor stop before proposeSize (tick-relative 1e-6 x tick), orderTick() for order prices and the CFG tick fields. RoundDown / RoundUp stay until phase 4.
	static void TestTickPhase2()
	{
		Check(_Of01Rules.StopOk(1, 5000, 4999.75, 0.25) && _Of01Rules.StopOk(-1, 5000, 5000.25, 0.25), "tick p2: StopOk ES passes exactly 1 tick beyond the entry, long and short");
		Check(!_Of01Rules.StopOk(1, 5000, 5000, 0.25) && !_Of01Rules.StopOk(1, 5000, 5000.25, 0.25) && !_Of01Rules.StopOk(-1, 5000, 5000, 0.25) && !_Of01Rules.StopOk(-1, 5000, 4999.75, 0.25) && !_Of01Rules.StopOk(1, 5000, double.NaN, 0.25),
			"tick p2: StopOk ES fails on or across the entry (and NaN), long and short");
		Check(_Of01Rules.StopOk(1, 100, 99.99, 0.01) && !_Of01Rules.StopOk(1, 100, 99.995, 0.01) && _Of01Rules.StopOk(1, 1, 0.99999999, 1e-8) && !_Of01Rules.StopOk(1, 1, 0.999999995, 1e-8) && !_Of01Rules.StopOk(1, 1, 0.9999999905, 1e-8) && !_Of01Rules.StopOk(-1, 1, 1.0000000095, 1e-8),
			"tick p2: StopOk on a 0.01 and a 1e-8 tick: 1 tick passes, half a tick and 0.95 tick fail (tick-relative tolerance; an absolute 1e-9 would pass 0.95 tick)");
		Check(_Of01Rules.RiskCt(1, 5000, 4999.75, 50) == "12.5" && _Of01Rules.RiskCt(-1, 5000, 5000.25, 50) == "12.5" && _Of01Rules.RiskCt(1, 5000, 5000, 50) == "n/a: stop on or across the entry"
			&& _Of01Rules.RiskCt(-1, 5000, 4999.75, 50) == "n/a: stop on or across the entry" && _Of01Rules.RiskCt(1, 5000, double.NaN, 50) == "n/a: no stop" && _Of01Rules.RiskCt(1, 5000, 4999, 0) == "n/a: no big point value",
			"tick p2 skip-log rule: RiskCt gives risk$/ct at a rounded stop, else n/a with the reason");
		string c = Code();
		Check(c.Contains("+ \") rule(StopOk on the rounded \" + (!_Of01Rules.StopOk(s, entry, structural, tick) ? \"structural\" : \"band / floor\") + \" stop") && c.Contains("_Of01Rules.RiskCt(s, entry, stop, bpv()) + \") structuralRisk$/ct(\" + _Of01Rules.RiskCt(s, entry, structural, bpv())"),
			"tick p2 skip-log rule: the invalid-stop line names the failed StopOk rule and risk$/ct at both rounded stops");
		Check(c.Contains("rule(Band: the structural stop beyond the entry) risk$/ct(\"") && c.Contains("+ _Of01Rules.RiskCt(s, entry, structural, bpv()) + \")\");")
			&& c.Contains("+ \") riskPerContract$(\" + _Of01Rules.RiskCt(z.Side, z.Entry, z.Stop, bpv()) + \")") && !c.Contains("double riskPer ="),
			"tick p2 skip-log rule: the Band invalid-stop and risk-budget lines print risk$/ct through RiskCt (n/a for a NaN or wrong-side stop), never a plain number");
		int plan = c.IndexOf("private bool plan(Of01Zone z, double tick)", StringComparison.Ordinal);
		int s = c.IndexOf("_Of01Rules.StopOk(s, entry, structural, tick)", plan, StringComparison.Ordinal), w = c.IndexOf("_Of01Rules.StopOk(s, entry, stop, tick)", plan, StringComparison.Ordinal);
		int t1 = c.IndexOf("double t1;", plan, StringComparison.Ordinal), ps = c.IndexOf("int q = proposeSize(z.Side, z.Entry, z.Stop, z.Stop);", StringComparison.Ordinal);
		Check(plan > 0 && s > plan && w > s && t1 > w && c.IndexOf("if (!z.Planned && !plan(z, tick)) return 0;", StringComparison.Ordinal) < ps,
			"tick p2: plan() runs StopOk on the rounded STRUCTURAL stop and the rounded band / floor stop (invalid-stop) before the target and before proposeSize");
		Check(c.Contains("return planFail(z, \"invalid-stop\", \"entry(\" + _Of01Rules.Num(entry) + \") structuralStop(\"") && c.Contains("risk$/ct("), "tick p2: the StopOk failure keeps the invalid-stop reason and logs risk$/ct");
		Check(c.Contains("double entry = kMode ? Bars.Close[0] : roundPx(EPriceRole.LimitEntry, s > 0, _Of01Rules.EntryEdge(s, z.Lo, z.Hi));"), "tick p2: the limit entry (zone edge) is rounded the harder way; variant K plans at the close");
		Check(!c.Contains("tickSize()") && c.Contains("double tick = orderTick();") && c.Contains("+ \")\" + tickCfgFields() + \" roll(\""), "tick p2: order prices use orderTick() (MinMove / PriceScale) and the CFG line carries tick(t) tickDp(d)");
		Check(c.Contains("public static double RoundDown(double px, double tick)") && c.Contains("public static double RoundUp(double px, double tick)"), "tick p2: OF-01 RoundDown / RoundUp stay until phase 4");
	}

	static int Main()
	{
		TestLadderAndImbalances();
		TestT6CrossCheck();
		TestStacksFiltersBuckets();
		TestZoneArmAndFirstTest();
		TestZoneLifeContextEscape();
		TestStopBandFloor();
		TestTargets();
		TestTrailAndWarnings();
		TestVariantK();
		TestWindowNewsCapsLayout();
		TestValidation();
		TestGx();
		TestBuildVolumeOn();
		TestSourceWiring();
		TestHeader17();
		TestTimeSpanFormatsAndNoAdds();
		TestD2();
		TestTickPhase2();
		Console.WriteLine("Of01Tests: " + s_pass + " passed, " + s_fail + " failed");
		return s_fail == 0 ? 0 : 1;
	}

	// {price, bid, ask} rows as FootprintBar.Rows() returns them
	static List<double[]> Rows(params double[] v)
	{
		var res = new List<double[]>();
		for (int i = 0; i + 2 < v.Length; i += 3) res.Add(new[] { v[i], v[i + 1], v[i + 2] });
		return res;
	}

	static Of01Ladder Lad(List<double[]> rows, int quality = 1)
	{
		var l = new Of01Ladder();
		l.AddBar(100, 101, 99, 100.5, new DateTime(2024, 3, 5, 10, 30, 0), rows, T, quality);
		return l;
	}

	// ---- O1. Summed zone-TF footprint and the diagonal rule (spec 06 §2, §3) ----
	static void TestLadderAndImbalances()
	{
		var a = Rows(100, 3, 0, 100.25, 3, 5, 100.5, 3, 5, 100.75, 3, 5);
		var b = Rows(100, 0, 0, 100.25, 0, 20, 100.5, 0, 20, 100.75, 0, 20);
		var alone = Lad(a);
		Check(_Of01Rules.Imbalances(alone, 3.0, 1).Count == 0, "O1 5m bar A alone: ask 5 < 3 x bid 3 on the diagonal, no imbalance");
		var sum = new Of01Ladder();
		sum.AddBar(100, 100.75, 100, 100.5, new DateTime(2024, 3, 5, 10, 5, 0), a, T, 1);
		sum.AddBar(100.5, 100.75, 100, 100.75, new DateTime(2024, 3, 5, 10, 10, 0), b, T, 0);
		Check(sum.Parts == 2 && sum.WorstQuality == 1 && Near(sum.Ask(sum.Row(100.5)), 25) && Near(sum.Bid(sum.Row(100.25)), 3), "O1 AddBar sums bid / ask per price and keeps the worst quality");
		Check(Near(sum.Open, 100) && Near(sum.High, 100.75) && Near(sum.Low, 100) && Near(sum.Close, 100.75) && sum.End == new DateTime(2024, 3, 5, 10, 10, 0), "O1 summed OHLC and end time");
		var imbs = _Of01Rules.Imbalances(sum, 3.0, 1);
		var st = _Of01Rules.Stacks(imbs, T, 3, 3);
		Check(st.Count == 1 && st[0].Side == 1 && Near(st[0].Lo, 100.25) && Near(st[0].Hi, 100.75) && st[0].Count == 3, "O1 a stack visible only in the summed 30m footprint becomes one buying zone [100.25, 100.75]");
		Check(_Of01Rules.Imbalances(sum, 2.0, 1).Count == imbs.Count, "O1 ratio is floored at 3.0 (engine floor)");
		// ask exactly 3 x the diagonal bid counts (>=); minVol floors at 1
		var eq = Lad(Rows(100, 2, 0, 100.25, 0, 6));
		Check(_Of01Rules.Imbalances(eq, 3.0, 1).Count == 1, "O1 ask = 3 x diagonal bid is an imbalance (>=)");
		var zeroDiag = Lad(Rows(100, 0, 0, 100.25, 0, 1));
		Check(_Of01Rules.Imbalances(zeroDiag, 3.0, 0).Count == 1, "O1 zero diagonal inside the ladder counts; minVol floored at 1 still passes ask 1");
		Check(_Of01Rules.Imbalances(Lad(Rows(100.25, 0, 9)), 3.0, 1).Count == 0, "O1 ladder edge: a missing diagonal level never counts");
		// sell: bid[p] >= 3 x ask[p + tick]
		var sell = Lad(Rows(100, 12, 0, 100.25, 0, 4));
		var si = _Of01Rules.Imbalances(sell, 3.0, 1);
		Check(si.Count == 1 && si[0].Side == -1 && Near(si[0].Price, 100), "O1 sell imbalance: bid 12 >= 3 x ask 4 one tick higher");
		var broken = new Of01Ladder();
		broken.AddBar(1, 2, 0, 1, DateTime.MinValue, Rows(100, 1, 1), T, 0);
		broken.AddBar(1, 2, 0, 1, DateTime.MinValue, null, T, 0);
		Check(!broken.HasLadder && broken.WorstQuality == 4, "O1 a part with no footprint breaks the summed ladder (Unknown quality: no zones)");
		broken.Clear();
		Check(broken.Parts == 0 && !broken.Broken && broken.Rows.Count == 0, "O1 Clear resets the bucket");
	}

	// ---- O2. T6: the strategy-local summed ladder finds the same stacks as the F-OF engine on one bar ----
	static void TestT6CrossCheck()
	{
		var rnd = new Random(606);
		int same = 0, cases = 300, withStack = 0;
		for (int n = 0; n < cases; n++)
		{
			var fp = new OF.FootprintBar { Tick = T, Source = OF.FlowSource.Quote, Quality = OF.FlowQuality.High };
			int levels = 4 + rnd.Next(10);
			for (int k = 0; k < levels; k++)
			{
				double px = 100 + k * T;
				int bid = rnd.Next(4) == 0 ? 0 : rnd.Next(1, 30), ask = rnd.Next(4) == 0 ? 0 : rnd.Next(1, 30);
				if (rnd.Next(3) == 0) ask *= 6;
				if (rnd.Next(3) == 0) bid *= 6;
				if (bid > 0) fp.add(px, bid, OF.Side.Sell);
				if (ask > 0) fp.add(px, ask, OF.Side.Buy);
			}
			if (!fp.HasLadder) { same++; continue; }
			var eng = OF.Stacked(fp, 3.0, 1, 3, false);
			var lad = new Of01Ladder();
			lad.AddBar(0, 0, 0, 0, DateTime.MinValue, fp.Rows(), T, 1);
			var mine = _Of01Rules.Stacks(_Of01Rules.Imbalances(lad, 3.0, 1), T, 3, 3);
			bool ok = eng.Runs.Count == mine.Count;
			for (int i = 0; ok && i < mine.Count; i++)
				ok = Near(eng.Runs[i][0], mine[i].Lo) && Near(eng.Runs[i][1], mine[i].Hi) && (int)eng.Runs[i][2] == mine[i].Count && Math.Sign(eng.Runs[i][3]) == mine[i].Side;
			if (ok) same++;
			if (mine.Count > 0) withStack++;
		}
		Check(same == cases, "O2 T6 cross-check: Of01Ladder + _Of01Rules.Stacks == _OrderFlow.Stacked on " + same + "/" + cases + " random one-bar footprints");
		Check(withStack >= 20, "O2 T6 cross-check exercised stacked cases (" + withStack + ")");
	}

	// ---- O3. Separate runs, MinStack, volume floor, close location, Globex buckets ----
	static void TestStacksFiltersBuckets()
	{
		var imbs = new List<Of01Imb>();
		foreach (double p in new[] { 100.0, 100.25, 100.5, 101.0, 101.25, 101.5, 101.75 }) imbs.Add(new Of01Imb(p, +1, (long)Math.Round(p / T)));
		imbs.Add(new Of01Imb(99.0, -1, (long)Math.Round(99.0 / T)));
		var st = _Of01Rules.Stacks(imbs, T, 3, 3);
		Check(st.Count == 2 && Near(st[0].Lo, 100) && Near(st[0].Hi, 100.5) && Near(st[1].Lo, 101) && st[1].Count == 4, "O3 each separate run of >= 3 is its own zone (spec 06 §4 item 2)");
		Check(_Of01Rules.Stacks(imbs, T, 4, 4).Count == 1, "O3 MinStack 4 keeps only the 4-level run");
		Check(_Of01Rules.Stacks(imbs, T, 2, 2).Count == 2, "O3 MinStack floors at 3");
		Check(_Of01Rules.Clusters(imbs, T, 1, 1).Count == 3, "O3 trail clusters include a lone imbalance");
		Check(_Of01Rules.HasStack(st, +1) && !_Of01Rules.HasStack(st, -1), "O3 HasStack by side");
		var v = Lad(Rows(100, 5, 5, 100.25, 10, 10, 100.5, 15, 15, 100.75, 20, 20, 101, 25, 25));
		Check(Near(_Of01Rules.RowVolumePercentile(v, 0.70), 40), "O3 70th percentile of row volumes {10..50} = 40");
		var top = new Of01Run { LoRow = v.Row(100.75), HiRow = v.Row(101), Side = 1, Count = 2 };
		var mid = new Of01Run { LoRow = v.Row(100.5), HiRow = v.Row(101), Side = 1, Count = 3 };
		Check(_Of01Rules.VolFloorOk(v, top, 0.70) && !_Of01Rules.VolFloorOk(v, mid, 0.70) && _Of01Rules.VolFloorOk(v, mid, 0), "O3 VolFloorPct 0.70 (fraction) needs every stack row >= the percentile; 0 = off");
		Check(_Of01Rules.CloseLocationOk(+1, 110, 100, 107, 0.3) && !_Of01Rules.CloseLocationOk(+1, 110, 100, 106.9, 0.3) && _Of01Rules.CloseLocationOk(+1, 110, 100, 100, 0), "O3 CloseTopFrac 0.30 variant: close in the top 30%; 0 = off");
		Check(_Of01Rules.CloseLocationOk(-1, 110, 100, 103, 0.3) && !_Of01Rules.CloseLocationOk(-1, 110, 100, 103.1, 0.3), "O3 short close location mirror");
		DateTime d = new DateTime(2024, 3, 5);
		Check(_Of01Rules.BucketStart(d.AddHours(10).AddMinutes(5), 30) == d.AddHours(10) && _Of01Rules.BucketStart(d.AddHours(10).AddMinutes(30), 30) == d.AddHours(10)
			&& _Of01Rules.BucketStart(d.AddHours(10).AddMinutes(35), 30) == d.AddHours(10).AddMinutes(30), "O3 5m closes 10:05..10:30 form the 10:00 30m bucket (:00/:30 aligned)");
		Check(_Of01Rules.IsBucketEnd(d.AddHours(10).AddMinutes(30), 30) && !_Of01Rules.IsBucketEnd(d.AddHours(10).AddMinutes(25), 30) && _Of01Rules.IsBucketEnd(d.AddHours(18), 30), "O3 bucket ends on :00 / :30 closes");
		Check(_Of01Rules.BucketStart(d.AddMinutes(5), 30) == d && _Of01Rules.BucketStart(d.AddDays(1), 30) == d.AddHours(23).AddMinutes(30), "O3 midnight buckets");
		var atr = new Of01Atr(3);
		atr.Add(10, 8, 9); atr.Add(11, 9, 10);
		Check(double.IsNaN(atr.Value), "O3 ATR14(zone TF) warm-up is NaN");
		atr.Add(12, 10, 11);
		Check(Near(atr.Value, 2), "O3 ATR seed = mean true range");
		atr.Add(16, 12, 15);
		Check(Near(atr.Value, (2.0 * 2 + 5) / 3), "O3 Wilder ATR update with the previous close");
	}

	// ---- O4. Arm after a move away, first test only (spec 06 §4 items 3-5; batch-1 plan OF-01 unit tests) ----
	static void TestZoneArmAndFirstTest()
	{
		var z = new Of01Zone { Side = +1, Lo = 100, Hi = 101 };
		Check(!z.StepAway(102, 100.75, 1) && z.AwayCount == 0, "O4 a zone-TF bar overlapping the zone is not away");
		Check(z.StepAway(103, 101.25, 1) && z.Armed && z.AwayCount == 1, "O4 one whole zone-TF bar above the zone arms it (MinAwayBars 1)");
		var z2 = new Of01Zone { Side = +1, Lo = 100, Hi = 101 };
		Check(!z2.StepAway(103, 101.25, 2) && !z2.StepAway(103, 100.5, 2) && z2.AwayCount == 0 && !z2.StepAway(103, 101.5, 2) && z2.StepAway(104, 102, 2), "O4 MinAwayBars 2 counts consecutive whole bars (an overlapping bar resets)");
		var zs = new Of01Zone { Side = -1, Lo = 100, Hi = 101 };
		Check(zs.StepAway(99.75, 98, 1), "O4 short zone arms on a whole bar below it");

		z.LimitSent = true;
		Check(z.Test(101.5, 100.75, true, false) == EOf01Test.Working && z.Spent, "O4 limit working on the test bar: TEST filled-or-not, zone spent");
		Check(z.Test(101.5, 100.5, true, false) == EOf01Test.None, "O4 a spent zone is never tested again (first test only)");
		var m = new Of01Zone { Side = +1, Lo = 100, Hi = 101, Armed = true };
		Check(m.Test(101.5, 100.9, true, false) == EOf01Test.MissedNoOrder && m.Spent, "O4 no limit on the previous bar: missed-no-order, still spent");
		var e = new Of01Zone { Side = +1, Lo = 100, Hi = 101, Armed = true, LimitSent = true };
		Check(e.Test(101.5, 100.9, false, false) == EOf01Test.OutsideRth && e.Spent, "O4 ETH test spends the zone (no entry)");
		var k = new Of01Zone { Side = +1, Lo = 100, Hi = 101, Armed = true };
		Check(k.Test(101.5, 100.9, true, true) == EOf01Test.KWatch && k.KWatch && !k.Spent && k.KBars == 0, "O4 variant K: the RTH first test opens the aggression watch");
		Check(k.Test(101.5, 100.9, true, true) == EOf01Test.None, "O4 variant K watch is not re-tested");
		var u = new Of01Zone { Side = +1, Lo = 100, Hi = 101 };
		Check(u.Test(101, 100.5, true, false) == EOf01Test.None && !u.Spent, "O4 an unarmed zone is not tested");
		var n = new Of01Zone { Side = +1, Lo = 100, Hi = 101, Armed = true, LimitSent = true };
		Check(n.Test(102, 101.25, true, false) == EOf01Test.None && !n.LimitSent && !n.Spent, "O4 no touch: LimitSent is cleared (re-sent next bar)");
		var s = new Of01Zone { Side = -1, Lo = 100, Hi = 101, Armed = true, LimitSent = true };
		Check(s.Test(100, 99, true, false) == EOf01Test.Working, "O4 short test: high >= zone lo (SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11))");
		z = new Of01Zone { Side = +1, Lo = 100, Hi = 101 };
		z.Track(103, 100); z.Track(102, 100);
		Check(Near(z.Extreme, 103), "O4 drive extreme is the highest high since the zone bar");
	}

	// ---- O5. Zone life, sliced, stale, context, escape ----
	static void TestZoneLifeContextEscape()
	{
		Check(_Of01Rules.ZoneExpired(5, 5) && !_Of01Rules.ZoneExpired(4, 5), "O5 ZoneMaxSessions 5: expired after 5 sessions");
		Check(_Of01Rules.ZoneStale(61, 60) && !_Of01Rules.ZoneStale(60, 60) && !_Of01Rules.ZoneStale(1e6, 0), "O5 ZoneMaxAgeMinutes (0 = off)");
		Check(_Of01Rules.SlicedClose(+1, 99.5, 100, 101, T) && !_Of01Rules.SlicedClose(+1, 99.75, 100, 101, T), "O5 long zone sliced by a close more than a tick below its low");
		Check(_Of01Rules.SlicedClose(-1, 101.5, 100, 101, T) && !_Of01Rules.SlicedClose(-1, 101.25, 100, 101, T), "O5 short sliced mirror");
		Check(_Of01Rules.ContextOk(+1, 106, 100, 4, 1.5) && !_Of01Rules.ContextOk(+1, 105.9, 100, 4, 1.5) && _Of01Rules.ContextOk(-1, 94, 100, 4, 1.5) && !_Of01Rules.ContextOk(+1, 106, 100, double.NaN, 1.5), "O5 OneWayMove context: >= 1.5 x ATR14(zone TF)");
		Check(_Of01Rules.EscapeOk(+1, 105, 106, 104.75, 100, null, null) && !_Of01Rules.EscapeOk(+1, 102, 103, 104.75, 100, new List<double>(), new List<double>()), "O5 escape filter: a long zone above VAH escapes, one inside value does not");
		Check(_Of01Rules.EscapeOk(+1, 102, 103, 104.75, 100, new List<double> { 102.5 }, new List<double> { 102.75 }), "O5 escape filter: an LVN overlap counts");
		Check(_Of01Rules.EscapeOk(-1, 98, 99.75, 104.75, 100, null, null), "O5 escape filter: a short zone below VAL escapes");
	}

	// ---- O6. Stop, Dale stop band, cost floor (spec 06 §4 item 6, §5) ----
	static void TestStopBandFloor()
	{
		Check(Near(_Of01Rules.StructuralStop(+1, 100, 101, 1, T), 99.75) && Near(_Of01Rules.StructuralStop(-1, 100, 101, 1, T), 101.25), "O6 structural stop = zone lo - 1 tick (short: zone hi + 1 tick)");
		double s;
		Check(_Of01Rules.Band(+1, 101, 99.75, 10, 0.10, 0.20, EOf01BandMode.Skip, 0, T, out s) == EOf01Band.Ok && Near(s, 99.75), "O6 d 1.25 inside [1, 2] = 10-20% of daily ATR 10: stop unchanged");
		Check(_Of01Rules.Band(+1, 101, 100.5, 10, 0.10, 0.20, EOf01BandMode.Skip, 0, T, out s) == EOf01Band.SkipTight && double.IsNaN(s), "O6 too tight + Skip: skip");
		Check(_Of01Rules.Band(+1, 101, 100.5, 10, 0.10, 0.20, EOf01BandMode.ClampFixed, 0, T, out s) == EOf01Band.ClampTight && Near(s, 100), "O6 too tight + ClampFixed: widened to the band floor");
		Check(_Of01Rules.Band(+1, 101, 98, 10, 0.10, 0.20, EOf01BandMode.Skip, 0, T, out s) == EOf01Band.SkipWide, "O6 too wide + Skip: skip");
		Check(_Of01Rules.Band(+1, 101, 98, 10, 0.10, 0.20, EOf01BandMode.ClampFixed, 0, T, out s) == EOf01Band.ClampWide && Near(s, 99), "O6 too wide + ClampFixed: tightened to the band ceiling");
		Check(_Of01Rules.Band(+1, 101, 99.75, 10, 0.10, 0.20, EOf01BandMode.ClampFixed, 1.5, T, out s) == EOf01Band.Ok && Near(s, 99.5), "O6 cost floor is an absolute minimum: d 1.25 widened to 1.5");
		Check(_Of01Rules.Band(+1, 101, 99.75, 10, 0.10, 0.20, EOf01BandMode.ClampFixed, 2.5, T, out s) == EOf01Band.FloorAboveBand, "O6 cost floor above the band ceiling: skip floor-above-band");
		Check(_Of01Rules.Band(+1, 101, 99.75, double.NaN, 0.10, 0.20, EOf01BandMode.Skip, 0, T, out s) == EOf01Band.NoAtr, "O6 no daily ATR yet: skip");
		Check(_Of01Rules.Band(+1, 101, 101.5, 10, 0.10, 0.20, EOf01BandMode.Skip, 0, T, out s) == EOf01Band.InvalidStop, "O6 stop on the wrong side: invalid");
		Check(_Of01Rules.Band(-1, 100, 101.25, 10, 0.10, 0.20, EOf01BandMode.Skip, 0, T, out s) == EOf01Band.Ok && Near(s, 101.25), "O6 short band mirror");
		Check(Near(_Of01Rules.BehindHvnStop(+1, 100, 101, new List<double> { 99 }, new List<double> { 99.75 }, 1, T), 98.75), "O6 BehindHvn: below the nearest HVN under the zone");
		Check(Near(_Of01Rules.BehindHvnStop(+1, 100, 101, new List<double> { 99, 99.5 }, new List<double> { 99.75, 100.25 }, 1, T), 99.25), "O6 BehindHvn: an HVN overlapping the zone wins");
		Check(double.IsNaN(_Of01Rules.BehindHvnStop(+1, 100, 101, new List<double> { 102 }, new List<double> { 103 }, 1, T)), "O6 BehindHvn: no node -> NaN (falls back to the zone edge)");
	}

	// ---- O7. DaleHvn / FixedR targets and MinRR ----
	static void TestTargets()
	{
		var lows = new List<double> { 101.25, 103, 102 }; var highs = new List<double> { 101.75, 104, 102.5 };
		Check(Near(_Of01Rules.HvnTarget(+1, 101, lows, highs, 2, T), 101.5), "O7 DaleHvn T1 = nearest HVN low > entry + 1 tick (102) - 2 ticks");
		Check(double.IsNaN(_Of01Rules.HvnTarget(+1, 104, lows, highs, 2, T)), "O7 no HVN above the entry: NaN (skip no-hvn)");
		var sl = new List<double> { 99.5, 97, 98.5 }; var sh = new List<double> { 99.75, 98, 99 };
		Check(Near(_Of01Rules.HvnTarget(-1, 100, sl, sh, 2, T), 99.5), "O7 short T1 = nearest HVN high < entry - 1 tick (99) + 2 ticks");
		Check(Near(_Of01Rules.FixedRTarget(+1, 101, 100, 1.0, T), 102) && Near(_Of01Rules.FixedRTarget(-1, 100, 101, 1.5, T), 98.5), "O7 FixedR variant");
		Check(Near(_Of01Rules.RewardToRisk(+1, 101, 99.75, 101.5), 0.4) && double.IsNaN(_Of01Rules.RewardToRisk(+1, 101, 101, 102)), "O7 reward to risk (MinRR 1.0 gate)");
	}

	// ---- O8. Aggression trail, freeze, warning exit (spec 06 §5 items 8-9) ----
	static void TestTrailAndWarnings()
	{
		var imbs = new List<Of01Imb>();
		foreach (double p in new[] { 102.0, 102.25, 103.0 }) imbs.Add(new Of01Imb(p, +1, (long)Math.Round(p / T)));
		var cl = _Of01Rules.Clusters(imbs, T, 1, 1);
		Check(Near(_Of01Rules.TrailCandidate(+1, cl, 100, 101, 1, T, 1), 102.75), "O8 trail candidate = highest new buy imbalance cluster low - 1 tick above stop and entry");
		Check(double.IsNaN(_Of01Rules.TrailCandidate(+1, cl, 100, 101, 1, T, 3)), "O8 variant K rungs need >= MinStack");
		Check(double.IsNaN(_Of01Rules.TrailCandidate(+1, cl, 103, 101, 1, T, 1)), "O8 no imbalance above the stop: no move");
		Check(double.IsNaN(_Of01Rules.TrailCandidate(+1, cl, 100, 103.5, 1, T, 1)), "O8 imbalances below the entry never trail");
		Check(Near(_Of01Rules.GxTrailHostLevel(+1, 102.75, T), 103) && Near(_Of01Rules.GxTrailHostLevel(-1, 98.25, T), 98), "O8 GX host level = candidate +/- 1 tick (GX subtracts the tick back)");
		var sImb = new List<Of01Imb> { new Of01Imb(98, -1, (long)Math.Round(98 / T)) };
		Check(Near(_Of01Rules.TrailCandidate(-1, _Of01Rules.Clusters(sImb, T, 1, 1), 101, 100, 1, T, 1), 98.25), "O8 short trail mirror: cluster high + 1 tick");
		Check(Near(_Of01Rules.TightenOneWay(+1, 100, 99), 100) && Near(_Of01Rules.TightenOneWay(+1, 100, 101), 101) && Near(_Of01Rules.TightenOneWay(-1, 100, 99), 99), "O8 trail is one-way");
		Check(_Of01Rules.DivergenceWarn(+1, 105, 104, 104.5, -10) && !_Of01Rules.DivergenceWarn(+1, 105, 104, 104.5, 10) && !_Of01Rules.DivergenceWarn(+1, 104, 103, 104.5, -10), "O8 divergence: new high with negative delta freezes");
		Check(_Of01Rules.DivergenceWarn(-1, 96, 95, 95.5, 10) && !_Of01Rules.DivergenceWarn(+1, 105, 104, double.NaN, -1), "O8 divergence short mirror; no extreme yet -> no warning");
		Check(_Of01Rules.FlowWarnExit(+1, true, -5) && !_Of01Rules.FlowWarnExit(+1, false, -5) && !_Of01Rules.FlowWarnExit(+1, true, 5) && _Of01Rules.FlowWarnExit(-1, true, 5), "O8 warning exit: opposite stack AND delta against the trade");
	}

	// ---- O9. Variant K (Keller 6.3) ----
	static void TestVariantK()
	{
		Check(_Of01Rules.KTravelOk(+1, 103, 100, 101, 2) && !_Of01Rules.KTravelOk(+1, 103, 100, 101, 2.5) && _Of01Rules.KTravelOk(-1, 97, 99, 100, 2), "K real travel >= 1 x ATR5 beyond the zone");
		Check(_Of01Rules.KTrigger(+1, 100.5, 100, 101, true, -1, -1) == EOf01KTrigger.Imbalance, "K trigger: holds the zone with a fresh same-side imbalance");
		Check(_Of01Rules.KTrigger(+1, 100.5, 100, 101, false, 5, -3) == EOf01KTrigger.Delta && _Of01Rules.KTrigger(+1, 100.5, 100, 101, false, 5, 3) == EOf01KTrigger.None, "K trigger: delta reasserting after a negative pullback bar");
		Check(_Of01Rules.KTrigger(+1, 99.75, 100, 101, true, 5, -3) == EOf01KTrigger.None, "K trigger needs a close holding the zone");
		Check(_Of01Rules.KTrigger(-1, 100.5, 100, 101, false, -5, 3) == EOf01KTrigger.Delta, "K trigger short mirror");
		Check(Near(_Of01Rules.KT1(+1, 103, T), 102.75) && Near(_Of01Rules.KT1(-1, 97, T), 97.25), "K T1 = drive extreme -/+ 1 tick");
		Check(Near(_Of01Rules.KRunnerTarget(+1, 102.75, new List<double> { 104, 102 }, new List<double> { 103.5 }, new List<double> { 104 }, 2, T), 103), "K runner = nearer of naked POC and HVN edge beyond T1, - offset");
		Check(double.IsNaN(_Of01Rules.KRunnerTarget(+1, 102.75, null, null, null, 2, T)), "K runner: nothing beyond T1 -> no runner target");
		Check(_Of01Rules.ClassifyDay(0, 5, 0.4, 102, 100, 2, 1, 0.15, 0.5) == 1 && _Of01Rules.ClassifyDay(5, 0, -0.4, 98, 100, 2, 1, 0.15, 0.5) == -1, "K VW-01 classifier: trend up / down");
		Check(_Of01Rules.ClassifyDay(2, 5, 0.4, 102, 100, 2, 1, 0.15, 0.5) == 0 && _Of01Rules.ClassifyDay(0, 5, 0.2, 102, 100, 2, 1, 0.15, 0.5) == 0 && _Of01Rules.ClassifyDay(0, 5, 0.4, 100.5, 100, 2, 1, 0.15, 0.5) == 0 && _Of01Rules.ClassifyDay(0, 0, double.NaN, 1, 1, 1, 1, 0.15, 0.5) == 0, "K classifier: closes, slope, POC migration and warm-up gates");
		Check(_Of01Rules.KellerQty(3, +1, +1) == 3 && _Of01Rules.KellerQty(3, +1, 0) == 1 && _Of01Rules.KellerQty(3, -1, +1) == 1 && _Of01Rules.KellerQty(0, +1, +1) == 0, "K sizing: full sizer q on a trend day in the trade direction, else q = 1 (never above the sizer)");
	}

	// ---- O10. Window, news, side cap, layout ----
	static void TestWindowNewsCapsLayout()
	{
		Check(_Of01Rules.InEntryWindow(_Of01Rules.Minutes(945), 945, 1500) && !_Of01Rules.InEntryWindow(_Of01Rules.Minutes(944), 945, 1500) && !_Of01Rules.InEntryWindow(_Of01Rules.Minutes(1500), 945, 1500), "O10 entry window 09:45 <= t < 15:00 ET");
		Check(_Of01Rules.InNewsExitWindow(10, 15, 5) && !_Of01Rules.InNewsExitWindow(20, 15, 5) && !_Of01Rules.InNewsExitWindow(0, 15, 5) && !_Of01Rules.InNewsExitWindow(double.NaN, 15, 5) && !_Of01Rules.InNewsExitWindow(10, 0, 5), "O10 NewsExitMinutes window (0 = off)");
		Check(_Of01Rules.SideCapReached(+1, 1, 0) && !_Of01Rules.SideCapReached(-1, 1, 0) && _Of01Rules.SideCapReached(-1, 0, 1), "O10 one filled trade per side per session");
		Check(_Of01Rules.LayoutOk(5, 30) && _Of01Rules.LayoutOk(30, 30) && _Of01Rules.LayoutOk(5, 5) && !_Of01Rules.LayoutOk(1, 30) && !_Of01Rules.LayoutOk(5, 15) && !_Of01Rules.LayoutOk(30, 5), "O10 layout: Data1 5m (or 30m fallback), ZoneTf 5 or 30 and a multiple");
		Check(_Of01Rules.ValidClock(945) && !_Of01Rules.ValidClock(960) && !_Of01Rules.ValidClock(2400), "O10 clock validation");
	}

	static List<string> V(double ratio = 3.0, int minStack = 3, double stopMin = 0.10, double stopMax = 0.20, double volFloor = 0, int start = 945, int end = 1500, double riskPct = 0.01, int newsExit = 0)
	{
		return _Of01Rules.Validate(ratio, minStack, 3, 30, 1, 1, 5, 1.5, 1.5, 4, 3, 3, 0, 1, 1, 14, stopMin, 0.10, stopMax, 0.20, 5, 2, 2, 1.0, 1.0, 1.0, 1.0, 1, 1,
			0, volFloor, 0, start, end, newsExit, riskPct, 0.1, 0.01, 25);
	}

	// ---- O11. Input validation: fractions 0..1 (owner rule 2026-12-09) ----
	static void TestValidation()
	{
		Check(V().Count == 0, "O11 defaults validate");
		Check(V(riskPct: 1.5).Count == 1 && V(riskPct: 0).Count == 1 && V(riskPct: 1).Count == 0, "O11 RiskPct range (0, 1]");
		Check(V(volFloor: 70).Count == 1 && V(volFloor: 0.7).Count == 0, "O11 VolFloorPct is a fraction (0.70, not 70)");
		Check(V(stopMin: 10).Count >= 1 && V(stopMin: 0.3).Count == 1, "O11 stop band fractions; min <= max");
		Check(V(ratio: 2.5).Count == 1 && V(minStack: 2).Count == 1, "O11 ImbalanceRatio >= 3.0, MinStack 3..5");
		Check(V(start: 1500, end: 945).Count == 1 && V(newsExit: 121).Count == 1, "O11 window order and NewsExitMinutes <= 120");
	}

	// ---- O12. GX mechanics OF-01 relies on ----
	static void TestGx()
	{
		Check(ExitSession.T1Qty(4, 0.5, ESingleLotMode.ExitAtT1, ETargetMode.ScaleOutThenRunner) == 2 && ExitSession.T1Qty(3, 0.5, ESingleLotMode.ExitAtT1, ETargetMode.ScaleOutThenRunner) == 1, "O12 floor(q/2) at T1 (q 4 -> 2, q 3 -> 1)");
		Check(ExitSession.T1Qty(1, 0.5, ESingleLotMode.ExitAtT1, ETargetMode.ScaleOutThenRunner) == 1 && ExitSession.T1Qty(1, 0.5, ESingleLotMode.RunnerOnly, ETargetMode.ScaleOutThenRunner) == 0, "O12 q = 1 follows SingleLotMode");
		Check(ExitSession.T1Qty(3, 0, ESingleLotMode.ExitAtT1, ETargetMode.SingleTarget) == 3, "O12 variant K non-trend day: SingleTarget exits the whole position at T1");
		Check(ExitSession.SkipT1(true, 102, 101.75) && !ExitSession.SkipT1(true, 101, 101.75) && !ExitSession.SkipT1(true, 102, double.NaN), "O12 GX SkipT1 on a fill at / beyond T1 (never on a NaN T1)");
		Check(ExitSession.Precedence(false, true, true, true, true, false, true, false, false, "T1") == "STOP", "O12 GX stop before T1");
		Check(ExitSession.Precedence(false, false, false, false, true, false, true, false, false, "T1") == "FLATBY", "O12 GX FlatBy before INVALIDATE (FLOW-WARN): spec-vs-engine note");
		Check(ExitSession.Precedence(false, false, false, false, false, false, true, true, false, "T1") == "INVALIDATE", "O12 FLOW-WARN (INVALIDATE) before the time stop");
	}

	// ---- O13. Futures footprint rule: Build Volume On = Trade Volume (Ettienne 2026-11-01) ----
	static void TestBuildVolumeOn()
	{
		Check(OF.FlowEngine.VolumeBasisError(true, OF.VolumeBasis.TickCount, "Data1 @ES") != null, "O13 futures + Tick Count: Error (base logs it and throws)");
		Check(OF.FlowEngine.VolumeBasisError(true, OF.VolumeBasis.TradeVolume, "Data1 @ES") == null, "O13 futures + Trade Volume runs");
		Check(OF.FlowEngine.VolumeBasisError(false, OF.VolumeBasis.TickCount, "Data1 SPY") == null, "O13 non-futures + Tick Count runs with no exception and no warning");
		string basePath = Path.GetFullPath(Path.Combine("..", "..", "_VolumeProfileBase.Strategy.CS"));
		string b = File.ReadAllText(basePath);
		Check(b.Contains("throw new InvalidOperationException(error);") && b.Contains("refuseTickCountFutures();"), "O13 the shared base guard throws on futures + Tick Count");
		string code = Code();
		int sc = code.IndexOf("protected override void StartCalc()", StringComparison.Ordinal);
		string startCalc = code.Substring(sc, code.IndexOf("private void resetRun()", StringComparison.Ordinal) - sc);
		Check(startCalc.Contains("base.StartCalc();") && !Regex.IsMatch(startCalc, @"try\s*\{[^}]*base\.StartCalc\(\)") && !code.Contains("catch (InvalidOperationException"), "O13 OF-01 never catches the base guard's exception");
		Check(code.Contains(": _VolumeProfileFuturesBase"), "O13 OF-01 derives from _VolumeProfileFuturesBase (guard in _VolumeProfileBase.StartCalc)");
	}

	// ---- O14. Source wiring and standing rules ----
	static void TestSourceWiring()
	{
		string raw = Src(), code = Code();
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "O14 IOG disabled");
		Check(code.Contains("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));") && code.IndexOf("sizerNeeds(", StringComparison.Ordinal) < code.IndexOf("base.StartCalc();", StringComparison.Ordinal), "O14 #159 sizer inputs passed first in StartCalc");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;") && code.Contains("int q = proposeSize(z.Side, z.Entry, z.Stop, z.Stop);"), "O14 ThreeCap default, sizer on the planned stop");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "O14 no arbitrary position-size cap");
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && code.Contains("m_floorTicks = 0; m_floorResolved = false;") && !code.Contains("requireCostFloor("), "O14 optionalCostFloor(1) resolved once behind m_floorResolved (reset in resetRun)");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"OF\"; } }"), "O14 PortfolioFamily = OF");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("cancelAll(\"roll\")"), "O14 Table rolls; a roll clears the zones");
		Check(!code.Contains("Enum.Parse") && !code.Contains("GetType().GetProperty") && !code.Contains("GetMethod(") && !code.Contains("System.Reflection"), "O14 typed MC API only (no Enum.Parse, no reflection)");
		Check(code.Contains("FlowCfg.McBidAsk = _OrderFlow.EMcBidAsk.Prefer;") && code.Contains("OrderFlowEnabled = true;"), "O14 F-OF with MC bid/ask Prefer");
		Check(code.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;"), "O14 Own RTH developing profile (re-applied in StartCalc)");
		Check(code.Contains("GxOrderPrefix = \"OF01\"; createGxOrders();") && code.Contains("exitPlan(z.Side > 0, z.Entry, z.Stop, q, mkt, name);"), "O14 embedded GX prefix OF01, exitPlan journals the arm");
		Check(code.Contains("\"OF01LE\", EOrderAction.Buy") && code.Contains("\"OF01SE\", EOrderAction.SellShort") && code.Contains("OrderCreator.Limit("), "O14 limit entries OF01LE / OF01SE");
		Check(code.Contains("GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;") && code.Contains("GxConfig.T1ScalePct = 0.5;") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;") && code.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme;"), "O14 half at T1, runner trail, no break-even");
		Check(code.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && code.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(FlatHHMM);") && code.Contains("private const int FlatHHMM = 1555;"), "O14 FlatBy 15:55 ET through GX");
		Check(code.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;") && code.Contains("GxMinutesToNews = minutesToNews();"), "O14 NewsExitMinutes wired to GX");
		Check(code.Contains("EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10;"), "O14 tier-1 blackout -2 / +10");
		Check(code.Contains("GxInvalidate = true; m_hostExit = \"FLOW-WARN\";") && code.Contains("reason == \"INVALIDATE\" ? (m_hostExit ?? \"FLOW-WARN\")"), "O14 FLOW-WARN exit through GxInvalidate, journalled as FLOW-WARN");
		Check(code.Contains("if (s > 0) GxTrailLow = lvl; else GxTrailHigh = lvl;"), "O14 aggression trail through GxTrailLow / GxTrailHigh");
		Check(code.Contains("if ((Side == ESide.LongOnly && z.Side < 0) || (Side == ESide.ShortOnly && z.Side > 0))") && code.Contains("skip(\"side-off\""), "O14 Side honoured with SKIP side-off");
		Check(code.Contains("skip(\"risk-budget\"") && code.Contains("riskPerContract$(") && code.Contains("riskBudget$("), "O14 size-0 skip names risk$ and the budget");
		Check(code.Contains("if (!m_skipLogged.Add(") && code.Contains("m_skipLogged.Clear();"), "O14 skip Info lines rate-limited (once per reason per zone per day)");
		foreach (string reason in new[] { "window", "cap", "news-window", "event-blackout", "stop-out-of-band", "floor-above-band", "no-hvn", "rr-too-low", "quality", "roll-window" })
			Check(code.Contains("\"" + reason + "\""), "O14 skip reason " + reason + " is logged");
		foreach (string tag in new[] { " ZONE id(", " ARM zone(", " TEST zone(", " CANCEL zone(", " PLAN zone(", " KTRIG zone(", " WARN side(", " TRAIL side(", " EXIT side(", " T1 side(" })
			Check(code.Contains(tag), "O14 §9 log line" + tag);
		Check(code.Contains(") R(") && code.Contains(") mfe(") && code.Contains(") mae("), "O14 EXIT carries R / MFE / MAE");
		Check(!code.Contains("T1-SKIPPED") && code.Contains("p.T1Skipped"), "O14 host never writes T1-SKIPPED (GX ExitSession.Open logs it with the real t1); host reads GxPosition.T1Skipped");
		Check(!code.Contains("t1(NaN)"), "O14 no t1(NaN) literal");
		Check(!code.Contains("sandboxBook") && !code.Contains("RestingEntry") && !code.Contains("sendExits"), "O14 no sandbox book / local exits");
		Check(code.Contains("File.AppendAllText") || !code.Contains("StreamWriter"), "O14 no buffered log writer (trace appends per line in the shared host)");
		Check(code.Contains("[Input] public new int TimeStopBars { get; set; }"), "O14 TimeStopBars hides the protected CS-7 member (0 warnings)");
	}

	// ---- O15. Header §17: every [Input] documented with all 7 fields ----
	static void TestHeader17()
	{
		string raw = Src();
		int unconf = Regex.Matches(raw, @"SHORT SIDE UNCONFIRMED — testing must confirm short-side trades \(Prog §7\.9 item 11\)").Count;
		Check(unconf >= 5, "O15 SHORT SIDE UNCONFIRMED notice in header and short branches (" + unconf + ")");
		var inputs = Regex.Matches(raw, @"\[Input\]\s*public\s+(?:new\s+)?\S+\s+(\w+)\s*\{");
		Check(inputs.Count == 56, "O15 OF-01 declares 56 [Input] properties (found " + inputs.Count + ")");
		int a = raw.IndexOf("// ## 17. Parameters", StringComparison.Ordinal);
		int b = raw.IndexOf("// ## 18. Acceptance policy", StringComparison.Ordinal);
		string sec17 = raw.Substring(a, b - a);
		var documented = new HashSet<string>();
		foreach (Match m in Regex.Matches(sec17, @"// Input: ([^\n]*)"))
			foreach (string n in m.Groups[1].Value.Split('/')) documented.Add(n.Trim());
		int missing = 0;
		foreach (Match m in inputs) if (!documented.Contains(m.Groups[1].Value)) { missing++; Console.WriteLine("  missing §17 doc for input: " + m.Groups[1].Value); }
		Check(missing == 0, "O15 every [Input] has its §17 block");
		var parts = Regex.Split(sec17.Substring(sec17.IndexOf("// Input:", StringComparison.Ordinal)), @"(?=// Input: )");
		int badBlocks = 0, blocks = 0;
		foreach (string p in parts)
		{
			if (!p.StartsWith("// Input: ", StringComparison.Ordinal)) continue;
			blocks++;
			foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" })
				if (!p.Contains(f)) { badBlocks++; Console.WriteLine("  §17 block missing " + f + ": " + p.Split('\n')[0]); break; }
		}
		Check(badBlocks == 0 && blocks == 45, "O15 every §17 block has all 7 fields (" + blocks + " blocks)");
		foreach (string h in new[] { "## 1. Identity", "## 2. Provenance", "## 3. Hypothesis", "## 4. Trade walkthrough", "## 5. Timing", "## 6. Position and re-entry", "## 7. Instruments", "## 8. Data", "## 9. Entry and filters", "## 10. Position sizing and risk", "## 11. Orders, execution, and costs", "## 12. Trade management", "## 13. Exits", "## 14. Regimes", "## 15. Dependencies", "## 16. Pitfalls", "## 17. Parameters", "## 18. Acceptance policy", "## 19. Validation", "## 20. Edge monitoring", "## 21. Log diagnostics", "## 22. Notes" })
			Check(raw.Contains("// " + h), "O15 header section " + h);
		Check(Regex.IsMatch(sec17, @"Input: RiskPct\n// Purpose:[^\n]*\n// Default: 0\.01") && sec17.Contains("Range: (0, 1] (otherwise Error, no trades)"), "O15 RiskPct default 0.01, range (0, 1]");
	}

	// ---- O16. TimeSpan formats escaped; no add path ----
	static void TestTimeSpanFormatsAndNoAdds()
	{
		TimeSpan et = new TimeSpan(10, 35, 0);
		string ok = null;
		try { ok = et.ToString(@"hh\:mm", CultureInfo.InvariantCulture); } catch (FormatException) { }
		Check(ok == "10:35", "O16 TimeSpan.ToString(@\"hh\\:mm\") formats 10:35");
		bool threw = false;
		try { et.ToString("hh:mm", CultureInfo.InvariantCulture); } catch (FormatException) { threw = true; }
		Check(threw, "O16 unescaped TimeSpan.ToString(\"hh:mm\") throws FormatException");
		string raw = Src();
		int scanned = 0; var badHits = new List<string>();
		foreach (Match m in Regex.Matches(raw, @"\.ToString\(\s*(@?)""((?:[^""\\]|\\.|"""")*)"""))
		{
			scanned++;
			string fmt = m.Groups[2].Value;
			bool verbatim = m.Groups[1].Value == "@";
			string probe = verbatim ? fmt.Replace("\"\"", "\"") : fmt.Replace("\\\\", "\\");
			string stripped = probe.Replace("\\:", "");
			if (!verbatim) stripped = stripped.Replace("':'", "");
			if (stripped.Contains(":") && LooksLikeTimeSpanFormat(probe)) badHits.Add(fmt);
		}
		Check(scanned >= 5, "O16 scanned ToString format literals in OF-01 (" + scanned + ")");
		Check(badHits.Count == 0, "O16 no TimeSpan format with an unescaped ':' in OF-01" + (badHits.Count == 0 ? "" : ": " + string.Join(" | ", badHits.ToArray())));
		Check(raw.Contains("et.ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)"), "O16 the window skip line uses the escaped format");
		Check(ScannerFlags(".ToString(@\"hh:mm\", CultureInfo.InvariantCulture)") && !ScannerFlags(".ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && !ScannerFlags(".ToString(\"yyyy-MM-dd HH:mm\", CultureInfo.InvariantCulture)"), "O16 scanner self-test");
		string code = Code();
		Check(!code.Contains("onAddFill") && !code.Contains("AddMode") && code.Contains("if (pos != 0) return;"), "O16 spec 06 has no adds: no onAddFill path, one position at a time (old-segment R rule moot)");
	}

	static bool LooksLikeTimeSpanFormat(string fmt)
	{
		if (fmt.Contains("yyyy") || fmt.Contains("HH") || fmt.Contains("MM") || fmt.Contains("dd")) return false;
		return Regex.IsMatch(fmt, @"[hmsf]");
	}

	static bool ScannerFlags(string src)
	{
		foreach (Match m in Regex.Matches(src, @"\.ToString\(\s*(@?)""((?:[^""\\]|\\.|"""")*)"""))
		{
			string fmt = m.Groups[2].Value;
			bool verbatim = m.Groups[1].Value == "@";
			string probe = verbatim ? fmt : fmt.Replace("\\\\", "\\");
			string stripped = probe.Replace("\\:", "");
			if (!verbatim) stripped = stripped.Replace("':'", "");
			if (stripped.Contains(":") && LooksLikeTimeSpanFormat(probe)) return true;
		}
		return false;
	}

	// ---- D2. Behavioural differences vs the pre-rebuild sandbox OF-01 (origin/main 9821257) ----
	static void TestD2()
	{
		string code = Code();
		Check(!code.Contains("BarsOfData(2)") && code.Contains("ZoneTfMinutes = 30;") && code.Contains("m_bucket.AddBar("), "D2 #1 Data1 5m, zones on 30m summed footprints (old: Data1 1m + Data2 5m, zones on single 5m bars)");
		Check(code.Contains("private const double MinImbalanceVolume = 1.0;") && !code.Contains("minVol = 10"), "D2 #2 minVol 1 (old: placeholder 10)");
		Check(code.Contains("CloseTopFrac = 0;"), "D2 #3 close-in-top-30% filter off by default, kept as Cat-CloseTop variant (old: always 0.30)");
		var z = new Of01Zone { Side = +1, Lo = 100, Hi = 101 };
		Check(!z.StepAway(105, 100.9, 1) && z.StepAway(103, 101.25, 1), "D2 #4 arming = a whole zone-TF bar beyond the zone (old: 5m high >= zone hi + 1 x ATR)");
		Check(code.Contains("private readonly List<Of01Zone> m_zones") && !code.Contains("m_used"), "D2 #5 many live zones, each spent on its first test (old: one zone; m_used never cleared after StartCalc)");
		double s;
		Check(_Of01Rules.Band(+1, 101, 100.75, 10, 0.10, 0.20, EOf01BandMode.Skip, 0, T, out s) == EOf01Band.SkipTight, "D2 #6 Dale stop band 10-20% of daily ATR14 (old: zone edge - 1 tick, cost floor only)");
		Check(code.Contains("TargetMode = ETargetMode.DaleHvn;") && !code.Contains("targetR = 1.0"), "D2 #7 T1 short of the next HVN, half off, runner trailed (old: 1R full exit)");
		Check(code.Contains("exitPlan(") && code.Contains("exitBar();"), "D2 #8 exits through embedded GX (old: local stop / target re-sends)");
		Check(code.Contains("EntryStartHHMM = 945;") && code.Contains("EntryEndHHMM = 1500;"), "D2 #9 09:45-15:00 ET entry window (old: RTH until the flat-by cutoff)");
		Check(code.Contains("_Of01Rules.SideCapReached(z.Side, m_longFills, m_shortFills)"), "D2 #10 one filled trade per side per session (old: no cap, one zone per run)");
		Check(code.Contains("WarnExit = true; WarnFreeze = true;"), "D2 #11 aggression trail, warning freeze and FLOW-WARN exit (old: none)");
		Check(code.Contains("[Input] public ESide Side { get; set; }") && !code.Contains("ETradeSide Side"), "D2 #12 nested typed ESide (old: ETradeSide)");
		Check(code.Contains("return \"OF\";"), "D2 #13 PortfolioFamily OF (old: default)");
		Check(code.Contains("EEntryMode.KellerRenewed"), "D2 #14 variant K added (old: none)");
		Check(code.Contains("if (newsWindow())") && code.Contains("if (EventBlackout)"), "D2 #15 news exit and blackout gates (old: blackout only through the shared gate)");
	}
}
