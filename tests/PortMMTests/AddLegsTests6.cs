using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

static partial class Program
{
	static void AddLegsPolishTests()
	{
		// widened add stop published as the add leg's pm.R$w: long
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var a = ADD(0, 10, 1, 5010, 5002, 5, 5000, 7500, 5010);
			a.rDollarW = _PortArm.RDollarW(5010, 5002, 5000, 50);                                 // |5010-5000| x 50 = 500
			var d = m.Decide(D0, B1M, true, L(a));
			// stopEff 5000: riskAfter = (5010-5000) x 50 x 15 = 7500 (structural 5002 would give 6000)
			Check(Near(a.rDollarW, 500) && d[0].allowEntries && j.Any(x => x.Contains("stop 4995 -> 5000") && x.Contains("after $7500.00")), $"widened add stop long: pm.R$w 500 -> stopEff 5000, riskAfter 7500 ({d[0].reason} {string.Join("|", j.Where(x => x.Contains("add S0")))})");
		}
		// widened add stop: short
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, -10, 7500)));
			var a = ADD(0, -10, 1, 4990, 4998, 5, 5000, 7500, 4990);
			a.rDollar = 400; a.rDollarW = _PortArm.RDollarW(4990, 4998, 5000, 50);   // 500
			var d = m.Decide(D0, B1M, true, L(a));
			// stopEff 5000: riskAfter = (5000-4990) x 50 x 15 = 7500 (structural 4998 would give 6000)
			Check(Near(a.rDollarW, 500) && d[0].allowEntries && j.Any(x => x.Contains("-> 5000 riskOpen") && x.Contains("after $7500.00")), $"widened add stop short: pm.R$w 500 -> stopEff 5000, riskAfter 7500 ({d[0].reason} {string.Join("|", j.Where(x => x.Contains("add S0")))})");
		}
		// widened closer than structural is ignored (R$w NaN): structural addStop used
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, 10, 7500)));
			var a = ADD(0, 10, 1, 5010, 5002, 5, 5000, 7500, 5010); a.rDollar = 400; a.rDollarW = double.NaN;
			var d = m.Decide(D0, B1M, true, L(a));
			Check(d[0].allowEntries && j.Any(x => x.Contains("-> 5002 riskOpen") && x.Contains("after $6000.00")), $"no widened add stop -> structural 5002 ({string.Join("|", j.Where(x => x.Contains("add S0")))})");
		}
		// old stop display: riskOpen 0 -> n/a
		{
			var j = new List<string>(); var m = AM(j, c => { c.addSizing = EAddSizing.CodeQty; c.heatCap = 1; c.clusterCap = 0.5; });
			m.Decide(D0, B1M, true, L(POS(0, 2, 0)));
			var d = m.Decide(D0, B1M, true, L(ADD(0, 2, 1, 5040, 5000, 1, 5000, 0, 5040)));
			Check(d[0].allowEntries && j.Any(x => x.Contains("stop n/a -> 5000")) && !j.Any(x => x.Contains("stop NaN")), $"allowed line prints n/a for the old stop when riskOpen is 0 ({string.Join("|", j.Where(x => x.Contains("add S0")))})");
		}
	}
}
