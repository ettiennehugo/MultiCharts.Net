using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

// G0-F PR-F1 (specs/g0-fib-mtf-spec.md rev 1.5.5): T-F10 and T-F22 on the <fib-feed> region (FibHtfFeed) of _FibLevels.Function.CS.
static partial class Program
{
	static void FibFeedTests()
	{
		var t1 = new DateTime(2024, 3, 5, 10, 7, 0);
		// T-F10: HtfClosedIndex rule -> newest closed bar number
		Check(FibHtfFeed.ClosedBarNumber(50, true, false, t1.AddMinutes(8), t1) == 50, "T-F10 Status Close -> bar 0 is fed whatever its time");
		Check(FibHtfFeed.ClosedBarNumber(50, false, true, t1.AddMinutes(-7), t1) == 50 && FibHtfFeed.ClosedBarNumber(50, false, true, t1, t1) == 50, "T-F10 Status None with t2 <= t1 -> fed");
		Check(FibHtfFeed.ClosedBarNumber(50, false, true, t1.AddMinutes(8), t1) == 49, "T-F10 Status None with t2 > t1 -> not fed (bar 1)");
		Check(FibHtfFeed.ClosedBarNumber(50, false, false, t1.AddMinutes(-7), t1) == 49, "T-F10 Open / Inside (forming) -> not fed");

		// T-F10: skip / feed one / replay oldest first; each number exactly once
		var f = new FibHtfFeed(3);
		var p = f.Plan(0, 10, 3);
		Check(p.action == EFibFeedAction.Replay && p.first == 7 && p.last == 10 && p.dropped == 6 && p.Count == 4, "T-F10 first call: replay what the host can read (maxBack), older bars counted as dropped");
		for (int n = p.first; n <= p.last; n++) f.Fed(0, n);
		p = f.Plan(0, 10, 50); Check(p.action == EFibFeedAction.Skip && p.Count == 0, "T-F10 n <= m -> skip");
		p = f.Plan(0, 9, 50); Check(p.action == EFibFeedAction.Skip, "T-F10 an older n (one-call map-back, M-MTF R3) -> skip");
		p = f.Plan(0, 11, 50); Check(p.action == EFibFeedAction.FeedOne && p.first == 11 && p.last == 11 && p.dropped == 0, "T-F10 n = m + 1 -> feed one");
		f.Fed(0, 11);
		p = f.Plan(0, 14, 50); Check(p.action == EFibFeedAction.Replay && p.first == 12 && p.last == 14 && p.dropped == 0, "T-F10 n > m + 1 -> replay m+1..n oldest first");
		bool threw = false; try { f.Fed(0, 11); } catch (InvalidOperationException) { threw = true; }
		Check(threw, "T-F10 a bar number is never fed twice");
		Check(f.LastFed(1) == 0 && f.Plan(1, 3, 50).first == 1, "T-F10 slots are independent");
		// simulation: random HTF progress with map-backs; every closed bar fed exactly once, in order
		var rnd = new Random(9); var fs = new FibHtfFeed(1); var fed = new List<int>(); int cur = 1;
		for (int call = 0; call < 2000; call++)
		{
			if (rnd.NextDouble() < 0.3) cur += rnd.Next(1, 4);
			int n = cur - (rnd.NextDouble() < 0.2 ? 1 : 0);
			var q = fs.Plan(0, n, 1000);
			for (int k = q.first; q.Count > 0 && k <= q.last; k++) { fs.Fed(0, k); fed.Add(k); }
		}
		Check(fed.Count > 100 && fed.SequenceEqual(Enumerable.Range(1, fed.Count)), "T-F10 simulation: each bar number fed exactly once, oldest first (" + fed.Count + " bars)");

		// T-F22: strictly after: the set changed on Data1 call k is published at the start of call k+1
		var g = new FibHtfFeed(1); long rev = 0;
		Check(!g.BeginCall() && g.Published == -1, "T-F22 nothing published before the first change");
		g.Hold(rev);                  // call 1: core revision 0 (no set yet)
		Check(g.BeginCall() && g.Published == 0, "T-F22 initial revision published on the next call");
		rev = 1; g.Hold(rev);         // call 2: a τ-bar closed and confirmed a swing -> revision 1
		Check(g.Published == 0 && g.HasPending, "T-F22 on the Data1 bar where the τ-bar closed, the published set is still the old one");
		Check(g.BeginCall() && g.Published == 1, "T-F22 it changes on the next Data1 bar");
		g.Hold(1);
		Check(!g.HasPending && !g.BeginCall() && g.Published == 1, "T-F22 no change -> nothing pending");
		g.Hold(2); g.Hold(3);
		Check(g.BeginCall() && g.Published == 3, "T-F22 several changes on one call publish once, the latest revision");

		// T-F22 daily release rule (B-R4-1, B-R51-1)
		var d0 = new DateTime(2024, 3, 5);
		Check(FibHtfFeed.DailyReleased(5, false, d0.AddDays(1), d0) == 4, "T-F22 calendar-keyed host: the newest daily is never released by Data1 time; daily k needs daily k+1");
		Check(FibHtfFeed.DailyReleased(5, true, d0.AddDays(1), d0) == 5, "T-F22 Globex-keyed host: a Data1 bar of a later trading day releases the newest daily");
		Check(FibHtfFeed.DailyReleased(5, true, d0, d0) == 4, "T-F22 Globex-keyed host, same trading day: the forming daily is not released");
		// B-R51-1: Globex-template daily for trading day 03-05 stamped 18:00 on 03-04; calendar key = 03-04. Data1 bars after midnight and during
		// the 03-05 RTH session have key 03-05 > 03-04, but on a calendar-keyed host the bar is fed only when daily k+1 exists.
		var stamp = new DateTime(2024, 3, 4, 18, 0, 0); var fd = new FibHtfFeed(1); fd.Fed(0, 9);
		var after = new[] { new DateTime(2024, 3, 5, 0, 1, 0), new DateTime(2024, 3, 5, 10, 0, 0), new DateTime(2024, 3, 5, 15, 59, 0) };
		bool any = false; foreach (var t in after) { var q = fd.Plan(0, FibHtfFeed.DailyReleased(10, false, t.Date, stamp.Date), 50); any |= q.Count > 0; }
		var q2 = fd.Plan(0, FibHtfFeed.DailyReleased(11, false, new DateTime(2024, 3, 5, 18, 1, 0).Date, new DateTime(2024, 3, 5, 18, 0, 0).Date), 50);
		Check(!any && q2.action == EFibFeedAction.FeedOne && q2.first == 10, "T-F22 B-R51-1: not released after midnight or during the next RTH session; fed when daily k+1 exists");
		// replayed dailies follow the same rule: daily 10..12 missed, newest (13) forming -> replay 10..12 only (all stamped with this call's Data1 time by the host)
		var fr = new FibHtfFeed(1); fr.Fed(0, 9);
		var q3 = fr.Plan(0, FibHtfFeed.DailyReleased(13, false, d0, d0), 50);
		Check(q3.action == EFibFeedAction.Replay && q3.first == 10 && q3.last == 12, "T-F22 replayed dailies stop before the unreleased newest daily");
	}
}
