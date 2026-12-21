using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

static partial class Program
{
	static int CountAdd(List<string> j, string frag) { return j.Count(x => x.Contains(frag)); }

	static void AddLegsGateTests()
	{
		// ---------- T-P51 gates ----------
		{
			// weekly halve: two losing trades? drive weekR via closed trades of -1.6R twice
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			// open with R$ 250 x 10 = 2500
			var o = V(0, EPortState.Armed, 1, 250, 10); o.stamp = AT; m.Decide(D0, B1M, true, L(o));
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			m.Decide(D0, B1M, true, L(POS(0, 0, 0, -4000)));   // -1.6R
			var o2 = V(0, EPortState.Armed, 1, 250, 10); o2.stamp = AT; m.Decide(D0, B1M, true, L(o2));
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000, -4000)));
			m.Decide(D0.AddDays(1), B1M, true, L(POS(0, 0, 0, -8000)));   // -1.6R -> week -3.2 -> halve (new session: no session stop)
			var o3 = V(0, EPortState.Armed, 1, 250, 10); o3.stamp = AT; var di = m.Decide(D0.AddDays(1), B1M, true, L(o3));
			m.Decide(D0.AddDays(1), B1M, true, L(POS(0, 10, 2000, -8000)));
			var d = m.Decide(D0.AddDays(1), B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010)));
			Check(!d[0].allowEntries && d[0].reason == "ADD-BLOCKED weeklyHalve" && d[0].entryContracts == -1 && CountAdd(j, "ADD-BLOCKED reason=weeklyHalve mult=0.5") == 1, $"T-P51: weekly halve blocks the add ({di[0].reason} {di[0].entryContracts} / {d[0].reason} {string.Join("|", j.Where(x => x.Contains("weekly")))})");
		}
		// ddStep via book drawdown: Starter stage 1 at 3%
		{
			var j = new List<string>(); var m = AM(j, c => { c.addSizing = EAddSizing.CodeQty; c.dailyLossStop = 0.5; c.dailyLossFlatten = 0.6; });
			var o = V(0, EPortState.Armed, 1, 250, 10); o.stamp = AT; m.Decide(D0, B1M, true, L(o));
			var p = POS(0, 10, 2000); p.pnl = 0; m.Decide(D0, B1M, true, L(p));
			// drawdown of the book: equity = sum of initial? book uses views eq
			var q = POS(0, 10, 2000); q.pnl = -40000; var dq = m.Decide(D0, B1M, true, L(q));
			var a = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); a.pnl = -40000;
			var d = m.Decide(D0, B1M, true, L(a));
			Check(!d[0].allowEntries && d[0].reason == "ADD-BLOCKED ddStep" && CountAdd(j, "PORT Warning: ADD-BLOCKED reason=ddStep mult=0.5 strat=S0#0 side=long leg=1/2 dd=4.0% ddStage=1") == 1, $"T-P51: ddStep blocks add with exact text ({d[0].reason} {string.Join("|", j)})");
			for (int k = 0; k < 10; k++) m.Decide(D0, B1M, true, L(a));
			Check(CountAdd(j, "ADD-BLOCKED") == 1, $"T-P51: same blocked add re-sent 10 times -> one Warning ({CountAdd(j, "ADD-BLOCKED")})");
			var a2 = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); a2.pnl = -70000;   // stage 2 mult 0.25
			m.Decide(D0, B1M, true, L(a2));
			Check(CountAdd(j, "ADD-BLOCKED reason=ddStep mult=0.25") == 1, $"T-P51: mult change -> one more ({string.Join("|", j.Where(x => x.Contains("ADD-BLOCKED")))})");
			// clear: withdraw add, recover? keep dd; withdraw then block again -> one more
			var w = POS(0, 10, 2000); w.pnl = -70000; m.Decide(D0, B1M, true, L(w));
			m.Decide(D0, B1M, true, L(a2));
			Check(CountAdd(j, "ADD-BLOCKED") == 3, $"T-P51: clear then block again -> one more ({CountAdd(j, "ADD-BLOCKED")})");
			// initial entry under same throttle keeps Info skip / scaled, no Warning
			var f = V(1, EPortState.Armed, 1, 250, 2); f.stamp = AT; f.pnl = -70000;
			int before = CountAdd(j, "Warning: ADD-BLOCKED");
			m.Decide(D0, B1M, true, L(w, f));
			Check(CountAdd(j, "Warning: ADD-BLOCKED") == before, "T-P51: initial entry under throttle -> no ADD-BLOCKED Warning");
		}
		// daily stop
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var q = POS(0, 10, 2000); q.pnl = -30000; q.pnl = -30000; m.Decide(D0, B1M, true, L(q));
			var a = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); a.pnl = -30000; a.pnl = -30000;
			var d = m.Decide(D0, B1M, true, L(a));
			Check(!d[0].allowEntries && d[0].reason.StartsWith("ADD-BLOCKED") && CountAdd(j, "ADD-BLOCKED reason=") == 1, $"T-P51: daily stop blocks add ({d[0].reason} {string.Join("|", j)})");
		}
		// maxPositions full: add still allowed
		{
			var m = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.maxPositions = 2; });
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000), POS(1, 1, 500)));
			var d = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010), POS(1, 1, 500)));
			Check(d[0].allowEntries, $"T-P51: maxPositions full -> add still allowed ({d[0].reason})");
		}
	}

	static void AddLegsRTests()
	{
		// ---------- T-P54 R re-base ----------
		foreach (int sg in new[] { 1, -1 })
		{
			string tag = sg > 0 ? "long" : "short";
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			var o = V(0, EPortState.Armed, sg, 250, 2); o.stamp = AT; m.Decide(D0, B1M, true, L(o));
			var p = POS(0, 2 * sg, 500); p.stamp = AT; m.Decide(D0, B1M, true, L(p));
			// arm + approve add at +1R0 open
			var a = ADD(0, 2 * sg, 1, 5000 + 5 * sg, 5000 + 1 * sg, 1, 5000, 0, 5000 + 5 * sg); a.pnl = 500; a.stamp = AT.AddMinutes(1); a.armStamp = a.stamp;
			var da = m.Decide(D0, B1M, true, L(a));
			Check(da[0].allowEntries && CountAdd(j, "R rebase") == 0, $"T-P54 {tag}: add approved, no re-base on approval ({da[0].reason})");
			// fill: pos 3, px still 5005
			var f = POS(0, 3 * sg, 600, 500); f.stamp = AT.AddMinutes(2); f.px = 5000 + 5 * sg; f.avgPx = (10000 + 5000 + 5 * sg) / 3.0;
			m.Decide(D0, B1M, true, L(f));
			Check(CountAdd(j, "PORT Info: R rebase S0#0 leg 1") == 1 && CountAdd(j, "1R $500.00 -> $600.00") == 1, $"T-P54 {tag}: re-base on fill, R1 600 ({string.Join("|", j.Where(x => x.Contains("R rebase")))})");
			// stop-out at the new stop
			var cz = POS(0, 0, 0, -100); cz.stamp = AT.AddMinutes(3); m.Decide(D0, B1M, true, L(cz));
			Check(j.Any(x => x.StartsWith("PORT Info: trade R S0#0 closed at") && x.Contains("R(rebased) 0.00 R(original 1R) -0.20 segments 2")), $"T-P54 {tag}: trade R 0.0 rebased, original -0.2 ({string.Join("|", j.Where(x => x.Contains("trade R")))})");
		}
		// R1 <= 0 -> no re-base + Warning
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			var o = V(0, EPortState.Armed, 1, 250, 2); o.stamp = AT; m.Decide(D0, B1M, true, L(o));
			m.Decide(D0, B1M, true, L(POS(0, 2, 500)));
			var a = ADD(0, 2, 1, 5005, 5006, 1, 5000, 0, 5005); a.pnl = 500; m.Decide(D0, B1M, true, L(a));
			var f = POS(0, 3, 0, 500); f.px = 5005; m.Decide(D0, B1M, true, L(f));
			Check(CountAdd(j, "PORT Warning: R rebase skipped S0#0 leg 1") == 1 && CountAdd(j, "PORT Info: R rebase") == 0, $"T-P54: stopNew 5006 >= px 5005 -> no re-base + Warning ({string.Join("|", j)})");
		}
		// no adds -> no trade R line
		{
			var j = new List<string>(); var m = AM(j);
			var o = V(0, EPortState.Armed, 1, 250, 2); o.stamp = AT; m.Decide(D0, B1M, true, L(o));
			m.Decide(D0, B1M, true, L(POS(0, 2, 500)));
			m.Decide(D0, B1M, true, L(POS(0, 0, 0, -500)));
			Check(CountAdd(j, "trade R") == 0 && CountAdd(j, "original") == 0, "T-P54: trade without adds -> no new lines");
		}

		// ---------- T-P57 fill check ----------
		{
			var j = new List<string>(); var m = AM(j, c => { c.addSizing = EAddSizing.CodeQty; c.fillCheckEvals = 3; });
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			for (int b = 0; b <= 5; b++)
			{
				var a = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); a.stamp = AT.AddMinutes(b); a.armStamp = a.stamp;
				m.Decide(D0, B1M, true, L(a));
				var other = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); other.stamp = AT.AddMinutes(b); other.armStamp = other.stamp;
				m.Decide(D0, B1M, true, L(other));   // MM step on another instrument's bar: same stamp, not counted
			}
			Check(CountAdd(j, "add leg 1/2 long approved (qty 2) but position did not grow after 3 of its own bars") == 1, $"T-P57a: one add fill-check Warning after 3 own bars ({string.Join("|", j.Where(x => x.Contains("did not grow")))})");
			// (b) resting buy-stop never reached
			var j2 = new List<string>(); var m2 = AM(j2, c => { c.addSizing = EAddSizing.CodeQty; c.fillCheckEvals = 3; });
			m2.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			for (int b = 0; b <= 10; b++) { var a = ADD(0, 10, 1, 5020, 5006, 2, 5000, 2000, 5010); a.stamp = AT.AddMinutes(b); a.armStamp = a.stamp; m2.Decide(D0, B1M, true, L(a)); }
			Check(CountAdd(j2, "did not grow") == 0, "T-P57b: resting add never reached -> no Warning");
			// (e) fillCheckEvals 0
			var j3 = new List<string>(); var m3 = AM(j3, c => { c.addSizing = EAddSizing.CodeQty; c.fillCheckEvals = 0; });
			m3.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			for (int b = 0; b <= 10; b++) { var a = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); a.stamp = AT.AddMinutes(b); a.armStamp = a.stamp; m3.Decide(D0, B1M, true, L(a)); }
			Check(CountAdd(j3, "did not grow") == 0, "T-P57e: fillCheckEvals 0 -> never");
			// (f) fills on own bar 2
			var j4 = new List<string>(); var m4 = AM(j4, c => { c.addSizing = EAddSizing.CodeQty; c.fillCheckEvals = 3; });
			m4.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			for (int b = 0; b <= 1; b++) { var a = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); a.stamp = AT.AddMinutes(b); a.armStamp = a.stamp; m4.Decide(D0, B1M, true, L(a)); }
			var f = POS(0, 12, 2000); f.stamp = AT.AddMinutes(2); f.px = 5010; m4.Decide(D0, B1M, true, L(f));
			for (int b = 3; b <= 8; b++) m4.Decide(D0, B1M, true, L(POS(0, 12, 2000)));
			Check(CountAdd(j4, "did not grow") == 0 && CountAdd(j4, "PORT Info: add filled S0#0 leg 1 pos 10 -> 12") == 1, $"T-P57f: add fills on bar 2 -> no Warning ({string.Join("|", j4)})");
		}
	}
}
