using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

static partial class Program
{
	static void AddLegsCountTests()
	{
		// ---------- T-P49 maxAddsPerPosition ----------
		{
			var j = new List<string>(); var m = AM(j, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var d1 = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010)));
			m.Decide(D0, B1M, true, L(POS(0, 12, 2000)));                     // add 1 fills
			var d2 = m.Decide(D0, B1M, true, L(ADD(0, 12, 2, 5012, 5008, 2, 5002, 2000, 5012)));
			m.Decide(D0, B1M, true, L(POS(0, 14, 2000)));                     // add 2 fills
			m.Decide(D0, B1M, true, L(POS(0, 13, 1800)));                     // partial exit keeps the count
			var d3 = m.Decide(D0, B1M, true, L(ADD(0, 13, 3, 5014, 5010, 2, 5003, 1800, 5014)));
			Check(d1[0].allowEntries && d2[0].allowEntries && !d3[0].allowEntries && d3[0].reason == "max adds", $"T-P49: third add with max 2 -> max adds ({d1[0].reason}/{d2[0].reason}/{d3[0].reason})");
			m.Decide(D0, B1M, true, L(POS(0, 0, 0)));
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var d4 = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010)));
			Check(d4[0].allowEntries, $"T-P49: flat resets the count ({d4[0].reason})");
			// mismatch
			var j5 = new List<string>(); var m5 = AM(j5, c => c.addSizing = EAddSizing.CodeQty);
			m5.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var d5 = m5.Decide(D0, B1M, true, L(ADD(0, 10, 2, 5010, 5006, 2, 5000, 2000, 5010)));
			m5.Decide(D0, B1M, true, L(ADD(0, 10, 2, 5010, 5006, 2, 5000, 2000, 5010)));
			Check(d5[0].allowEntries && j5.Count(x => x.Contains("pm.add 2 disagrees with the MM add count 0")) == 1, $"T-P49: pm.add mismatch -> MM count wins, one Warning ({d5[0].reason} {string.Join("|", j5)})");
			var m6 = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.maxAddsPerPosition = 0; });
			m6.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var d6 = m6.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010)));
			Check(!d6[0].allowEntries && d6[0].reason == "max adds", $"T-P49: maxAddsPerPosition 0 -> max adds ({d6[0].reason})");
		}

		// ---------- T-P50 sizing ----------
		{
			// ScaleWithInitial: initial qtyCode 2 -> n 20 (ScaledBook? use Starter RiskParity). Use a small R$ so n is large.
			var m = AM();
			var a = V(0, EPortState.Armed, 1, 25, 2); a.stamp = AT;
			var d0 = m.Decide(D0, B1M, true, L(a));
			int n0 = d0[0].entryContracts;
			m.Decide(D0, B1M, true, L(POS(0, n0, 1000)));
			var d = m.Decide(D0, B1M, true, L(ADD(0, n0, 1, 5010, 5008, 1, 5000, 1000, 5010)));
			Check(n0 > 2 && d[0].allowEntries && d[0].entryContracts == (int)Math.Floor(n0 * 1.0 / 2 + 1e-9), $"T-P50: ScaleWithInitial initial qtyCode 2 -> n {n0}, add qtyCode 1 -> nAdd {n0 / 2} ({d[0].reason} {d[0].entryContracts})");
			var mc = AM(null, c => c.sizing = EPortSizing.CodeSize);
			mc.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var dc = mc.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010)));
			Check(dc[0].allowEntries && dc[0].entryContracts == -1, $"T-P50: CodeSize -> EntryContracts -1 ({dc[0].reason} {dc[0].entryContracts})");
			var mz = AM(null, c => { c.addSizing = EAddSizing.CodeQty; c.minContracts = 3; });
			mz.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var dz = mz.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010)));
			Check(!dz[0].allowEntries && dz[0].reason == "size < minContracts" && dz[0].entryContracts == -1, $"T-P50: nAdd 2 < minContracts 3 -> size < minContracts, never 0 ({dz[0].reason})");
		}

		// ---------- T-P52 identity ----------
		{
			var m = AM(null, c => c.addSizing = EAddSizing.CodeQty);
			m.Decide(D0, B1M, true, L(POS(0, 10, 2000)));
			var st = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); st.armStamp = AT.AddMinutes(-1);
			var d = m.Decide(D0, B1M, true, L(st));
			Check(!d[0].allowEntries && d[0].reason == "add: stale arm", $"T-P52: stale arm -> add: stale arm ({d[0].reason})");
			var d2 = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, double.NaN, 2, 5000, 2000, 5010)));
			Check(!d2[0].allowEntries && d2[0].reason == "add: no addStop", $"T-P52: NaN addStop ({d2[0].reason})");
			var d3 = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, double.NaN, 5006, 2, 5000, 2000, 5010)));
			var d3b = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 0, 5006, 2, 5000, 2000, 5010)));
			Check(!d3[0].allowEntries && d3[0].reason == "add: no addEntry" && d3b[0].reason == "add: no addEntry", $"T-P52: NaN / 0 addEntry ({d3[0].reason} {d3b[0].reason})");
			var d4 = m.Decide(D0, B1M, true, L(ADD(0, 10, 1, 5010, 5006, 2, double.NaN, 2000, 5010)));
			Check(!d4[0].allowEntries && d4[0].reason == "add: no avgPx", $"T-P52: NaN avgPx ({d4[0].reason})");
			var bb = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); bb.bpv = 0;
			var d5 = m.Decide(D0, B1M, true, L(bb));
			Check(!d5[0].allowEntries && d5[0].reason == "add: bad bpv", $"T-P52/T-P53: bad BPV refused ({d5[0].reason})");
			var rv = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010, "", -1); rv.state = EPortState.Armed; rv.rDollar = 250;
			var d6 = m.Decide(D0, B1M, true, L(rv));
			Check(d6[0].reason != null && !d6[0].reason.StartsWith("add"), $"T-P52: opposite side with pm.add 1 -> reversal path, pm.add ignored ({d6[0].reason})");
			var h = ADD(0, 10, 1, 5010, 5006, 2, 5000, 2000, 5010); h.state = EPortState.Halted;
			var d7 = m.Decide(D0, B1M, true, L(h));
			Check(!d7[0].allowEntries && (d7[0].reason == null || !d7[0].reason.StartsWith("add")), $"T-P52: Halted never an add ({d7[0].reason})");
		}

		// ---------- T-P53 config ----------
		{
			var w = new List<string>();
			var c = PortMmConfigLoader.Parse("{\"addSizing\": \"codeqty\"}", new PortMmConfig(), w);
			Check(c.addSizing == EAddSizing.CodeQty && w.Count == 0, $"T-P53: addSizing 'codeqty' parses case-insensitively ({c.addSizing} {string.Join("|", w)})");
			w.Clear(); c = PortMmConfigLoader.Parse("{\"addSizing\": 1}", new PortMmConfig(), w);
			Check(c.addSizing == EAddSizing.ScaleWithInitial && w.Count == 1, $"T-P53: addSizing int rejected with Warning ({string.Join("|", w)})");
			w.Clear(); c = PortMmConfigLoader.Parse("{\"addSizing\": \"Nope\"}", new PortMmConfig(), w);
			Check(c.addSizing == EAddSizing.ScaleWithInitial && w.Count == 1, "T-P53: unknown addSizing name -> default");
			w.Clear(); c = PortMmConfigLoader.Parse("{\"addPolicy\": \"AllowWithinCap\"}", new PortMmConfig(), w);
			Check(c.addPolicy == EAddPolicy.Refuse && w.Any(x => x == "PortMmConfig: addPolicy is the AddPolicy [Input] on the risk manager; JSON value ignored"), $"T-P53: addPolicy JSON ignored with Warning ({string.Join("|", w)})");
			Check(new PortMmConfig { maxAddsPerPosition = 5 }.Validate() != null && new PortMmConfig { maxAddsPerPosition = 4 }.Validate() == null, "T-P53: maxAddsPerPosition 5 fails Validate, 4 passes");
			var d0 = new PortMmConfig(); d0.addPolicy = EAddPolicy.Refuse;
			Check(!d0.ToString().Contains("adds("), "T-P53: RUN text unchanged under Refuse");
			d0.addPolicy = EAddPolicy.AllowWithinCap;
			Check(d0.ToString().EndsWith(" adds(AllowWithinCap max 2 size ScaleWithInitial)"), "T-P53: RUN text appends adds(...) otherwise: " + d0);
			Check(Near(_PortAdd.RiskAfter(10, 5000, 5010, 5, 5002, 50), 6000) && Near(_PortAdd.RiskAfter(-10, 5000, 4990, 5, 4998, 50), 6000) && Near(_PortAdd.RiskAfter(10, 5000, 5010, 5, 5004, 50), 0) && double.IsNaN(_PortAdd.RiskAfter(10, 5000, 5010, 5, 5002, 0)), "T-P53: _PortAdd.RiskAfter long/short/break-even/bad BPV");
			string rm = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortfolioRiskManager.Strategy.CS"));
			Check(rm.Contains("cfg.addPolicy = AddPolicy;") && rm.Contains("[Input] public EAddPolicy AddPolicy") && rm.Contains("[Input] public double ClusterCapPct"), "T-P53: AddPolicy / ClusterCapPct Inputs, cfg.addPolicy set from the Input after Resolve");
		}
	}
}
