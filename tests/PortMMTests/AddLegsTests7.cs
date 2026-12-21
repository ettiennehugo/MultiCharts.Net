using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PowerLanguage.Function;

static partial class Program
{
	static void AddLegsReview2Tests()
	{
		// leg 1 R rebase prints the initial entry stop (long: 4995), never NaN
		foreach (int sg in new[] { 1, -1 })
		{
			string tag = sg > 0 ? "long" : "short";
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			var o = V(0, EPortState.Armed, sg, 250, 2); o.stamp = AT; m.Decide(D0, B1M, true, L(o));
			var p = POS(0, 2 * sg, 500); p.stamp = AT; m.Decide(D0, B1M, true, L(p));
			// +1R0 open: px 5005 long / 4995 short; stop 4995 long / 5005 short; riskOpen = 10 x 50 x 2 = 1000
			var a = ADD(0, 2 * sg, 1, 5000 + 5 * sg, 5000 + 1 * sg, 1, 5000, 1000, 5000 + 5 * sg); a.pnl = 500; a.stamp = AT.AddMinutes(1); a.armStamp = a.stamp;
			m.Decide(D0, B1M, true, L(a));
			var f = POS(0, 3 * sg, 600, 500); f.stamp = AT.AddMinutes(2); f.px = 5000 + 5 * sg;
			m.Decide(D0, B1M, true, L(f));
			string want = sg > 0 ? "stop 4995 -> 5001" : "stop 5005 -> 4999";
			var rb = j.Where(x => x.StartsWith("PORT Info: R rebase S0#0 leg 1")).ToList();
			Check(rb.Count == 1 && rb[0].Contains(want) && !rb[0].Contains("stop NaN"), $"leg 1 R rebase {tag}: prints the initial stop ({want}) ({string.Join("|", rb)})");
			// leg 2 prints leg 1's stop
			int pos2 = 3 * sg;
			var a2 = ADD(0, pos2, 2, 5000 + 8 * sg, 5000 + 3 * sg, 1, 5000, 600, 5000 + 8 * sg); a2.stamp = AT.AddMinutes(3); a2.armStamp = a2.stamp;
			m.Decide(D0, B1M, true, L(a2));
			var f2 = POS(0, 4 * sg, 800, 800); f2.stamp = AT.AddMinutes(4); f2.px = 5000 + 8 * sg;
			m.Decide(D0, B1M, true, L(f2));
			var rb2 = j.Where(x => x.StartsWith("PORT Info: R rebase S0#0 leg 2")).ToList();
			string want2 = sg > 0 ? "stop 5001 -> 5003" : "stop 4999 -> 4997";
			Check(rb2.Count == 1 && rb2[0].Contains(want2), $"leg 2 R rebase {tag}: prints leg 1 stop ({want2}) ({string.Join("|", rb2)})");
		}
		// leg 1 with unknown initial stop (riskOpen 0) -> n/a, never NaN
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			var o = V(0, EPortState.Armed, 1, 250, 2); o.stamp = AT; m.Decide(D0, B1M, true, L(o));
			m.Decide(D0, B1M, true, L(POS(0, 2, 500)));
			var a = ADD(0, 2, 1, 5005, 5001, 1, 5000, 0, 5005); a.pnl = 500; m.Decide(D0, B1M, true, L(a));
			var f = POS(0, 3, 600, 500); f.px = 5005; m.Decide(D0, B1M, true, L(f));
			var rb = j.Where(x => x.StartsWith("PORT Info: R rebase S0#0 leg 1")).ToList();
			Check(rb.Count == 1 && rb[0].Contains("stop n/a -> 5001") && !rb[0].Contains("stop NaN"), $"leg 1 R rebase with unknown initial stop -> n/a ({string.Join("|", rb)})");
		}
		// A8b: ddSteps JSON with dd 0.000001 loads (no DivideByZeroException) and blocks adds with ADD-BLOCKED reason=ddStep
		{
			string json = "{ \"ddSteps\": [ { \"dd\": 0.000001, \"mult\": 0.5 }, { \"dd\": 0.06, \"mult\": 0.25 }, { \"dd\": 0.10, \"mult\": 0.0 } ] }";
			string file = Path.Combine(Path.GetTempPath(), "mm-a8b-" + Guid.NewGuid().ToString("N") + ".json");
			File.WriteAllText(file, json);
			var w = new List<string>(); var inf = new List<string>(); bool fb = true; PortMmConfig c = null;
			try { c = PortMmConfigLoader.Resolve(PortMmConfig.ForProfile(EPortProfile.Starter), EPortProfile.Starter, file, w, inf, out fb); }
			catch (Exception ex) { Check(false, "A8b: ddSteps 0.000001 JSON threw " + ex.GetType().Name); }
			finally { try { File.Delete(file); } catch (Exception) { } }
			Check(c != null && !fb && w.Count == 0 && c.ddSteps.Length == 3 && Near(c.ddSteps[0].dd, 0.000001) && c.ddSteps[0].mult == 0.5, $"A8b: ddSteps JSON loads, no fallback ({string.Join("|", w)})");
			Check(inf.Any(x => x.Contains("dd(0.000001->0.5 0.06->0.25 0.1->0)")), $"A8b: loaded-config Info line prints dd 0.000001 ({string.Join("|", inf)})");
			if (c != null)
			{
				var j = new List<string>(); c.addPolicy = EAddPolicy.AllowWithinCap; c.addSizing = EAddSizing.CodeQty; c.sizing = EPortSizing.RiskParity;
				c.dailyLossStop = 0.5; c.dailyLossFlatten = 0.6;
				var m = new _PortMM { config = c }; m.journal = x => j.Add(x);
				m.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
				var q = POS(0, 10, 2000); q.pnl = -100; m.Decide(D0, B1M, true, L(q));   // tiny drawdown >= 0.000001 -> stage 1
				for (int k = 0; k < 10; k++) { var a = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); a.pnl = -100; a.stamp = AT.AddMinutes(k); a.armStamp = a.stamp; var d = m.Decide(D0, B1M, true, L(a)); if (k == 0) Check(!d[0].allowEntries && d[0].reason == "ADD-BLOCKED ddStep", $"A8b: add blocked by ddStep ({d[0].reason})"); }
				Check(j.Count(x => x.StartsWith("PORT Warning: ADD-BLOCKED reason=ddStep mult=0.5")) == 1 && j.Any(x => x.Contains("ddStage=1")), $"A8b: exactly one ADD-BLOCKED reason=ddStep mult=0.5 for 10 sends ({string.Join("|", j.Where(x => x.Contains("ADD-BLOCKED")))})");
			}
		}
	}
}
