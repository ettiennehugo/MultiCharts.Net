using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

static partial class Program
{
	static PortStratView NE(int i, int qty)
	{
		var x = V(i, EPortState.Armed, 1, 250, qty, "C" + i); x.stamp = AT; x.unitCost = 15000; x.allocPct = 1; return x;
	}
	static PortStratView HELD(int i, int pos, double unit)
	{
		var x = POS(i, pos, 0, 0, "C" + i); x.unitCost = unit; return x;
	}

	/// <summary>Steps: open long 10 on S0 and a holder S2 of 700 000 (remaining 150 000 = 10 contracts). Add S0 armed from step `addFrom`.
	/// New entry S1 (qty 10) armed from step `newFrom`. Returns which of add / new entry was allowed on the decision step.</summary>
	static string Order(int addFrom, int newFrom, int decide, int seed, bool allow = true)
	{
		var m = MP(EPortProfile.Starter, c => { c.sizing = EPortSizing.MinOfProposed; c.tieBreakSeed = seed; c.heatCap = 1; c.clusterCap = 0.5; c.totalRiskCap = 1; c.maxPositions = 10; if (allow) c.addPolicy = EAddPolicy.AllowWithinCap; });
		var a = V(0, EPortState.Armed, 1, 250, 10, "C0"); a.unitCost = 15000; a.allocPct = 0.5;
		var h = HELD(2, 1, 700000);
		m.Decide(D0, B1M, true, L(a, POS(1, 0, 0), h));
		string res = "";
		for (int st = 2; st <= decide; st++)
		{
			var s0 = st >= addFrom ? MADD(10, 10, 5010, 5006) : POS(0, 10, 7500); s0.unitCost = 15000; s0.allocPct = 0.5;
			var s1 = st >= newFrom ? NE(1, 10) : POS(1, 0, 0);
			var d = m.Decide(D0, B1M, true, L(s0, s1, h));
			if (st == decide) res = (d[0].allowEntries ? "A" + d[0].entryContracts : "a-") + (d[1].allowEntries ? "N" + d[1].entryContracts : "n-");
		}
		return res;
	}

	static void AddLegsOrderTests()
	{
		// add first armed step 3, re-armed 4..5; new entry first armed step 5 -> add served first
		string r1 = Order(3, 5, 5, 1);
		Check(r1.StartsWith("A") && r1.EndsWith("n-"), $"T-P58 order: resting add armed earlier keeps armSince -> served before the new entry ({r1})");
		string r2 = Order(5, 3, 5, 1);
		Check(r2.StartsWith("a-") && r2.Contains("N"), $"T-P58 order: new entry armed earlier -> served before the add ({r2})");
		// same step: seed decides
		var seen = new HashSet<string>();
		for (int seed = 1; seed <= 12; seed++) { string x = Order(5, 5, 5, seed); seen.Add(x); Check(x == Order(5, 5, 5, seed), "T-P58 order: same seed same order"); }
		Check(seen.Count == 2, $"T-P58 order: same-step tie ordered by TieBreakSeed, different seeds can change it ({string.Join(",", seen)})");
		// Refuse: add not a candidate; armSince unchanged behaviour -> new entry gets the capital
		string r3 = Order(3, 5, 5, 1, false);
		Check(r3.StartsWith("a-") && r3.Contains("N"), $"T-P58 order: Refuse -> add refused, new entry served ({r3})");
		// withdrawn add clears armSince: add armed 3, withdrawn 4, re-armed 5 with new entry armed 4 -> new entry first
		{
			var m = AMop(null, c => { c.heatCap = 1; c.clusterCap = 0.5; c.totalRiskCap = 1; c.maxPositions = 10; });
			var a = V(0, EPortState.Armed, 1, 250, 10, "C0"); a.unitCost = 15000; a.allocPct = 0.5;
			var h = HELD(2, 1, 700000);
			m.Decide(D0, B1M, true, L(a, POS(1, 0, 0), h));
			var p = POS(0, 10, 7500); p.unitCost = 15000;
			var ad = MADD(10, 10, 5010, 5006);
			m.Decide(D0, B1M, true, L(ad, POS(1, 0, 0), h));      // step 2 add armed (allowed?)
			m.Decide(D0, B1M, true, L(p, NE(1, 10), h));        // step 3 withdrawn, new entry armed
			var d = m.Decide(D0, B1M, true, L(ad, NE(1, 10), h)); // step 4 add re-armed -> new armSince
			Check(!d[0].allowEntries && d[1].allowEntries, $"T-P58 order: withdrawn add clears armSince; later re-arm starts new ({d[0].reason}/{d[1].reason})");
		}
		// T-P56 ClusterCapPct override lives in _PortfolioRiskManager (MC signal): source checks
		{
			string rm = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortfolioRiskManager.Strategy.CS"));
			Check(rm.Contains("heatCap raised from {old} to {cfg.heatCap} to match ClusterCapPct({ClusterCapPct})") && rm.Contains("TotalRiskCapPct raised from {old} to {cfg.totalRiskCap} to match ClusterCapPct({ClusterCapPct})") && rm.Contains("PORT config clusterCap={cfg.clusterCap} source={clSrc}") && rm.Contains("out of range (0 < pct <= 1)"), "T-P56: ClusterCapPct override, raises and config line present in _PortfolioRiskManager");
			Check(rm.IndexOf("cfg.totalRiskCap = _PortRiskCap.Fraction") < rm.IndexOf("cfg.clusterCap = ClusterCapPct;"), "T-P56: cluster override applied after TotalRiskCapPct fold-in");
			var m = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.clusterCap = 0.015; c.heatCap = 0.02; });
			m.Decide(D0, B1M, true, L(POS(0, 10, 3000, 0, "EQIDX"), POS(1, 1, 3000, 0, "EQIDX")));
			var d = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5004, 5, 5000, 3000, 5010, "EQIDX"), POS(1, 1, 3000, 0, "EQIDX")));
			Check(d[0].allowEntries, $"T-P56: clusterCap 0.015 -> add with EQIDX 12 000 allowed ({d[0].reason})");
			var m2 = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.clusterCap = 0.015; c.heatCap = 0.02; });
			m2.Decide(D0, B1M, true, L(POS(0, 10, 8000, 0, "EQIDX"), POS(1, 1, 0, 0, "EQIDX")));
			var d2 = m2.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5010 - 7001.0 / 750, 5, 5000, 8000, 5010, "EQIDX"), POS(1, 1, 8000, 0, "EQIDX")));
			Check(!d2[0].allowEntries && d2[0].reason == "cluster cap", $"T-P56: EQIDX after add 15 001 -> cluster cap ({d2[0].reason})");
		}
	}
}
