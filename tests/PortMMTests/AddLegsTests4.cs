using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

static partial class Program
{
	/// <summary>MinOfProposed: initial long n contracts of strategy 0 at unitCost 15 000, allocPct 0.5 (filled), plus optional others already in position.</summary>
	static void MopOpen(_PortMM m, int n, params PortStratView[] others)
	{
		var a = V(0, EPortState.Armed, 1, 250, n); a.stamp = AT; a.unitCost = 15000; a.allocPct = 0.5;
		m.Decide(D0, B1M, true, L(a));
		var p = POS(0, n, 7500); p.unitCost = 15000; p.allocPct = 0.5;
		var l = new List<PortStratView> { p }; l.AddRange(others);
		m.Decide(D0, B1M, true, l);
	}
	static PortStratView MADD(int n, int qtyAdd, double e, double stop, double rel = 7500)
	{
		var x = ADD(0, n, 1, e, stop, qtyAdd, 5000, rel, 5010); x.unitCost = 15000; x.allocPct = 0.5; return x;
	}

	static void AddLegsMopTests()
	{
		// nBookRem binds: qtyAdd 10, addStop 5002 -> nBookRem 8
		{
			var j = new List<string>(); var m = AMop(j, c => { c.heatCap = 0.015; c.clusterCap = 0.0075; c.totalRiskCap = 0.1; });
			MopOpen(m, 10);
			Check(Near(m.Committed, 150000), $"T-P58: initial long 10 committed 150 000 ({m.Committed})");
			var d = m.Decide(D0, B1M, true, L(MADD(10, 10, 5010, 5002)));
			Check(d[0].allowEntries && d[0].entryContracts == 8, $"T-P58: nBookRem 8 binds -> nAdd 8 ({d[0].reason} {d[0].entryContracts})");
			Check(j.Any(x => x.StartsWith("PORT Info: add S0#0 leg 1/2 long allowed") && x.Contains("after $7200.00") && x.Contains("bind(BookRisk) proposed 10 nBookRem 8 nAllocAdd 23")), $"T-P58: allowed line bind(BookRisk) ({string.Join("|", j.Where(x => x.Contains("add S0")))})");
			// fill 10 -> 18
			var f = POS(0, 18, 7200); f.unitCost = 15000; f.px = 5010; m.Decide(D0, B1M, true, L(f));
			Check(Near(m.Committed, 270000), $"T-P58: add fill 10 -> 18 committed 270 000 ({m.Committed})");
			var pe = POS(0, 14, 5600); pe.unitCost = 15000; m.Decide(D0, B1M, true, L(pe));
			Check(Near(m.Committed, 210000), $"T-P58: partial exit 18 -> 14 releases 4 x 15 000 ({m.Committed})");
			var fl = POS(0, 0, 0); m.Decide(D0, B1M, true, L(fl));
			Check(Near(m.Committed, 0), $"T-P58: flat releases all ({m.Committed})");
		}
		// same-step reservation only
		{
			var m = AMop(null, c => { c.heatCap = 0.015; c.clusterCap = 0.0075; c.totalRiskCap = 0.1; });
			MopOpen(m, 10);
			var d = m.Decide(D0, B1M, true, L(MADD(10, 10, 5010, 5002)));
			var p = POS(0, 10, 7500); p.unitCost = 15000; m.Decide(D0, B1M, true, L(p));
			Check(d[0].entryContracts == 8 && Near(m.Committed, 150000), $"T-P58: approved unfilled add not re-armed -> next step committed 150 000 ({m.Committed})");
			var d2 = m.Decide(D0, B1M, true, L(MADD(10, 10, 5010, 5002)));
			Check(d2[0].allowEntries && d2[0].entryContracts == 8, $"T-P58: re-armed -> approved again ({d2[0].reason})");
		}
		// per-position budget binds nBookRem: addStop 4994 -> nBookRem 2
		{
			var m = AMop(null, c => { c.heatCap = 1; c.clusterCap = 0.5; c.totalRiskCap = 1; });
			MopOpen(m, 10);
			var d = m.Decide(D0, B1M, true, L(MADD(10, 10, 5010, 4994)));
			Check(d[0].allowEntries && d[0].entryContracts == 2, $"T-P58: per-position binds -> nBookRem 2 ({d[0].reason} {d[0].entryContracts})");
		}
		// nBookRem = 0 names the cap
		{
			var j = new List<string>(); var m = AMop(j);
			MopOpen(m, 10);
			var d = m.Decide(D0, B1M, true, L(MADD(10, 5, 5010, 4990)));
			Check(!d[0].allowEntries && d[0].reason == "add per-position budget" && j.Any(x => x.Contains("after $11000.00") && x.Contains("cap $10000.00") && x.Contains("proposed 5 nBookRem 0")), $"T-P58: nBookRem 0 -> add per-position budget ({d[0].reason} {string.Join("|", j.Where(x => x.Contains("skip")))})");
			// cluster: addStop 4998, NQ open so EQIDX - rel = 7000
			var j2 = new List<string>(); var m2 = AMop(j2);
			var nq = POS(1, 1, 7000, 0, "EQIDX"); nq.unitCost = 0;
			var a0 = V(0, EPortState.Armed, 1, 250, 10, "EQIDX"); a0.unitCost = 15000; a0.allocPct = 0.5; m2.Decide(D0, B1M, true, L(a0, nq));
			var p0 = POS(0, 10, 7500, 0, "EQIDX"); p0.unitCost = 15000; m2.Decide(D0, B1M, true, L(p0, nq));
			var ad = MADD(10, 5, 5010, 4998); ad.cluster = "EQIDX";
			var d2 = m2.Decide(D0, B1M, true, L(ad, nq));
			Check(!d2[0].allowEntries && d2[0].reason == "cluster cap" && j2.Any(x => x.Contains("after $6600.00") && x.Contains("cluster cap $13600.00 cap $7500.00")), $"T-P58: addStop 4998 cluster -> nBookRem 0, cluster cap ({d2[0].reason} {string.Join("|", j2.Where(x => x.Contains("skip")))})");
		}
		// break-even zero and non-monotone vs brute force
		{
			var m = AMop();
			MopOpen(m, 10);
			var d = m.Decide(D0, B1M, true, L(MADD(10, 10, 5010, 5006)));
			Check(d[0].allowEntries && d[0].entryContracts == 10, $"T-P58: break-even zero -> nBookRem = qtyAdd ({d[0].reason} {d[0].entryContracts})");
			var rnd = new Random(7); bool ok = true; string bad = "";
			for (int it = 0; it < 300 && ok; it++)
			{
				double e = 4985 + rnd.Next(30), stop = 4975 + rnd.Next(35); int qa = 1 + rnd.Next(12);
				int brute = 0; for (int nn = 1; nn <= qa; nn++) { double ra = _PortAdd.RiskAfter(10, 5000, e, nn, stop, 50); if (ra <= 10000 + 1e-9 && ra <= 7500 + 1e-9) brute = nn; }
				var mm = AMop();
				MopOpen(mm, 10);
				var dd = mm.Decide(D0, B1M, true, L(MADD(10, qa, e, stop)));
				int got = dd[0].allowEntries ? dd[0].entryContracts : 0;
				if (got != brute) { ok = false; bad = $"e {e} stop {stop} qty {qa}: got {got} brute {brute} ({dd[0].reason})"; }
			}
			Check(ok, "T-P58: downward scan equals brute force over random adds " + bad);
		}
		// allocation ceiling binds
		{
			var m = AMop(null, c => { c.heatCap = 1; c.clusterCap = 0.5; c.totalRiskCap = 1; c.maxTradeRisk = 0.01; });
			MopOpen(m, 30);
			var ad = MADD(30, 10, 5010, 5006, 0);
			var d = m.Decide(D0, B1M, true, L(ad));
			Check(d[0].allowEntries && d[0].entryContracts == 3, $"T-P58: ceiling 500 000 - 450 000 -> nCeilRem 3, nAdd 3 ({d[0].reason} {d[0].entryContracts})");
			var m2 = AMop(null, c => { c.heatCap = 1; c.clusterCap = 0.5; c.totalRiskCap = 1; });
			MopOpen(m2, 33);
			var d2 = m2.Decide(D0, B1M, true, L(MADD(33, 10, 5010, 5006, 0)));
			Check(!d2[0].allowEntries && d2[0].reason == "allocation ceiling", $"T-P58: initial 33 -> allocation ceiling ({d2[0].reason})");
		}
		// book-wide allocation binds
		{
			var o = POS(1, 1, 0); o.unitCost = 820000;
			var m = AMop(null, c => { c.heatCap = 1; c.clusterCap = 0.5; c.totalRiskCap = 1; });
			MopOpen(m, 10, o);
			var d = m.Decide(D0, B1M, true, L(MADD(10, 5, 5010, 5006), o));
			Check(d[0].allowEntries && d[0].entryContracts == 2, $"T-P58: committed 970 000 remaining 30 000 -> nRem 2 ({d[0].reason} {d[0].entryContracts} committed {m.Committed})");
			var o2 = POS(1, 1, 0); o2.unitCost = 900000;
			var m2 = AMop(null, c => { c.heatCap = 1; c.clusterCap = 0.5; c.totalRiskCap = 1; });
			MopOpen(m2, 10, o2);
			var d2 = m2.Decide(D0, B1M, true, L(MADD(10, 5, 5010, 5006), o2));
			Check(!d2[0].allowEntries && d2[0].reason == "book allocation", $"T-P58: underwater -> book allocation ({d2[0].reason})");
		}
		// no qtyCode, no unitCost, addSizing ignored
		{
			var m = AMop(null, c => { c.heatCap = 0.015; c.clusterCap = 0.0075; });
			MopOpen(m, 10);
			var d = m.Decide(D0, B1M, true, L(MADD(10, 0, 5010, 5002)));
			Check(!d[0].allowEntries && d[0].reason == "no qtyCode", $"T-P58: qtyAdd 0 -> no qtyCode ({d[0].reason})");
			var m2 = AMop(null, c => { c.heatCap = 0.015; c.clusterCap = 0.0075; c.addSizing = EAddSizing.CodeQty; });
			var a = V(0, EPortState.Armed, 1, 250, 10); m2.Decide(D0, B1M, true, L(a));   // no unitCost published
			m2.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var ad = MADD(10, 10, 5010, 5002); ad.unitCost = double.NaN;
			var d2 = m2.Decide(D0, B1M, true, L(ad));
			Check(!d2[0].allowEntries && d2[0].reason == "no unitCost", $"T-P58: no unitCost ({d2[0].reason})");
			var m3 = AMop(null, c => { c.heatCap = 0.015; c.clusterCap = 0.0075; c.addSizing = EAddSizing.ScaleWithInitial; });
			MopOpen(m3, 10);
			var d3 = m3.Decide(D0, B1M, true, L(MADD(10, 10, 5010, 5002)));
			Check(d3[0].entryContracts == 8, $"T-P58: addSizing ScaleWithInitial ignored under MinOfProposed ({d3[0].entryContracts})");
			// skip-only under RiskParity / CodeQty
			var m4 = AM(null, c => c.addSizing = EAddSizing.CodeQty);
			m4.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var d4 = m4.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5002, 10, 5000, 7500, 5010)));
			Check(!d4[0].allowEntries && d4[0].reason == "cluster cap", $"T-P58: RiskParity/CodeQty keeps proposed 10 and skips on cluster ({d4[0].reason})");
		}
		AddLegsOrderTests();
	}
}
