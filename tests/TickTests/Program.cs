using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PowerLanguage.Function;

// Off-MC tests for _TickStream (spec missing-functionality-specs.md rev 4 §7).
static class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-9) { return Math.Abs(a - b) < eps; }
	static readonly DateTime T0 = new DateTime(2024, 3, 13, 9, 30, 0);

	static TickPrint TP(DateTime t, double p = 1, double sz = 1) { return new TickPrint { t = t, p = p, s = sz }; }

	static _TickStream S(Action<TickConfig> f = null, List<string> j = null)
	{
		var c = new TickConfig { enabled = true, burstNormLength = 10, burstMinSamples = 5 }; if (f != null) f(c);
		var s = new _TickStream { config = c }; if (j != null) s.journal = x => j.Add(x);
		string e = s.Configure(); if (e != null) throw new Exception(e); return s;
	}

	// ---- T-OF2 simulation: the F-OF Trade chunks feeding M-TICK (shared) against two separate Trade requests ----
	sealed class ShareSim
	{
		public int OfTradeRequests, TickRequests;
		public List<TickBarStats> Bars = new List<TickBarStats>();
		public List<TickPrint> OfDelivered = new List<TickPrint>();   // the Trade ticks the F-OF engine received, in order
		public List<string> TickJournal = new List<string>();
		public string Ledger;
	}

	static bool SameStats(TickBarStats a, TickBarStats b)
	{
		Func<double, double, bool> eq = (x, y) => (double.IsNaN(x) && double.IsNaN(y)) || x == y;
		return a.valid == b.valid && a.quality == b.quality && a.prints == b.prints && a.maxPrintsPerSecond == b.maxPrintsPerSecond
			&& eq(a.interPrintMedianMs, b.interPrintMedianMs) && eq(a.interPrintP10Ms, b.interPrintP10Ms) && eq(a.burstZ, b.burstZ) && a.burst == b.burst
			&& a.largePrints == b.largePrints && eq(a.volume, b.volume) && (a.sizeHistogram == null) == (b.sizeHistogram == null);
	}

	// Five sessions of 5-minute bars (Mar 11-15 2024, 09:35..16:00), the Thursday has no ticks at all (missing local history). The loader hands each
	// request the ticks in its window plus one tick on the lower boundary (excluded by (from, to]) and one past the upper end (counted, never used).
	static ShareSim RunShareSim(bool share, int seed)
	{
		var sim = new ShareSim();
		var closes = new List<DateTime>();
		for (int d = 11; d <= 15; d++)
			for (DateTime t = new DateTime(2024, 3, d, 9, 35, 0); t <= new DateTime(2024, 3, d, 16, 0, 0); t = t.AddMinutes(5)) closes.Add(t);
		var days = TickChunkFeed.PlanSessions(closes, closes[0].AddDays(-1), TimeSpan.FromMinutes(30));
		var rnd = new Random(seed);
		var all = new List<TickPrint>();
		foreach (DateTime c in closes)
		{
			if (c.Day == 14) continue;
			int n = rnd.Next(3, 9);
			for (int i = 0; i < n; i++) all.Add(TP(c.AddSeconds(-rnd.Next(0, 299)).AddMilliseconds(rnd.Next(0, 999)), 100 + rnd.Next(0, 40) * 0.25, rnd.Next(1, 30)));
		}
		all = all.OrderBy(k => k.t).ToList();
		Func<DateTime, DateTime, List<TickPrint>> loader = (from, to) =>
		{
			var l = all.Where(k => k.t >= from && k.t <= to.AddSeconds(30)).ToList();   // boundary tick at 'from' and a few past 'to'
			return l;
		};

		// F-OF: Trade, Bid, Ask streams (only stream 0 is a Trade request and feeds M-TICK)
		var ledger = new TradeRequestLedger { Shared = share };
		var sched = new _OrderFlow.TickChunkScheduler(days, new[] { 0, 1, 2 }, 1, 4, 1000);
		var sA = S(null, sim.TickJournal);   // M-TICK stream (shared: fed from the F-OF release)
		var feedShared = new SharedTradeFeed(sA, true, closes[closes.Count - 1]);
		// separate M-TICK request
		var sB = S(null, sim.TickJournal);
		var feedSep = new TickChunkFeed(sB, days, 1, 4, 5000, 0, false);
		_TickStream tickStream = share ? sA : sB;

		int guard = 0;
		while (sched.Pending() > 0 && guard++ < 1000)
		{
			foreach (_OrderFlow.TickChunk c in sched.Next(DateTime.MinValue, false, null))
			{
				c.ReqFrom = c.FromEt; c.ReqTo = c.ToEt;
				if (c.Stream == 0) { sim.OfTradeRequests++; ledger.AddOf(); }
				var got = c.Stream == 0 ? loader(c.FromEt, c.ToEt).Where(k => k.t > c.ReqFrom && k.t <= c.ReqTo).ToList() : new List<TickPrint>();
				sched.Complete(c, true, got.Count, got);
			}
			foreach (_OrderFlow.TickChunk c in sched.ReleasableInOrder())
			{
				var buf = c.Payload as List<TickPrint>; c.Payload = null;
				if (c.Stream != 0 || buf == null) continue;
				sim.OfDelivered.AddRange(buf);
				if (share) feedShared.History(buf, c.ReqFrom);
			}
		}
		if (!share)
		{
			int g2 = 0;
			while (feedSep.Pending() > 0 && g2++ < 1000)
				foreach (_OrderFlow.TickChunk c in feedSep.Next(DateTime.UtcNow))
				{
					sim.TickRequests++; ledger.AddTick();
					feedSep.OnHistory(c.Id, loader(c.ReqFrom, c.ReqTo), true);
				}
		}
		foreach (DateTime end in closes)
		{
			bool? ready; int waitId;
			if (share) { lock (sched) ready = sched.TradeReady(end, out waitId); }
			else ready = feedSep.Ready(end, out waitId);
			sim.Bars.Add(tickStream.Aggregate(end.AddMinutes(-5), end, ready));
		}
		sim.Ledger = ledger.Line();
		return sim;
	}

	static void Main()
	{
		var bad = new TickConfig { historyTicks = 0, sizeBuckets = new double[] { 5, 2 }, burstMinSamples = 1 }.Validate();
		Check(bad != null && bad.Contains("historyTicks=0") && bad.Contains("not ascending") && bad.Contains("burstMinSamples=1"), "Validate names every bad value");
		Check(Near(_TickStream.Quantile(new double[] { 1, 2, 3, 4, 5 }, 0.5), 3) && Near(_TickStream.Quantile(new double[] { 10, 20 }, 0.1), 11), "quantile type 7");

		// bar (09:30, 09:31]: 4 ticks; three in second 09:30:10, inter-print 100,100,49800 ms
		var j = new List<string>(); var s = S(null, j);
		s.Enqueue(T0.AddSeconds(10), 100, 1); s.Enqueue(T0.AddSeconds(10.1), 100, 3); s.Enqueue(T0.AddSeconds(10.2), 100.25, 25);
		s.Enqueue(T0.AddSeconds(60), 100.25, 2);
		s.Enqueue(T0.AddSeconds(61), 100.5, 1);   // next bar -> proves coverage
		var r = s.Aggregate(T0, T0.AddMinutes(1));
		Check(r.valid && r.quality == "Tick" && r.prints == 4 && r.maxPrintsPerSecond == 3, "count and max prints/s (bar-end inclusive)");
		Check(Near(r.interPrintMedianMs, 100, 1e-3) && Near(r.interPrintP10Ms, 100, 1e-3), $"inter-print median / p10 ({r.interPrintMedianMs}, {r.interPrintP10Ms})");
		Check(r.sizeHistogram == null && r.largePrints == -1 && double.IsNaN(r.volume), "size outputs parked until §E6 verified");

		// not covered yet (no tick past bar end, history incomplete) -> invalid + one Journal fact
		r = s.Aggregate(T0.AddMinutes(1), T0.AddMinutes(2));
		Check(!r.valid && j.Count(x => x.Contains("missing/late")) == 1, "uncovered bar invalid, journaled");
		r = s.Aggregate(T0.AddMinutes(2), T0.AddMinutes(3));
		Check(!r.valid && j.Count(x => x.Contains("missing/late")) == 1, "invalid fact not repeated");
		// the 09:31:01 tick was in the uncovered bar and is consumed with it (not double counted)
		s.Enqueue(T0.AddSeconds(150), 1, 1);   // late: bar (09:32,09:33] already committed
		s.Enqueue(T0.AddSeconds(200), 1, 1); s.Enqueue(T0.AddSeconds(241), 1, 1);
		r = s.Aggregate(T0.AddMinutes(3), T0.AddMinutes(4));
		Check(r.valid && r.prints == 1 && j.Any(x => x.Contains("1 late tick(s) dropped")) && j.Last().Contains("valid again"), "late tick dropped, recovery journaled");

		// history complete: latest bar with ticks counts as covered
		s.MarkHistoryComplete();
		r = s.Aggregate(T0.AddMinutes(4), T0.AddMinutes(5));
		Check(r.valid && r.prints == 1, "history complete -> last bar valid");

		// size outputs when verified
		var s2 = S(c => { c.sizeOutputsVerified = true; c.largePrintSize = 20; });
		foreach (var z in new double[] { 1, 2, 3, 10, 25, 60 }) s2.Enqueue(T0.AddSeconds(z), 1, z);
		s2.MarkHistoryComplete();
		r = s2.Aggregate(T0, T0.AddMinutes(1));
		Check(r.sizeHistogram.SequenceEqual(new[] { 1, 1, 1, 1, 0, 1, 1 }) && r.largePrints == 2 && Near(r.volume, 101), "size histogram (upper-inclusive buckets), large prints, volume");

		// burst: z of max prints/s vs PREVIOUS bars' norm
		var s3 = S(); var rnd = new Random(3);
		for (int b = 0; b < 8; b++)
		{
			int k = 2 + b % 2; var bs = T0.AddMinutes(b);
			for (int i = 0; i < k; i++) s3.Enqueue(bs.AddSeconds(5).AddMilliseconds(i * 10), 1, 1);
			s3.Enqueue(bs.AddMinutes(1).AddSeconds(1), 1, 1); // coverage tick (belongs to the next bar)
			r = s3.Aggregate(bs, bs.AddMinutes(1));
		}
		Check(!r.burst && !double.IsNaN(r.burstZ), "steady bars no burst");
		var b8 = T0.AddMinutes(8);
		for (int i = 0; i < 20; i++) s3.Enqueue(b8.AddSeconds(30).AddMilliseconds(i * 20), 1, 1);
		s3.Enqueue(b8.AddMinutes(1).AddSeconds(1), 1, 1);
		r = s3.Aggregate(b8, b8.AddMinutes(1));
		Check(r.burst && r.maxPrintsPerSecond == 20, $"burst flagged (z={r.burstZ:0.0})");
		var s4 = S(); s4.Enqueue(T0.AddSeconds(1), 1, 1); s4.MarkHistoryComplete();
		Check(double.IsNaN(s4.Aggregate(T0, T0.AddMinutes(1)).burstZ), "no burst z before burstMinSamples");

		// thread safety: concurrent producer while consuming; every tick counted once
		var s5 = S(); int total = 20000;
		var prod = Task.Run(() => { for (int i = 0; i < total; i++) s5.Enqueue(T0.AddMilliseconds(i * 10), 1, 1); s5.Enqueue(T0.AddHours(1), 1, 1); s5.MarkHistoryComplete(); });
		int counted = 0; int bar = 0;
		while (bar < 4)
		{
			var x = s5.Aggregate(T0.AddSeconds(bar * 50 - (bar == 0 ? 1 : 0)), T0.AddSeconds((bar + 1) * 50));
			if (x.valid) { counted += x.prints; bar++; }
			else { s5.Reset(); counted = 0; bar = 0; prod.Wait(); s5 = null; break; }
		}
		if (s5 == null)
		{   // deterministic fallback: producer done first, consume
			s5 = S(); for (int i = 0; i < total; i++) s5.Enqueue(T0.AddMilliseconds(i * 10), 1, 1); s5.Enqueue(T0.AddHours(1), 1, 1);
			counted = 0; for (bar = 0; bar < 4; bar++) counted += s5.Aggregate(T0.AddSeconds(bar * 50 - (bar == 0 ? 1 : 0)), T0.AddSeconds((bar + 1) * 50)).prints;
		}
		prod.Wait();
		Check(counted == total, $"producer/consumer: every tick counted once ({counted})");


		// ---- legacy coverage: a bar before the first tick is never valid with zero prints ----
		var s6 = S(); s6.Enqueue(T0.AddMinutes(10).AddSeconds(5), 1, 1); s6.MarkHistoryComplete();
		Check(!s6.Aggregate(T0, T0.AddMinutes(1)).valid, "bar before the stream's first tick: invalid (was valid with 0 prints)");
		Check(s6.Aggregate(T0.AddMinutes(10), T0.AddMinutes(11)).valid, "bar holding the first tick: valid");
		// caller-decided coverage
		var s7 = S(); s7.Enqueue(T0.AddSeconds(5), 1, 1);
		Check(s7.Aggregate(T0, T0.AddMinutes(1), true).valid && s7.Last.prints == 1, "ready=true: valid without a later tick");
		Check(!s7.Aggregate(T0.AddMinutes(1), T0.AddMinutes(2), false).valid, "ready=false: invalid");
		Check(s7.Aggregate(T0.AddMinutes(2), T0.AddMinutes(3), true).valid && s7.Last.prints == 0, "ready=true, no tick in the bar: valid, 0 prints");

		// ---- new TickConfig fields ----
		var badc = new TickConfig { chunkWaitMs = -1, chunkMaxInFlightDays = 5, chunkSplitOnFail = -1, chunkTimeoutSec = -1, batchLines = -1 }.Validate();
		Check(badc != null && badc.Contains("chunkWaitMs=-1") && badc.Contains("chunkMaxInFlightDays=5") && badc.Contains("chunkSplitOnFail=-1")
			&& badc.Contains("chunkTimeoutSec=-1") && badc.Contains("batchLines=-1"), "Validate names the chunk settings");
		var defc = new TickConfig();
		Check(defc.Validate() == null && defc.chunkByDay && defc.chunkWaitMs == 120000 && defc.chunkMaxInFlightDays == 2 && defc.realTime, "chunk defaults");

		// ---- PlanDays: calendar days of bar closes, first bar - 1 day .. last bar, contiguous half-open windows ----
		// 1m bars Fri 2024-12-27 15:58..16:00, Mon 12-30 08:31..08:32, Tue 12-31 15:59..16:00 (bar zone); a duplicate is ignored
		var closes = new List<DateTime> {
			new DateTime(2024, 12, 27, 15, 58, 0), new DateTime(2024, 12, 27, 15, 59, 0), new DateTime(2024, 12, 27, 16, 0, 0),
			new DateTime(2024, 12, 30, 8, 31, 0), new DateTime(2024, 12, 30, 8, 32, 0), new DateTime(2024, 12, 30, 8, 32, 0),
			new DateTime(2024, 12, 31, 15, 59, 0), new DateTime(2024, 12, 31, 16, 0, 0) };
		DateTime firstFrom = closes[0].AddDays(-1);
		var days = TickChunkFeed.PlanDays(closes, firstFrom);
		Check(days.Count == 3, $"one window per bar date, weekend skipped ({days.Count})");
		Check(days[0].FromEt == firstFrom && days[0].ToEt == closes[2], "first window: (first bar - 1 day, last close of the date]");
		Check(days[1].FromEt == days[0].ToEt && days[2].FromEt == days[1].ToEt, "windows contiguous (no gap, no overlap)");
		Check(days[2].ToEt == new DateTime(2024, 12, 31, 16, 0, 0), "last window ends at the chart's last bar 2024-12-31 16:00 (not 00:00, not later)");
		Check(TickChunkFeed.PlanDays(new List<DateTime>(), firstFrom).Count == 0, "no bars: no window");

		// ---- the feed: issue, buffer, release in order, ready / wait logic ----
		var jf = new List<string>();
		var sf = S(c => { }, jf);
		var feed = new TickChunkFeed(sf, days, 2, 4, 1000, 3);
		Check(feed.From == firstFrom && feed.To == closes[7] && feed.Days == 3 && !feed.AllFinished, "feed window = plan");
		var issue = feed.Next(DateTime.UtcNow);
		Check(issue.Count == 2 && issue[0].ReqFrom == days[0].FromEt && issue[0].ReqTo == days[0].ToEt && issue[1].DayIndex == 1, "two days in flight (prefetch), window = plan");
		Check(feed.Next(DateTime.UtcNow).Count == 0, "no third day while two are in flight");
		int wid;
		Check(feed.Ready(closes[0], out wid) == false && wid == issue[0].Id, "bar of an in-flight day: not ready, wait on its chunk");
		Check(feed.Ready(closes[7].AddMinutes(1), out wid) == null, "after the plan: stream rule (null)");
		// day 2 completes first: held until day 1 is done (release in day order)
		feed.OnHistory(issue[1].Id, new List<TickPrint> { TP(closes[3].AddSeconds(-30)) }, true);
		Check(feed.Ready(closes[3], out wid) == false && wid == issue[1].Id, "day 2 done before day 1: not released yet, still a wait");
		// day 1 in two batches; one tick after the window end and one at the window start are excluded and counted
		feed.OnHistory(issue[0].Id, new List<TickPrint> { TP(firstFrom), TP(closes[0].AddSeconds(-20)), TP(closes[0].AddSeconds(-10)) }, false);
		Check(feed.Ready(closes[0], out wid) == false, "partial day: not ready");
		feed.OnHistory(issue[0].Id, new List<TickPrint> { TP(closes[2]), TP(closes[2].AddSeconds(1)) }, true);
		Check(feed.TakeWake() && !feed.TakeWake(), "a completed day wakes the pump once");
		Check(feed.Ready(closes[0], out wid) == true && wid == 0, "day 1 released: ready");
		Check(feed.Ready(closes[4], out wid) == true, "day 2 released after day 1: ready");
		var rr = sf.Aggregate(closes[0].AddMinutes(-1), closes[0], feed.Ready(closes[0], out wid));
		Check(rr.valid && rr.prints == 2, $"bar (15:57,15:58]: two ticks ({rr.prints})");
		rr = sf.Aggregate(closes[1], closes[2], feed.Ready(closes[2], out wid));
		Check(rr.valid && rr.prints == 1, "last bar of day 1: the tick at its close counts; the one after the window never reaches the stream");
		Check(jf.Any(x => x.StartsWith("TICK chunk done day(2024-12-27)") && x.Contains("ticks(3)") && x.Contains("batches(2)") && x.Contains("outOfWindow(2)")
			&& x.Contains("last(2024-12-27 16:00:00.000)")), "chunk done line: ticks, batches, first/last, outOfWindow");
		// day 3: empty response = missing data (not a quiet day), no wait
		var issue3 = feed.Next(DateTime.UtcNow);
		Check(issue3.Count == 1 && issue3[0].DayIndex == 2 && issue3[0].ReqTo == closes[7], "day 3 issued after a slot frees; ends at the last bar");
		Check(!feed.ShouldEnd(issue3[0].Id, false) && feed.ShouldEnd(issue[0].Id, false), "end finished requests only");
		feed.OnHistory(issue3[0].Id, new List<TickPrint>(), true);
		Check(feed.Ready(closes[7], out wid) == false && wid == 0, "empty day: invalid, no wait");
		Check(feed.AllFinished && feed.Pending() == 0, "all days finished");
		DateTime ef, et;
		Check(feed.EmptyDays(out ef, out et) == 1 && ef == issue3[0].ReqFrom && et == issue3[0].ReqTo, "empty session counted (no local 1-tick history), first window kept");
		string mh = TickChunkFeed.MissingHistoryText("@ES", new DateTime(2024, 12, 1, 16, 0, 0), new DateTime(2024, 12, 6, 16, 0, 0));
		Check(mh.Contains("no 1-tick history was returned for @ES from 2024-12-01 16:00 to 2024-12-06 16:00") && mh.Contains("downloading in QuoteManager"),
			"missing-history text names the symbol, the date range and QuoteManager");
		sf.DrainNotes();
		Check(jf.Count(x => x.StartsWith("TICK batch day(")) == 3 && jf.Count(x => x.StartsWith("TICK batch lines capped at 3")) == 1, "batch lines: first 3, then one cap line");
		string sum = feed.SummaryLine("complete");
		Check(sum.Contains("days(3) done(3) failed(0) empty(1) pending(0) ticks(4)") && sum.Contains("last(2024-12-30 08:30:30.000)") && sum.Contains("planTo(2024-12-31 16:00:00)")
			&& sum.Contains("outOfWindow(2)"), "summary line: counts including empty(1), last tick <= plan end");
		// a second isCompleted callback on the empty day (native empty windows fire two) must not recount or re-release
		int doneEmpty = jf.Count(x => x.StartsWith("TICK chunk done") && x.Contains($"id({issue3[0].Id})"));
		feed.OnHistory(issue3[0].Id, new List<TickPrint>(), true);
		sf.DrainNotes();
		DateTime ef2, et2;
		Check(doneEmpty == 1 && jf.Count(x => x.StartsWith("TICK chunk done") && x.Contains($"id({issue3[0].Id})")) == 1, "duplicate empty completion: one chunk done line");
		Check(feed.EmptyDays(out ef2, out et2) == 1 && ef2 == ef && et2 == et, "duplicate empty completion is not counted twice");
		Check(feed.SummaryLine("complete").Contains("empty(1)") && feed.AllFinished && feed.Pending() == 0, "duplicate completion does not reopen or double-advance the plan");
		// stale callbacks (earlier pass ids) are ignored
		feed.OnHistory(5, new List<TickPrint> { TP(closes[7]) }, true);
		Check(feed.SummaryLine("x").Contains("ticks(4)"), "unknown chunk id ignored");

		// failure: split into sub-windows, Ready waits on the sub-chunk; RT day on a live chart stays open
		var sg = S();
		// non-live chart: no chunk is the RT tail (native smoke d798d42 logged rt(True) on the last day); a live chart keeps it
		{
			var fn = new TickChunkFeed(S(), days, 3, 4, 5000, 0, false);
			var all = new List<_OrderFlow.TickChunk>(fn.Next(DateTime.UtcNow));
			Check(all.Count == days.Count && all.All(c => !c.Rt), "non-live chart: every chunk rt(False), including the last session");
			var fl = new TickChunkFeed(S(), days, 3, 4, 6000, 0, true);
			var al = fl.Next(DateTime.UtcNow);
			Check(al.Count == days.Count && al.Last().Rt && al.Take(al.Count - 1).All(c => !c.Rt), "live chart: only the last session is the RT tail");
		}

		var f2 = new TickChunkFeed(sg, days.Take(1).ToList(), 1, 2, 2000, 0);
		var i2 = f2.Next(DateTime.UtcNow);
		f2.OnFail(i2[0].Id, "boom");
		var subs = f2.Next(DateTime.UtcNow);
		Check(subs.Count == 2 && subs[0].Sub == 1 && subs[1].ReqTo == days[0].ToEt, "failed day split in two sub-windows");
		Check(f2.Ready(closes[2], out wid) == false && wid == subs[1].Id, "wait follows the sub-window covering the bar");
		f2.OnHistory(subs[0].Id, new List<TickPrint> { TP(subs[0].ReqTo) }, true);
		f2.OnHistory(subs[1].Id, new List<TickPrint> { TP(closes[2]) }, true);
		Check(f2.Ready(closes[2], out wid) == true && f2.AllFinished, "sub-windows done: ready");
		Check(!f2.ShouldEnd(subs[1].Id, true) && f2.ShouldEnd(subs[1].Id, false), "a live chart keeps its done RT day open; a historical one ends it");
		f2.OnRealtime(subs[1].Id, TP(closes[2].AddMinutes(1)));
		Check(sg.Aggregate(closes[2], closes[2].AddMinutes(1), f2.Ready(closes[2].AddMinutes(1), out wid)).prints == 1, "RT tick after the released RT day reaches the stream");

		// timeout: an in-flight day silent past timeoutSec fails (and splits)
		var f3 = new TickChunkFeed(S(), days.Take(1).ToList(), 1, 4, 3000, 0);
		var i3 = f3.Next(DateTime.UtcNow);
		Check(f3.Timeouts(DateTime.UtcNow, 300).Count == 0, "no timeout before timeoutSec");
		var tl = f3.Timeouts(DateTime.UtcNow.AddSeconds(301), 300);
		Check(tl.Count == 1 && tl[0].Contains("next(split4)") && f3.Next(DateTime.UtcNow).Count == 4, "silent day timed out and split");

		// bounded wait: the loader thread completes the day while the calc thread polls (the P-RC7 pattern)
		var sw4 = S();
		var f4 = new TickChunkFeed(sw4, days.Take(1).ToList(), 1, 4, 4000, 0);
		var i4 = f4.Next(DateTime.UtcNow);
		var loader = Task.Run(() => { System.Threading.Thread.Sleep(150); f4.OnHistory(i4[0].Id, new List<TickPrint> { TP(closes[0].AddSeconds(-1)) }, false);
			System.Threading.Thread.Sleep(50); f4.OnHistory(i4[0].Id, new List<TickPrint> { TP(closes[2]) }, true); });
		var clock = System.Diagnostics.Stopwatch.StartNew(); bool? rdy = false; int wid4 = i4[0].Id;
		while (rdy == false && wid4 != 0 && clock.ElapsedMilliseconds < 5000) { System.Threading.Thread.Sleep(20); rdy = f4.Ready(closes[0], out wid4); }
		loader.Wait();
		Check(rdy == true && clock.ElapsedMilliseconds >= 150, $"wait ends when the day completes ({clock.ElapsedMilliseconds} ms)");
		Check(sw4.Aggregate(closes[0].AddMinutes(-1), closes[0], rdy).prints == 1, "waited bar gets its tick");


		// ---- PlanSessions: CME session windows (chart zone Central): prev 16:00 close .. this 16:00 close ----
		var es = new List<DateTime>();
		for (var t = new DateTime(2024, 12, 1, 17, 1, 0); t <= new DateTime(2024, 12, 2, 16, 0, 0); t = t.AddMinutes(1)) es.Add(t);   // Sun eve + Mon
		for (var t = new DateTime(2024, 12, 2, 17, 1, 0); t <= new DateTime(2024, 12, 3, 16, 0, 0); t = t.AddMinutes(1)) es.Add(t);   // Tue session
		var ses = TickChunkFeed.PlanSessions(es, es[0].AddDays(-1), TimeSpan.FromMinutes(30));
		Check(ses.Count == 2, $"two sessions, not split at midnight ({ses.Count})");
		Check(ses[0].FromEt == new DateTime(2024, 11, 30, 17, 1, 0) && ses[0].ToEt == new DateTime(2024, 12, 2, 16, 0, 0) && ses[0].GlobexDate == new DateTime(2024, 12, 2),
			"Monday session window ends at the 16:00 CT close, labelled Monday");
		Check(ses[1].FromEt == new DateTime(2024, 12, 2, 16, 0, 0) && ses[1].ToEt == new DateTime(2024, 12, 3, 16, 0, 0), "Tuesday window = Mon 16:00 .. Tue 16:00 (halt carries no ticks)");
		var es2 = new List<DateTime>(es); es2.Insert(100, es[99]);   // duplicate ignored
		Check(TickChunkFeed.PlanSessions(es2, es[0].AddDays(-1), TimeSpan.FromMinutes(30)).Count == 2, "duplicate close ignored");
		var gap = new List<DateTime> { new DateTime(2024, 12, 2, 9, 0, 0), new DateTime(2024, 12, 2, 9, 30, 0), new DateTime(2024, 12, 2, 10, 1, 0) };
		Check(TickChunkFeed.PlanSessions(gap, gap[0].AddDays(-1), TimeSpan.FromMinutes(30)).Count == 2, "a gap over 30 min starts a new window; exactly 30 min does not");

		// ---- T-OF1 (toolkit spec §A.2 item 3): the generic F-OF host plans session-gap windows (PlanSessions), the futures base Globex
		// days (PlanGlobexDays). On a CME chart in ET both cut the same sessions; on a stock chart PlanSessions gives one window per day.
		{
			var cme = new List<DateTime>();
			var gxDays = new[] { new DateTime(2024, 12, 2), new DateTime(2024, 12, 3), new DateTime(2024, 12, 5), new DateTime(2024, 12, 6) };   // Wed 12-04 closed
			foreach (var gd in gxDays) for (var t = gd.AddDays(-1).AddHours(18).AddMinutes(1); t <= gd.AddHours(17); t = t.AddMinutes(1)) cme.Add(t);
			var closed = new List<DateTime>();
			var gx = _OrderFlow.PlanGlobexDays(gxDays[0], gxDays[gxDays.Length - 1], d => d == new DateTime(2024, 12, 4), new TimeSpan(17, 0, 0), closed);
			var sp = TickChunkFeed.PlanSessions(cme, cme[0].AddDays(-1), TimeSpan.FromMinutes(30));
			int inGx = 0, inSp = 0, sameDay = 0;
			foreach (var c in cme)
			{
				var mid = c.AddSeconds(-30);
				var g = gx.Where(w => mid >= w.FromEt && mid < w.ToEt).ToList();
				var sw = sp.Where(w => mid > w.FromEt && mid <= w.ToEt).ToList();
				if (g.Count == 1) inGx++;
				if (sw.Count == 1) inSp++;
				if (g.Count == 1 && sw.Count == 1 && g[0].GlobexDate == sw[0].GlobexDate) sameDay++;
			}
			Check(gx.Count == 4 && closed.Count == 1 && sp.Count == 4 && inGx == cme.Count && inSp == cme.Count && sameDay == cme.Count,
				$"T-OF1 CME ET minute bars: Globex days and session-gap windows put every bar in exactly one window, same session label (closed Wed skipped) [{sameDay}/{cme.Count}]");
			var stk = new List<DateTime>();
			for (var d = new DateTime(2024, 12, 2); d <= new DateTime(2024, 12, 6); d = d.AddDays(1)) for (var t = d.AddHours(9).AddMinutes(35); t <= d.AddHours(16); t = t.AddMinutes(5)) stk.Add(t);
			var spS = TickChunkFeed.PlanSessions(stk, stk[0].AddDays(-1), TimeSpan.FromMinutes(30));
			int oneS = stk.Count(c => spS.Count(w => c.AddSeconds(-30) > w.FromEt && c.AddSeconds(-30) <= w.ToEt) == 1);
			Check(spS.Count == 5 && oneS == stk.Count && spS.Select(w => w.GlobexDate).SequenceEqual(Enumerable.Range(0, 5).Select(i => new DateTime(2024, 12, 2).AddDays(i))),
				"T-OF1 stock RTH bars: one session window per trading day, labelled with the day, every bar in exactly one window");
			var schG = new _OrderFlow.TickChunkScheduler(gx, new[] { 0, 1, 2 }, 2, 1, 1000);
			var schS = new _OrderFlow.TickChunkScheduler(spS, new[] { 0, 1, 2 }, 2, 1, 1000);
			Check(schG.Days == 4 && schS.Days == 5, "T-OF1 the chunk scheduler takes either plan unchanged");
		}

		// ---- empty sessions: idempotent completion, per-session Warnings, empty(n) in the summary ----
		var daysE = new List<_OrderFlow.DayChunk>();
		DateTime ePrev = new DateTime(2024, 6, 1, 17, 1, 0);
		for (int i = 0; i < 12; i++)
		{
			DateTime eEnd = new DateTime(2024, 6, 3, 16, 0, 0).AddDays(i);
			daysE.Add(new _OrderFlow.DayChunk { GlobexDate = eEnd.Date, FromEt = ePrev, ToEt = eEnd });
			ePrev = eEnd;
		}
		var je = new List<string>();
		var se = S(null, je);
		var fe = new TickChunkFeed(se, daysE, 2, 0, 3000, 0, false);
		int issuedE = 0;
		while (issuedE < daysE.Count)
		{
			var nxt = fe.Next(DateTime.UtcNow);
			if (nxt.Count == 0) break;
			foreach (var c in nxt)
			{
				fe.OnHistory(c.Id, new List<TickPrint>(), true);
				fe.OnHistory(c.Id, new List<TickPrint>(), true);   // native empty window: a second isCompleted callback
				issuedE++;
			}
		}
		se.DrainNotes();
		DateTime e1f, e1t;
		Check(issuedE == 12 && fe.EmptyDays(out e1f, out e1t) == 12 && e1f == daysE[0].FromEt && e1t == daysE[0].ToEt,
			"12 empty sessions counted once each (duplicates ignored), first window kept");
		var emptyList = fe.EmptySessions();
		Check(emptyList.Count == 12 && emptyList[1].From == daysE[1].FromEt && emptyList[1].To == daysE[1].ToEt
			&& emptyList[11].From == daysE[11].FromEt && emptyList[11].To == daysE[11].ToEt, "empty session list is in order, each window its own");
		Check(je.Count(x => x.StartsWith("TICK chunk done")) == 12, "one chunk done line per session despite duplicate completions");
		string sumE = fe.SummaryLine("complete");
		Check(sumE.Contains("days(12) done(12) failed(0) empty(12) pending(0) ticks(0)") && fe.AllFinished, "summary reports empty(12) on an all-empty plan");

		var warns = TickChunkFeed.EmptySessionWarnings("@ES", emptyList);
		Check(warns.Count == 11, "10 per-session Warnings plus one summary");
		Check(warns[0].Contains("TICK session 2024-06-01 17:01..2024-06-03 16:00 completed empty (empty sessions so far 1)")
			&& warns[0].Contains("no 1-tick history was returned for @ES from 2024-06-01 17:01 to 2024-06-03 16:00")
			&& warns[0].Contains("downloading in QuoteManager")
			&& !warns[0].Contains("2024-06-14"), "first Warning names session 1's window, not the whole plan");
		Check(warns[1].Contains("empty sessions so far 2")
			&& warns[1].Contains($"from {daysE[1].FromEt:yyyy-MM-dd HH:mm} to {daysE[1].ToEt:yyyy-MM-dd HH:mm}")
			&& warns[1].Contains($"TICK session {daysE[1].FromEt:yyyy-MM-dd HH:mm}..{daysE[1].ToEt:yyyy-MM-dd HH:mm}"),
			"second Warning is session 2, count 2");
		Check(warns[9].Contains("empty sessions so far 10")
			&& warns[9].Contains($"from {daysE[9].FromEt:yyyy-MM-dd HH:mm} to {daysE[9].ToEt:yyyy-MM-dd HH:mm}"),
			"tenth Warning is session 10");
		Check(warns[10] == TickChunkFeed.EmptySessionsCappedWarning(12) && warns[10].Contains("12 sessions completed empty"),
			"one summary Warning after the cap, with the full empty count");
		Check(TickChunkFeed.EmptySessionWarnings("@ES", emptyList.GetRange(0, 5)).Count == 5, "five empty sessions: five Warnings, no summary");
		Check(TickChunkFeed.EmptySessionWarnings("@ES", emptyList.GetRange(0, 10)).Count == 10, "exactly the cap: no summary");

		// ---- fail fast: no callback at all within firstCallbackSec ----
		var i0 = new DateTime(2026, 1, 1, 12, 0, 0);
		Check(!TickChunkFeed.NoCallbackTimeout(0, DateTime.MinValue, i0, 30), "nothing issued: no timeout");
		Check(!TickChunkFeed.NoCallbackTimeout(0, i0, i0.AddSeconds(29), 30), "29 s: keep waiting");
		Check(TickChunkFeed.NoCallbackTimeout(0, i0, i0.AddSeconds(30), 30), "30 s, no callback: give up");
		Check(!TickChunkFeed.NoCallbackTimeout(1, i0, i0.AddSeconds(300), 30), "a callback arrived: never the fail-fast");
		var badc2 = new TickConfig { sessionGapMinutes = 0, firstCallbackSec = 0 }.Validate();
		Check(badc2 != null && badc2.Contains("sessionGapMinutes=0") && badc2.Contains("firstCallbackSec=0"), "Validate session gap / first callback");

		// ---- CS-7 entry-blocked log: once per trading day and rule ----
		var dl = new DailyOnceLog(); var d1 = new DateTime(2024, 3, 13); int logged = 0;
		for (int i = 0; i < 300; i++) if (dl.ShouldLog(d1, "at/after FlatBy(15:55:00)")) logged++;
		Check(logged == 1 && dl.Suppressed == 299, "same rule, same day: one line");
		Check(dl.ShouldLog(d1, "DailyLossStopR(2) reached: -2.10 R") && !dl.ShouldLog(d1, "DailyLossStopR(2) reached: -2.40 R"), "rule key ignores changing numbers");
		Check(dl.ShouldLog(d1.AddDays(1), "at/after FlatBy(15:55:00)"), "new trading day: logged again");
		Check(DailyOnceLog.RuleOf("at/after FlatBy(15:55:00)") == "at/after FlatBy" && DailyOnceLog.RuleOf("plain") == "plain", "RuleOf");

		// ---- Skip log tally (_CustomSignal.logSkip): first of each reason per day, day summary on the day change, run total at the end ----
		var skSt = new SkipTally(); string skDay; int skFirsts = 0;
		for (int i = 0; i < 500; i++) if (skSt.Add(d1, "risk budget", out skDay)) skFirsts++;
		Check(skFirsts == 1 && skSt.Total == 500 && skSt.Dirty, "SkipTally: 500 skips, one reason, one day: one first-of-day, all counted");
		Check(skSt.Add(d1, "gate ValueMigration blocked", out skDay) && skDay == null, "SkipTally: a second reason is its own first-of-day");
		bool skF2 = skSt.Add(d1.AddDays(1), "risk budget", out skDay);
		Check(skF2 && skDay == "skip summary 2024-03-13: gate ValueMigration blocked=1, risk budget=500", "SkipTally: a new day hands back the finished day's summary and opens the reason again: " + skDay);
		var skFl = skSt.Flush();
		Check(skFl.Count == 2 && skFl[0] == "skip summary 2024-03-14: risk budget=1" && skFl[1] == "skip summary (run): gate ValueMigration blocked=1, risk budget=501, total=502" && !skSt.Dirty, "SkipTally: Flush writes the last day and the run total");
		Check(skSt.Flush().Count == 0, "SkipTally: a second Flush with nothing new writes nothing");
		skSt.Reset(); Check(skSt.Total == 0 && skSt.RunLine() == null && skSt.FlushDay() == null, "SkipTally: Reset clears the run");
		var skDayFlush = new SkipTally(); string skUnused;
		skDayFlush.Add(d1, "risk budget", out skUnused);
		Check(skDayFlush.OnDay(d1) == null, "SkipTally.OnDay same day: no line");
		Check(skDayFlush.OnDay(d1.AddDays(1)) == "skip summary 2024-03-13: risk budget=1", "SkipTally.OnDay a new day writes the previous day's summary without a new skip");
		Check(skDayFlush.OnDay(d1.AddDays(2)) == null, "SkipTally.OnDay a quiet day writes nothing");
		var skAfter = skDayFlush.Flush();
		Check(skAfter.Count == 1 && skAfter[0] == "skip summary (run): risk budget=1, total=1", "SkipTally: after OnDay, Flush writes only the run total (the last quiet day has no counts)");

		// RUN-END flush then a same-day skip (the last chart bar sits in the Globex day of the evening before): counted, but not a first occurrence
		{
			var skPost = new SkipTally(); string skPostDay; DateTime skPostD = new DateTime(2024, 12, 31);
			Check(skPost.Add(skPostD, "flow quality", out skPostDay), "SkipTally after-flush: the first skip of the day is a first-of-day");
			Check(skPost.Flush().Count == 2, "SkipTally after-flush: RUN-END Flush writes the day and the run lines");
			Check(!skPost.Add(skPostD, "flow quality", out skPostDay) && skPostDay == null, "SkipTally after-flush: the same reason on the same day after Flush is not logged again");
			Check(skPost.Add(skPostD, "risk budget", out skPostDay), "SkipTally after-flush: a different reason on that day is still a first");
			Check(skPost.Total == 3 && skPost.Dirty, "SkipTally after-flush: both later skips are counted and the tally is dirty again");
			Check(skPost.Add(skPostD.AddDays(1), "flow quality", out skPostDay) && skPostDay != null, "SkipTally after-flush: a new day opens the reason again");
		}

		// RB-48: a skipped cross is counted once under the host reason (not also under the sizing helpers)
		{
			var once = new SkipTally(); string unused; int firsts = 0; const int n = 8176;
			var day = new DateTime(2024, 6, 3);
			for (int i = 0; i < n; i++) if (once.Add(day, "size 0 (risk too small for min stop)", out unused)) firsts++;
			Check(firsts == 1 && once.Total == n, "RB-48 SkipTally: 8176 skipped crosses count once each under the host reason (total=" + once.Total + ")");
			var lines = once.Flush();
			Check(lines.Count == 2 && lines[0] == "skip summary 2024-06-03: size 0 (risk too small for min stop)=8176" && lines[1] == "skip summary (run): size 0 (risk too small for min stop)=8176, total=8176", "RB-48 SkipTally: the daily and run summaries name only that one reason: " + string.Join(" | ", lines));
			Check(!lines.Any(l => l.Contains("equityBasedPositionSize") || l.Contains("riskBasedPositionSize")), "RB-48 SkipTally: helper size-0 reasons are not in the summary");
			var triple = new SkipTally();
			for (int i = 0; i < n; i++)
			{
				triple.Add(day, "size 0 (equityBasedPositionSize)", out unused);
				triple.Add(day, "size 0 (risk too small for min stop)", out unused);
				triple.Add(day, "size 0 (riskBasedPositionSize)", out unused);
			}
			Check(triple.Total == 3 * n, "RB-48 contrast: logging the helper reasons as well would triple-count (total=" + triple.Total + ")");
		}

		// ================= T-OF2: one Trade request, two consumers (spec item 7, acceptance 4, decision E3) =================
		{
			// the opt-out defaults to sharing (spec: shared when both are on, FlowCfg.ShareTradeTicksWithTick = true)
			Check(new _OrderFlow.FlowConfig().ShareTradeTicksWithTick, "T-OF2: FlowCfg.ShareTradeTicksWithTick defaults to true (shared when both are on)");

			// the decision: every condition that keeps the requests apart names itself; the all-clear shares
			var ok = new TradeShareInputs { TickEnabled = true, FlowEnabled = true, OptIn = true, FlowUsesDataLoader = true, FlowChunked = true, TickChunked = true, FromToChart = true, FlowSkipsLateDays = false, FlowLoaderStarted = false };
			Check(TradeTickShare.Decline(ok) == null, "T-OF2 decide: both on, defaults, chunked FromTo chart -> share");
			var dx = ok; dx.TickEnabled = false; Check(TradeTickShare.Decline(dx) == "M-TICK is off", "T-OF2 decide: M-TICK off");
			dx = ok; dx.FlowEnabled = false; Check(TradeTickShare.Decline(dx) == "F-OF is off", "T-OF2 decide: F-OF off");
			dx = ok; dx.OptIn = false; Check(TradeTickShare.Decline(dx).Contains("ShareTradeTicksWithTick=false"), "T-OF2 decide: opt-out");
			dx = ok; dx.FlowUsesDataLoader = false; Check(TradeTickShare.Decline(dx).Contains("not DataLoader"), "T-OF2 decide: F-OF tick source not DataLoader");
			dx = ok; dx.FlowChunked = false; Check(TradeTickShare.Decline(dx).Contains("TickChunkByDay=false"), "T-OF2 decide: F-OF legacy single request");
			dx = ok; dx.TickChunked = false; Check(TradeTickShare.Decline(dx).Contains("TickConfig.chunkByDay=false"), "T-OF2 decide: M-TICK BarsBack A/B request");
			dx = ok; dx.FromToChart = false; Check(TradeTickShare.Decline(dx).Contains("not FromTo"), "T-OF2 decide: non-FromTo chart");
			dx = ok; dx.FlowSkipsLateDays = true; Check(TradeTickShare.Decline(dx).Contains("skips late days"), "T-OF2 decide: F-OF Skip-late mode (a skipped day would leave M-TICK without ticks)");
			dx = ok; dx.FlowLoaderStarted = true; Check(TradeTickShare.Decline(dx).Contains("already started"), "T-OF2 decide: F-OF loader already running");
			var cfgSkip = new _OrderFlow.FlowConfig();
			Check(cfgSkip.TickChunkLate == _OrderFlow.ETickChunkLate.Skip && cfgSkip.TickChunkWaitMs == 0, "T-OF2: the F-OF defaults are Skip-late with no wait (the host declines sharing on them and says so)");

			// one request instead of two, identical outputs
			ShareSim shared = RunShareSim(true, 11), apart = RunShareSim(false, 11);
			int windows = TickChunkFeed.PlanSessions(Enumerable.Range(11, 5).SelectMany(dd => Enumerable.Range(0, 78).Select(i => new DateTime(2024, 3, dd, 9, 35, 0).AddMinutes(5 * i))), new DateTime(2024, 3, 10, 9, 35, 0), TimeSpan.FromMinutes(30)).Count;
			Check(windows == 5, "T-OF2 sim: five session windows (got " + windows + ")");
			Check(shared.OfTradeRequests == windows && shared.TickRequests == 0, $"T-OF2 shared: one Trade request per window (of {shared.OfTradeRequests}, tick {shared.TickRequests})");
			Check(apart.OfTradeRequests == windows && apart.TickRequests == windows, $"T-OF2 opted out: two Trade requests per window (of {apart.OfTradeRequests}, tick {apart.TickRequests})");
			Check(shared.Ledger == "TRADE-REQ 1-tick Trade requests issued this pass: of(5) tick(0) total(5) shared(True)", "T-OF2 ledger line, shared: " + shared.Ledger);
			Check(apart.Ledger == "TRADE-REQ 1-tick Trade requests issued this pass: of(5) tick(5) total(10) shared(False)", "T-OF2 ledger line, opted out: " + apart.Ledger);
			Check(shared.Bars.Count == apart.Bars.Count && shared.Bars.Count > 300, "T-OF2 sim: same bar count");
			int diff = 0; for (int i = 0; i < shared.Bars.Count && i < apart.Bars.Count; i++) if (!SameStats(shared.Bars[i], apart.Bars[i])) diff++;
			Check(diff == 0, $"T-OF2: M-TICK outputs of every bar identical to a separate request ({diff} differ)");
			Check(shared.Bars.Count(b => b.valid) > 250 && shared.Bars.Count(b => !b.valid) == 78, "T-OF2: the tickless Thursday is invalid in both (valid " + shared.Bars.Count(b => b.valid) + ")");
			Check(shared.Bars.Sum(b => b.prints) == apart.Bars.Sum(b => b.prints) && shared.Bars.Sum(b => b.prints) > 1000, "T-OF2: same print total");
			// F-OF: the same chunks, requests and delivered Trade ticks either way (the F-OF side is not touched by sharing)
			Check(shared.OfDelivered.Count == apart.OfDelivered.Count && shared.OfDelivered.Zip(apart.OfDelivered, (x, y) => x.t == y.t && x.p == y.p && x.s == y.s).All(b => b), "T-OF2: F-OF receives the identical Trade tick sequence in both modes");
			ShareSim shared2 = RunShareSim(true, 99), apart2 = RunShareSim(false, 99);
			int diff2 = 0; for (int i = 0; i < shared2.Bars.Count; i++) if (!SameStats(shared2.Bars[i], apart2.Bars[i])) diff2++;
			Check(diff2 == 0 && shared2.OfTradeRequests * 2 == apart2.OfTradeRequests + apart2.TickRequests, $"T-OF2: second seed identical ({diff2} differ) and half the Trade requests");
		}

		// TradeReady: the F-OF scheduler answers M-TICK's readiness like TickChunkFeed.Ready (done+released+non-empty, waitId while loading, null past the plan)
		{
			var tr0 = new DateTime(2024, 3, 11, 9, 35, 0);
			var dd = new List<_OrderFlow.DayChunk> {
				new _OrderFlow.DayChunk { GlobexDate = new DateTime(2024, 3, 11), FromEt = tr0.AddDays(-1), ToEt = new DateTime(2024, 3, 11, 16, 0, 0) },
				new _OrderFlow.DayChunk { GlobexDate = new DateTime(2024, 3, 12), FromEt = new DateTime(2024, 3, 11, 16, 0, 0), ToEt = new DateTime(2024, 3, 12, 16, 0, 0) } };
			var sc = new _OrderFlow.TickChunkScheduler(dd, new[] { 0, 1, 2 }, 2, 4, 100);
			int w;
			Check(sc.TradeReady(tr0, out w) == false && w != 0, "TradeReady: pending, not yet issued: not ready, waits on the chunk id (as TickChunkFeed.Ready)");
			var iss = sc.Next(DateTime.MinValue, false, null);
			var t0 = iss.First(c => c.Stream == 0 && c.DayIndex == 0);
			Check(sc.TradeReady(tr0, out w) == false && w == t0.Id, "TradeReady: in flight: not ready, waits on the Trade chunk id");
			sc.Complete(t0, true, 5, null);
			Check(sc.TradeReady(tr0, out w) == false && w == t0.Id, "TradeReady: done but not released: still waits");
			sc.ReleasableInOrder();
			Check(sc.TradeReady(tr0, out w) == true && w == 0, "TradeReady: done and released: ready");
			Check(sc.TradeReady(new DateTime(2024, 3, 11, 16, 0, 0), out w) == true, "TradeReady: the window's last bar (ToEt inclusive) is covered");
			Check(sc.TradeReady(new DateTime(2024, 3, 13, 9, 0, 0), out w) == null && w == 0, "TradeReady: past the plan: null (stream rule)");
			var t1 = iss.First(c => c.Stream == 0 && c.DayIndex == 1);
			sc.Complete(t1, false, 0, null);   // first failure: split into 4 sub-windows
			Check(sc.TradeReady(new DateTime(2024, 3, 12, 10, 0, 0), out w) == false && w != 0 && w != t1.Id, "TradeReady: a failed day waits on its first sub-window");
			foreach (var sub in sc.Next(DateTime.MinValue, false, null).Where(c => c.Stream == 0)) sc.Complete(sub, true, 3, null);
			sc.ReleasableInOrder();
			Check(sc.TradeReady(new DateTime(2024, 3, 12, 10, 0, 0), out w) == true, "TradeReady: after the sub-windows are done and released: ready");
			var sce = new _OrderFlow.TickChunkScheduler(dd.Take(1).ToList(), new[] { 0 }, 1, 0, 200);
			var ce = sce.Next(DateTime.MinValue, false, null)[0]; sce.Complete(ce, true, 0, null); sce.ReleasableInOrder();
			Check(sce.TradeReady(tr0, out w) == false && w == 0, "TradeReady: a day with no tick is missing data, not ready, nothing to wait for");
			var scs = new _OrderFlow.TickChunkScheduler(dd, new[] { 0 }, 1, 0, 300);
			scs.Next(new DateTime(2024, 3, 11, 16, 0, 0), true, new List<_OrderFlow.TickChunk>());   // skip-late is never combined with sharing; a Skipped chunk is not ready
			Check(scs.TradeReady(tr0, out w) == false && w == 0, "TradeReady: a Skipped (late) chunk is not ready and nothing is worth waiting for");
			Check(new _OrderFlow.TickChunkScheduler(new List<_OrderFlow.DayChunk>(), new[] { 0 }, 1, 0, 1).TradeReady(tr0, out w) == false, "TradeReady: empty plan: not ready");
		}

		// SharedTradeFeed: the same window rules as TickChunkFeed.OnHistory, RT only when TickConfig.realTime
		{
			var stf = S(); var sh = new SharedTradeFeed(stf, true, T0.AddMinutes(10));
			sh.History(new List<TickPrint> { TP(T0), TP(T0.AddSeconds(1)), TP(T0.AddMinutes(10)), TP(T0.AddMinutes(10).AddSeconds(1)) }, T0);
			Check(sh.HistoryForwarded == 2 && sh.OutOfWindow == 2, $"SharedTradeFeed: (reqFrom, planTo] only (kept {sh.HistoryForwarded}, out {sh.OutOfWindow})");
			sh.Realtime(TP(T0.AddMinutes(11)));
			Check(sh.RealtimeForwarded == 1, "SharedTradeFeed: real-time tick forwarded when TickConfig.realTime");
			var r5 = stf.Aggregate(T0, T0.AddMinutes(11), null);
			Check(r5.valid && r5.prints == 3, "SharedTradeFeed: the forwarded ticks reach the stream (3 prints)");
			var stf2 = S(); var shOff = new SharedTradeFeed(stf2, false, T0.AddMinutes(10));
			shOff.Realtime(TP(T0.AddMinutes(11)));
			Check(shOff.RealtimeForwarded == 0 && shOff.Line("x").Contains("realtimeOff(1)"), "SharedTradeFeed: TickConfig.realTime=false drops the real-time tick (counted)");
			shOff.History(null, T0); shOff.History(new List<TickPrint>(), T0);
			Check(shOff.HistoryForwarded == 0, "SharedTradeFeed: null / empty batch is a no-op");
		}

		// Reset clears everything
		s.Reset(); Check(!s.HistoryComplete && !s.Last.valid, "Reset");

		// ---- T-OF2: the empty-session Warning on the shared path (from the F-OF Trade chunks, M-TICK's own session windows) ----
		{
			// @ES 5m, 2024-11-04..11-29 chart, Exchange zone: the native check's opted-out run logged
			// "TICK session 2024-11-02 17:05..2024-11-04 16:00 completed empty (empty sessions so far 1)". The first Data1 bar is Sun 11-03 17:05.
			var tickDays = new List<_OrderFlow.DayChunk>();
			DateTime prev = new DateTime(2024, 11, 2, 17, 5, 0);
			for (DateTime d = new DateTime(2024, 11, 4); d <= new DateTime(2024, 11, 29); d = d.AddDays(1))
			{
				if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
				DateTime end = d == new DateTime(2024, 11, 29) ? new DateTime(2024, 11, 29, 12, 15, 0) : d.AddHours(16);
				tickDays.Add(new _OrderFlow.DayChunk { GlobexDate = d, FromEt = prev, ToEt = end });
				prev = end;
			}
			Check(tickDays.Count == 20, "T-OF2 empty: 20 M-TICK sessions (got " + tickDays.Count + ")");
			// F-OF Globex-day plan on the futures host (Eastern plan clock, 17:00 ET boundary = 16:00 CT): Monday 11-04 starts Sun 11-03 16:00 CT,
			// the RT day ends a day past the last bar
			var ofDays = _OrderFlow.PlanGlobexDays(new DateTime(2024, 11, 4), new DateTime(2024, 11, 29), null, new TimeSpan(17, 0, 0));
			Check(ofDays.Count == 20, "T-OF2 empty: 20 F-OF Globex days (got " + ofDays.Count + ")");
			var ofSched = new _OrderFlow.TickChunkScheduler(ofDays, new[] { 0, 1, 2 }, 2, 0, 7000);
			var shE = new SharedTradeFeed(S(), true, new DateTime(2024, 11, 29, 12, 15, 0));
			shE.SetReferenceSessions(tickDays);
			shE.ObserveTradeChunks(ofSched);
			Check(shE.EmptySessions().Count == 0 && !shE.TradeChunksFinished, "T-OF2 empty: nothing issued yet, no empty session");
			int issued = 0;
			foreach (_OrderFlow.TickChunk c in ofSched.Next(DateTime.MinValue, false, null))
			{
				c.ReqFrom = c.FromEt.AddHours(-1); c.ReqTo = c.Rt ? c.ToEt.AddDays(1).AddHours(-1) : c.ToEt.AddHours(-1);   // ET plan -> CT request zone
				issued++;
			}
			Check(issued == 6, "T-OF2 empty: 2 days x 3 streams issued (got " + issued + ")");
			foreach (_OrderFlow.TickChunk c in ofSched.All())
				if (c.State == _OrderFlow.ChunkState.InFlight) ofSched.Complete(c, true, c.Stream == 0 && c.DayIndex == 0 ? 0 : 100, null);
			shE.ObserveTradeChunks(ofSched);
			var emp = shE.EmptySessions();
			Check(emp.Count == 1, "T-OF2 empty: the empty Monday Trade chunk (Bid/Ask ignored) is one empty session (got " + emp.Count + ")");
			var wl = TickChunkFeed.EmptySessionWarnings("@ES", emp);
			Check(wl.Count == 1 && wl[0] == "TICK session 2024-11-02 17:05..2024-11-04 16:00 completed empty (empty sessions so far 1): " +
				"no 1-tick history was returned for @ES from 2024-11-02 17:05 to 2024-11-04 16:00: the 1-tick data may need downloading in QuoteManager for that window before the backtest. " +
				"Bars of empty sessions stay invalid", "T-OF2 empty: shared-path Warning text = the opted-out text: " + (wl.Count > 0 ? wl[0] : "-"));
			shE.ObserveTradeChunks(ofSched); shE.ObserveTradeChunks(ofSched);
			Check(shE.EmptySessions().Count == 1, "T-OF2 empty: re-reading the chunks (every bar) does not repeat the session");

			// every day empty: cap 10 per-session Warnings, then one summary once all Trade chunks are finished
			var ofAll = new _OrderFlow.TickChunkScheduler(ofDays, new[] { 0, 1, 2 }, 4, 0, 8000);
			var shAll = new SharedTradeFeed(S(), true, new DateTime(2024, 11, 29, 12, 15, 0));
			shAll.SetReferenceSessions(tickDays);
			int guardE = 0;
			while (guardE++ < 100)
			{
				var nx = ofAll.Next(DateTime.MinValue, false, null);
				if (nx.Count == 0) break;
				foreach (_OrderFlow.TickChunk c in nx) { c.ReqFrom = c.FromEt.AddHours(-1); c.ReqTo = c.Rt ? c.ToEt.AddDays(1).AddHours(-1) : c.ToEt.AddHours(-1); ofAll.Complete(c, true, c.Stream == 0 ? 0 : 7, null); }
			}
			shAll.ObserveTradeChunks(ofAll);
			var empAll = shAll.EmptySessions();
			Check(empAll.Count == 20 && shAll.TradeChunksFinished, "T-OF2 empty: 20 empty Trade days, all finished (got " + empAll.Count + ", finished " + shAll.TradeChunksFinished + ")");
			var wlAll = TickChunkFeed.EmptySessionWarnings("@ES", empAll);
			Check(wlAll.Count == 11 && wlAll[10] == TickChunkFeed.EmptySessionsCappedWarning(20), "T-OF2 empty: 10 per-session Warnings + one summary, as opted out");
			bool ordered = true;
			for (int i = 0; i < empAll.Count; i++) if (empAll[i].From != tickDays[i].FromEt || empAll[i].To != tickDays[i].ToEt) ordered = false;
			Check(ordered, "T-OF2 empty: each empty day names its own M-TICK session window, in order");

			// split retry: a Trade day replaced by sub-windows, all done and empty -> one empty session; a sub-window with ticks -> not empty
			var sp = new _OrderFlow.TickChunkScheduler(ofDays.GetRange(0, 2), new[] { 0 }, 2, 2, 9000);
			var shSp = new SharedTradeFeed(S(), true, new DateTime(2024, 11, 29, 12, 15, 0));
			var nx0 = sp.Next(DateTime.MinValue, false, null);
			foreach (_OrderFlow.TickChunk c in nx0) { c.ReqFrom = c.FromEt; c.ReqTo = c.ToEt; sp.Complete(c, false, 0, null); }
			shSp.ObserveTradeChunks(sp);
			Check(shSp.EmptySessions().Count == 0, "T-OF2 empty: a failed day replaced by sub-windows is not completed empty");
			foreach (_OrderFlow.TickChunk c in sp.Next(DateTime.MinValue, false, null)) { c.ReqFrom = c.FromEt; c.ReqTo = c.ToEt; sp.Complete(c, true, c.DayIndex == 1 && c.Sub == 2 ? 5 : 0, null); }
			shSp.ObserveTradeChunks(sp);
			Check(shSp.EmptySessions().Count == 1 && shSp.EmptySessions()[0].From == ofDays[0].FromEt, "T-OF2 empty: empty sub-windows of one day are one empty session; a day with a tick is not (got " + shSp.EmptySessions().Count + ")");
		}


		Console.WriteLine($"TickTests: {s_pass} passed, {s_fail} failed");
		Environment.Exit(s_fail == 0 ? 0 : 1);
	}
}
