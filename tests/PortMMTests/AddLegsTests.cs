using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

// M-PORT add legs (specs/m-port-add-legs-spec.md rev 2.10): T-P45 .. T-P58. Book 1M, Starter profile unless stated, ES BPV 50.
static partial class Program
{
	static readonly DateTime AT = new DateTime(2024, 3, 11, 10, 0, 0);
	const double B1M = 1000000;

	static _PortMM AM(List<string> j = null, Action<PortMmConfig> f = null, bool allow = true)
	{
		return MP(EPortProfile.Starter, c => { if (allow) c.addPolicy = EAddPolicy.AllowWithinCap; if (f != null) f(c); }, j);
	}
	static _PortMM AMop(List<string> j = null, Action<PortMmConfig> f = null, int seed = 1)
	{
		return MP(EPortProfile.Starter, c => { c.sizing = EPortSizing.MinOfProposed; c.tieBreakSeed = seed; c.addPolicy = EAddPolicy.AllowWithinCap; if (f != null) f(c); }, j);
	}
	/// <summary>An in-position long publisher that declares add leg k on its current bar.</summary>
	static PortStratView ADD(int i, int pos, int k, double e, double addStop, int qtyAdd, double avgPx, double riskOpen, double px, string cl = "", int side = 0)
	{
		int sg = Math.Sign(pos);
		var x = V(i, sg > 0 ? EPortState.Long : EPortState.Short, side == 0 ? sg : side, 250, qtyAdd, cl, pos, 0, riskOpen);
		x.add = k; x.addEntry = e; x.addStop = addStop; x.avgPx = avgPx; x.bpv = 50; x.px = px; x.stamp = AT; x.armStamp = AT;
		return x;
	}
	static PortStratView POS(int i, int pos, double riskOpen, double pnl = 0, string cl = "")
	{
		var x = V(i, pos > 0 ? EPortState.Long : pos < 0 ? EPortState.Short : EPortState.Flat, 0, 250, 0, cl, pos, pnl, riskOpen);
		x.bpv = 50; x.stamp = AT; return x;
	}
	/// <summary>Open an initial long via an armed flat view, then fill it (position = n).</summary>
	static int OpenInitial(_PortMM m, int i, int qty, double r = 250)
	{
		var a = V(i, EPortState.Armed, 1, r, qty); a.stamp = AT; a.armStamp = AT; a.unitCost = 15000; a.allocPct = 0.5;
		var d = m.Decide(D0, B1M, true, L(a));
		return d[0].allowEntries ? (d[0].entryContracts > 0 ? d[0].entryContracts : qty) : 0;
	}

	static void AddLegsTests()
	{
		// ---------- T-P45 policy off ----------
		{
			var j = new List<string>(); var m = AM(j, null, false);
			m.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var d = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5002, 5, 5000, 7500, 5010)));
			Check(!d[0].allowEntries && d[0].reason == "Long" && d[0].entryContracts == -1 && !j.Any(x => x.Contains("add")), $"T-P45: Refuse + pm.add 1 -> refused 'Long', silent, -1 ({d[0].reason}, {string.Join("|", j)})");
			var j2 = new List<string>(); var m2 = AM(j2);
			m2.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var a0 = ADD(0, 10, 0, 5010, 5002, 5, 5000, 7500, 5010); a0.state = EPortState.Armed;
			var d2 = m2.Decide(D0, B1M, true, L(a0));
			Check(!d2[0].allowEntries && d2[0].reason == "in position" && d2[0].entryContracts == -1, $"T-P45: AllowWithinCap + pm.add 0 -> refused 'in position' ({d2[0].reason})");
			var f0 = POS(0, 10, 7500); f0.state = EPortState.Armed; f0.side = 1;
			var m3 = AM();
			var d3 = m3.Decide(D0, B1M, true, L(f0));
			Check(!d3[0].allowEntries && d3[0].reason == "in position", $"T-P45: AllowWithinCap, armed in position without pm.add -> 'in position' ({d3[0].reason})");
		}

		// ---------- T-P46 allowed add ----------
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var d = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5002, 5, 5000, 7500, 5010)));
			Check(d[0].allowEntries && d[0].entryContracts == 5 && d[0].allowLong && !d[0].allowShort, $"T-P46: add 5 allowed, EntryContracts 5 under CodeQty ({d[0].reason} {d[0].entryContracts})");
			Check(Near(m.Heat, 6000.0 / B1M, 1e-9), $"T-P46: heat 7500 -> 6000 (falls by 1500) ({m.Heat * B1M})");
			Check(j.Any(x => x.StartsWith("PORT Info: add S0#0 leg 1/2 long allowed: pos 10 n 5 avg 5000 -> 5003.33 stop") && x.Contains("riskOpen $7500.00 after $6000.00 delta $-1500.00")), $"T-P46: allowed line as §6 ({string.Join(" | ", j)})");
			Check(d[0].status.Contains("add 1/2"), $"T-P46: Status shows add 1/2 ({d[0].status})");
			var m2 = AM(null, c => c.addSizing = EAddSizing.CodeQty);
			m2.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var d2 = m2.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5004, 5, 5000, 7500, 5010)));
			Check(d2[0].allowEntries && Near(m2.Heat, 0), $"T-P46: addStop 5004 at/beyond new break-even -> riskAfter 0, allowed ({d2[0].reason})");
		}

		// ---------- T-P47 per-position budget ----------
		{
			// book 1M cap 10 000: long 2 @ 5000, initial stop 4970, price 5040, add 1 @ 5040
			Func<double, PortDecision> run = stop => { var jj = new List<string>(); var mm = AM(jj, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 1; c.clusterCap = 0.5; }); mm.Decide(D0, B1M, true, L(POS(0, 2, 0))); var rr = mm.Decide(D0, B1M, true, L(ADD(0, 2, 1, 5040, stop, 1, 5000, 0, 5040)))[0]; return rr; };
			var ok = run(5000);
			Check(ok.allowEntries, $"T-P47: addStop 5000 -> riskAfter 6000 measured to the NEW stop (original 4970 would be 10 500) -> allowed ({ok.reason})");
			var no = run(4973);
			Check(!no.allowEntries && no.reason == "add per-position budget" && no.entryContracts == -1, $"T-P47: addStop 4973 -> 10 050 -> add per-position budget, -1 ({no.reason})");
			// boundary: riskAfter exactly 10 000 allowed; 10 001 skipped
			// long 2 @ 5000, add 2 @ 5000 avgNew 5000; stop = 5000 - x/(50*4)
			Func<double, PortDecision> runB = stop => { var mm = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 1; c.clusterCap = 0.5; }); mm.Decide(D0, B1M, true, L(POS(0, 2, 0))); return mm.Decide(D0, B1M, true, L(ADD(0, 2, 1, 5000, stop, 2, 5000, 0, 5000)))[0]; };
			var b1 = runB(4950); var b2 = runB(4950 - 1.0 / 200);
			Check(b1.allowEntries && b1.entryContracts == 2, $"T-P47: riskAfter 10 000 boundary allowed ({b1.reason})");
			Check(!b2.allowEntries && b2.reason == "add per-position budget", $"T-P47: riskAfter 10 001 -> add per-position budget ({b2.reason})");
			// add leg alone under 1% but whole position over it
			var j = new List<string>(); var m = AM(j, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 1; c.clusterCap = 0.5; });
			m.Decide(D0, B1M, true, L(POS(0, 10, 9000)));
			var d = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5000, 4982, 1, 5000, 9000, 5000)));   // 18*50*11 = 9900 ok ; use worse
			var d2 = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5000, 4980, 1, 5000, 9000, 5000)));  // 20*50*11 = 11000
			Check(d[0].allowEntries && !d2[0].allowEntries && d2[0].reason == "add per-position budget" && j.Any(x => x.Contains("skip S0#0 add per-position budget: leg 1/2 n 1")), $"T-P47: add leg alone 1000 < 1% but position 11 000 > 1% -> denied ({d[0].reason} / {d2[0].reason})");
			// short mirror
			var ms = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 1; c.clusterCap = 0.5; });
			ms.Decide(D0, B1M, true, L(POS(0, -2, 0)));
			var ds = ms.Decide(D0, B1M, true, L(ADD(0, -2, 1, 4960, 5000, 1, 5000, 0, 4960)));
			Check(ds[0].allowEntries && ds[0].allowShort && !ds[0].allowLong, $"T-P47: short mirror add -> 6000 allowed ({ds[0].reason})");
		}

		// ---------- T-P48 caps with release ----------
		{
			// heat: rel released. Position rel 7500; other strategy open risk 6000 -> heat 13500. Add riskAfter 7000 -> heat after 13000 <= 15000 allowed.
			var jh = new List<string>(); var m = AM(jh, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, 10, 7500), POS(1, 1, 6000)));
			var d = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5000, 5, 5000, 7500, 5010), POS(1, 1, 6000)));
			Check(d[0].allowEntries && Near(m.Heat, 13500.0 / B1M), $"T-P48 heat: rel released, other risk counted: heat 13500 ({d[0].reason} {m.Heat * B1M} {string.Join("|", jh)})");
			// cluster always checked with own position; ES add with NQ open, EQIDX over 7500
			var j = new List<string>(); var m2 = AM(j, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 0.1; });
			m2.Decide(D0, B1M, true, L(POS(0, 10, 3000, 0, "EQIDX"), POS(1, 1, 3000, 0, "EQIDX")));
			var d2 = m2.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5000, 5, 5000, 3000, 5010, "EQIDX"), POS(1, 1, 3000, 0, "EQIDX")));
			Check(!d2[0].allowEntries && d2[0].reason == "cluster cap", $"T-P48 cluster: ES add with NQ open, EQIDX 3000 + 7500 > 7500 -> cluster cap ({d2[0].reason})");
			// cluster refuses an add on its own: ES alone
			var j3 = new List<string>(); var m3 = AM(j3, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 0.1; });
			m3.Decide(D0, B1M, true, L(POS(0, 10, 7000)));
			// riskAfter = x*50*15 = 7501 -> x = 7501/750
			var d3 = m3.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5010 - 7501.0 / 750, 5, 5000, 7000, 5010)));
			Check(!d3[0].allowEntries && d3[0].reason == "cluster cap" && d3[0].entryContracts == -1 && j3.Any(x => x.StartsWith("PORT Info: skip S0#0 cluster cap:") && x.Contains("cluster cap $7501.00 cap $7500.00")), $"T-P48: ES alone, EQIDX 7501 -> cluster cap, denied, -1 ({d3[0].reason} {string.Join("|", j3)})");
			var m4 = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 0.1; });
			m4.Decide(D0, B1M, true, L(POS(0, 10, 7000)));
			var d4 = m4.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5000, 5, 5000, 7000, 5010)));
			Check(d4[0].allowEntries, $"T-P48: exactly 7 500 -> allowed ({d4[0].reason})");
			// total cap lowered
			var m5 = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 0.1; c.clusterCap = 0.1; c.totalRiskCap = 0.02; });
			m5.Decide(D0, B1M, true, L(POS(0, 10, 7000), POS(1, 1, 6000)));
			var d5 = m5.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5000, 5, 5000, 7000, 5010), POS(1, 1, 6000)));
			Check(d5[0].allowEntries, $"T-P48 total: 13 500 <= 20 000 -> allowed ({d5[0].reason})");
			var m6 = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 0.1; c.clusterCap = 0.1; c.totalRiskCap = 0.013; });
			m6.Decide(D0, B1M, true, L(POS(0, 10, 7000), POS(1, 1, 6000)));
			var d6 = m6.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5000, 5, 5000, 7000, 5010), POS(1, 1, 6000)));
			Check(!d6[0].allowEntries && d6[0].reason == "total risk cap", $"T-P48 total: 13 500 > 13 000 -> total risk cap ({d6[0].reason})");
		}

		AddLegsCountTests();
		AddLegsGateTests();
		AddLegsRTests();
		AddLegsMopTests();
	}
}
