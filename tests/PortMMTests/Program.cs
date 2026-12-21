using System;
using System.Collections.Generic;
using System.Linq;
using PowerLanguage.Function;

// Off-MC tests for _PortMM (specs/m-port-spec.md rev 1 §5).
static partial class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-9) { return Math.Abs(a - b) < eps; }
	static readonly DateTime D0 = new DateTime(2024, 3, 11);

	static PortStratView V(int i, EPortState st = EPortState.Armed, int side = 1, double r = 500, int qty = 2, string cl = "", int pos = 0, double pnl = 0, double riskOpen = 0)
	{ return new PortStratView { index = i, id = "S" + i, publishes = true, state = st, side = side, rDollar = r, qtyCode = qty, cluster = cl == "" ? "C" + i : cl, position = pos, pnl = pnl, riskOpen = riskOpen }; }

	static _PortMM MM(Action<PortMmConfig> f = null, List<string> j = null)
	{
		// rev 1 tests repinned to ScaledBook (spec §8); pinned to RiskParity since MinOfProposed became the default, so they keep testing RiskParity
		var c = PortMmConfig.ForProfile(EPortProfile.ScaledBook); c.sizing = EPortSizing.RiskParity; if (f != null) f(c);
		var m = new _PortMM { config = c }; if (j != null) m.journal = s => j.Add(s);
		string e = m.Configure(); if (e != null) throw new Exception(e); return m;
	}

	static _PortMM MP(EPortProfile p, Action<PortMmConfig> f = null, List<string> j = null)
	{
		// pinned to RiskParity (the default until the migration completed) so profile tests keep testing RiskParity
		var c = PortMmConfig.ForProfile(p); c.sizing = EPortSizing.RiskParity; if (f != null) f(c);
		var m = new _PortMM { config = c }; if (j != null) m.journal = s => j.Add(s);
		string e = m.Configure(); if (e != null) throw new Exception(e); return m;
	}
	static PortStratView W(int i, double rw, string cl, EPortState st = EPortState.Armed, int pos = 0, double riskOpen = 0)
	{ var x = V(i, st, 1, 500, 2, cl, pos, 0, riskOpen); x.rDollarW = rw; return x; }

	// P7: _PortfolioRiskManager journals the published pm.book (first publish + changes only), matchable to the sizer's E(.. src=pm.book)
	static void BookPublishLogTests()
	{
		var log = new BookPublishLog();
		DateTime t0 = new DateTime(2024, 3, 5, 9, 35, 0);
		string a = log.Next(1000000, 1, t0);
		Check(a == "PORT Info: book publish E(1000000.00 src=pm.book) step(1) stepBar(2024-03-05 09:35) first", "P7 book log: first publish -> one line: " + a);
		Check(log.Next(1000000, 2, t0.AddMinutes(5)) == null && log.Next(1000000.0, 3, t0.AddMinutes(10)) == null, "P7 book log: unchanged published value -> no line");
		string b = log.Next(999250.5, 4, t0.AddMinutes(15));
		Check(b == "PORT Info: book publish E(999250.50 src=pm.book) step(4) stepBar(2024-03-05 09:50) changed; prev E(1000000.00)", "P7 book log: a changed value -> one line with the previous value: " + b);
		Check(log.Next(1000000, 5, t0.AddMinutes(20)) == "PORT Info: book publish E(1000000.00 src=pm.book) step(5) stepBar(2024-03-05 09:55) changed; prev E(999250.50)", "P7 book log: back to an earlier value -> a line (change since the previous publish)");
		var nan = new BookPublishLog();
		Check(nan.Next(double.NaN, 1, DateTime.MinValue) == "PORT Info: book publish E(NaN src=pm.book) step(1) stepBar(unknown) first", "P7 book log: NaN book and no publisher stamp");
		Check(nan.Next(double.NaN, 2, DateTime.MinValue) == null, "P7 book log: NaN stays NaN -> no line");
		Check(log.Lines == 3 && nan.Lines == 1, "P7 book log: line counts");
		// same money text as the sizer line, so E(..) tokens compare directly
		SizeProposal p = _PortSize.Propose(ESizingMode.ThreeCap, 2, 999250.5, 0.5, 0.01, 0.2, 1, 5000, 4990, double.NaN, 50, 12000, 100000);
		string sizer = _PortSize.Line("ES", 1, p, ESizingMode.ThreeCap, 999250.5, "pm.book", 12000, 100000, 20);
		Check(b.Contains("E(999250.50 src=pm.book)") && sizer.Contains("E(999250.50 src=pm.book)"), "P7 book log: E(.. src=pm.book) text identical to the sizer's SIZE Info line: " + sizer);
		string mm = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortfolioRiskManager.Strategy.CS"));
		int pub = mm.IndexOf("CommonPortfolioData[_PortKeys.Book] = m_mm.Book;", StringComparison.Ordinal), line = mm.IndexOf("m_bookLog.Next(m_mm.Book, m_mm.Step, stepBar)", StringComparison.Ordinal);
		Check(pub >= 0 && line > pub && line - pub < 400 && mm.Contains("if (bookLine != null) Output.WriteLine(bookLine);"), "P7 book log: _PortfolioRiskManager logs the value it just published, with the MM step");
	}

	static void M6fCluster()
	{
		Check(PortfolioClusters.Seed("EQIDX", "ES") == "EQIDX" && PortfolioClusters.Seed("EQIDX", "MES") == "EQIDX"
			&& PortfolioClusters.Seed("EQIDX", "NQ") == "EQIDX" && PortfolioClusters.Seed("EQIDX", "MNQ") == "EQIDX", "M6f profile ES/MES/NQ/MNQ stay EQIDX");
		Check(PortfolioClusters.Seed("FX_EUR", "6E") == "FX_EUR", "M6f profile 6E is FX_EUR, not the raw root");
		Check(PortfolioClusters.Seed("ENERGY", "CL") == "ENERGY" && PortfolioClusters.Seed("METALS", "GC") == "METALS" && PortfolioClusters.Seed("RATES", "ZN") == "RATES", "M6f profile CL/GC/ZN stay their groups");
		Check(PortfolioClusters.Seed(null, "YM") == "EQIDX" && PortfolioClusters.Seed(null, "RTY") == "EQIDX" && PortfolioClusters.Seed("", "M2K") == "EQIDX", "M6f no profile: YM/RTY/M2K stay EQIDX");
		Check(PortfolioClusters.Seed(null, "NES") == "EQIDX" && PortfolioClusters.Seed(null, "NNQ") == "EQIDX" && PortfolioClusters.Seed(null, "MYM") == "EQIDX", "M6f no profile: NES/NNQ/MYM stay EQIDX");
		Check(PortfolioClusters.Seed(null, "MCL") == "ENERGY" && PortfolioClusters.Seed(null, "MGC") == "METALS", "M6f no profile: MCL ENERGY, MGC METALS");
		Check(PortfolioClusters.Seed(null, "ZB") == "RATES" && PortfolioClusters.Seed(null, "MCL") == "ENERGY" && PortfolioClusters.Seed(null, "SI") == "METALS", "M6f no profile: ZB/MCL/SI stay their groups");
		Check(PortfolioClusters.Seed(null, "AAPL") == "AAPL" && PortfolioClusters.Seed(null, "spy") == "SPY", "M6f no profile: a stock stays its raw root");
	}

	// ---- rev 2.9 §5.3a / §5.3b / §5.3c: sizing MinOfProposed, book allocation, arm order, tie-break (T-P30..T-P42, T-P37b, T-P37c) ----
	const double UA = 28601, UB = 46027;   // §5.3b item 8 unit costs (initial margin per contract)

	/// <summary>Starter + MinOfProposed with the other caps set out of the way (§5.3b item 8): maxPositions, heat, cluster, total cap,
	/// daily stop and drawdown steps cannot bind, so each test sees only the sizing and the book allocation.</summary>
	static _PortMM MOP(List<string> j = null, int seed = 1, Action<PortMmConfig> f = null)
	{
		return MP(EPortProfile.Starter, c =>
		{
			c.sizing = EPortSizing.MinOfProposed; c.tieBreakSeed = seed;
			c.maxPositions = 50; c.heatCap = 1; c.clusterCap = 1; c.totalRiskCap = 1;
			c.dailyLossStop = 0.9; c.dailyLossFlatten = 0.95; c.ddSteps = new[] { new PortDdStep(0.99, 1) };
			if (f != null) f(c);
		}, j);
	}

	/// <summary>A publisher with pm.unitCost; R$ 500 (book 100k at 1% ⇒ nBook 2), one contract proposed unless qty says otherwise.</summary>
	static PortStratView U(int i, double unit, EPortState st = EPortState.Armed, int qty = 1, int pos = 0, double pnl = 0, double r = 500, int side = 1, double alloc = double.NaN)
	{
		var x = V(i, st, side, r, qty, "C" + i, pos, pnl); x.unitCost = unit; x.allocPct = alloc; return x;
	}

	static List<PortStratView> L(params PortStratView[] a) { return new List<PortStratView>(a); }

	/// <summary>#160 (c): host-free stand-in for a _CustomSignal publisher. It writes the same keys in the same places as
	/// startPortfolio (StartCalc), portfolioBar (every bar) and portfolioArm, into a dictionary the MM reads through _PortView.Read,
	/// the parser _PortfolioRiskManager.view uses. publishVer false = a _TestPortArm-style signal (pm.stamp only, no pm.ver).</summary>
	sealed class PublisherFixture
	{
		public readonly Dictionary<string, object> pd = new Dictionary<string, object>();
		public readonly int index; readonly bool m_ver; int m_armBar = -1, m_bar;
		public PublisherFixture(int index, string id, bool publishVer = true)
		{
			this.index = index; m_ver = publishVer;
			if (!publishVer) return;
			Action<string, object> set = (k, v) => pd[k] = v;
			pd[_PortKeys.Ver] = _PortKeys.Version; pd[_PortKeys.Id] = id; pd[_PortKeys.Family] = ""; pd[_PortKeys.Cluster] = "";
			pd[_PortKeys.Ret] = new _PortReturns(); pd[_PortKeys.URet] = new _PortReturns(); pd[_PortKeys.RiskNew] = 0.0;
			_PortArm.Init(set); pd[_PortKeys.State] = (int)EPortState.Flat;
		}
		public void Bar(DateTime t, int pos = 0, double pnl = 0)
		{
			m_bar++; pd[_PortKeys.Stamp] = t;
			if (!m_ver) return;
			pd[_PortKeys.Eq] = 100000 + pnl; pd[_PortKeys.Pnl] = pnl; pd[_PortKeys.Pos] = pos;
			pd[_PortKeys.State] = (int)(pos > 0 ? EPortState.Long : pos < 0 ? EPortState.Short : EPortState.Flat);
			pd[_PortKeys.RiskOpen] = 0.0; pd[_PortKeys.OpenR] = double.NaN; pd[_PortKeys.Score] = double.NaN; pd[_PortKeys.Day] = t.Date;
			if (m_armBar != m_bar) { pd[_PortKeys.RiskNew] = 0.0; pd[_PortKeys.Side] = 0; }
		}
		public void Arm(int side, double rDollar, int qty, double unitCost = double.NaN, double allocPct = double.NaN)
		{
			m_armBar = m_bar;
			_PortArm.Write((k, v) => pd[k] = v, rDollar, double.NaN, qty, unitCost, allocPct);
			pd[_PortKeys.Side] = side > 0 ? 1 : -1;
			object o; if (pd.TryGetValue(_PortKeys.Pos, out o) && (int)o == 0) pd[_PortKeys.State] = (int)EPortState.Armed;
		}
		public PortStratView View(ref DateTime day)
		{
			var v = new PortStratView { index = index };
			if (!_PortView.Read(v, k => { object o; return pd.TryGetValue(k, out o) ? o : null; }, ref day)) v.id = "_TestPortArm";
			return v;
		}
	}

	static List<PortStratView> Views(params PublisherFixture[] f) { var day = DateTime.MinValue; var l = new List<PortStratView>(); foreach (var x in f) l.Add(x.View(ref day)); return l; }

	static void NativeCheckTests()
	{
		// #160 (a): a configured ConfigPath whose file is missing / unreadable / unparseable -> ONE Warning naming the resolved path, config=fallback;
		// only an intentionally empty ConfigPath is config=ok and silent. The limits after a fallback are the code Config (MinOfProposed, the default since the migration completed), unchanged.
		{
			var w = new List<string>(); var inf = new List<string>(); bool fb;
			var code = PortMmConfig.ForProfile(EPortProfile.Starter);
			string rel = "pr160-missing-" + Guid.NewGuid().ToString("N") + "/mm-minofproposed.json", full = System.IO.Path.GetFullPath(rel);
			var rc = PortMmConfigLoader.Resolve(code, EPortProfile.Starter, rel, w, inf, out fb);
			Check(fb && rc.sizing == EPortSizing.MinOfProposed && w.Count == 1 && w[0] == $"PortMmConfig: ConfigPath file not found '{full}' (ConfigPath '{rel}'), using code Config (config=fallback)",
				$"#160 (a): relative ConfigPath missing -> one Warning naming the resolved absolute path, config=fallback, MinOfProposed ({string.Join(" | ", w)})");
			string bad = System.IO.Path.GetTempFileName(); System.IO.File.WriteAllText(bad, "{ \"sizing\": \"MinOfProposed\", ");
			w.Clear(); rc = PortMmConfigLoader.Resolve(code, EPortProfile.Starter, bad, w, inf, out fb); System.IO.File.Delete(bad);
			Check(fb && rc.sizing == EPortSizing.MinOfProposed && w.Count(x => x.Contains(bad) && x.EndsWith("(config=fallback)")) == 1, $"#160 (a): unparseable JSON -> Warning naming the path, config=fallback, MinOfProposed ({string.Join(" | ", w)})");
			string ok = System.IO.Path.GetTempFileName(); System.IO.File.WriteAllText(ok, "{ \"sizing\": \"MinOfProposed\" }");
			w.Clear(); rc = PortMmConfigLoader.Resolve(code, EPortProfile.Starter, ok, w, inf, out fb); System.IO.File.Delete(ok);
			Check(!fb && rc.sizing == EPortSizing.MinOfProposed && w.Count == 0, "#160 (a): a file that loads -> config=ok, no Warning");
			string rpo = System.IO.Path.GetTempFileName(); System.IO.File.WriteAllText(rpo, "{ \"sizing\": \"RiskParity\" }");
			w.Clear(); rc = PortMmConfigLoader.Resolve(code, EPortProfile.Starter, rpo, w, inf, out fb); System.IO.File.Delete(rpo);
			Check(!fb && rc.sizing == EPortSizing.RiskParity && w.Count == 0, "explicit JSON sizing RiskParity still selects RiskParity after MinOfProposed became the default");
			foreach (string empty in new[] { null, "", "  " })
			{
				w.Clear(); rc = PortMmConfigLoader.Resolve(code, EPortProfile.Starter, empty, w, inf, out fb);
				Check(!fb && w.Count == 0 && rc.sizing == EPortSizing.MinOfProposed, $"#160 (a): intentionally empty ConfigPath ('{empty}') -> config=ok, silent");
			}
			Check(System.Text.RegularExpressions.Regex.IsMatch(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortfolioRiskManager.Strategy.CS")), @"protected static string MyDocumentsPath\(params string\[\] parts\)"), "#160 (a): MyDocumentsPath helper for ConfigPath overrides");
		}

		// #160 (b): fill check counted in the publisher's OWN bars (new pm.stamp), not MM evaluations on the portfolio clock
		{
			Func<List<string>, int> nw = l => l.Count(x => x.Contains("Max % Capital at Risk per Position"));
			DateTime d1 = new DateTime(2024, 9, 3, 16, 0, 0), d2 = d1.AddDays(1), d3 = d1.AddDays(2), d4 = d1.AddDays(3);
			Func<int, DateTime, EPortState, int, PortStratView> S = (i, t, st, pos) => { var x = V(i, st, pos: pos); x.stamp = t; return x; };
			var j = new List<string>(); var m = MM(null, j);
			for (int k = 0; k < 12; k++)   // MSFT Daily armed at d1; the book steps every 5 minutes (ES) for an hour with no new MSFT bar
				m.Decide(D0, 1000000, true, new List<PortStratView> { S(0, d1, EPortState.Armed, 0), S(1, new DateTime(2024, 9, 4, 9, 30, 0).AddMinutes(5 * k), EPortState.Flat, 0) });
			Check(nw(j) == 0, "#160 (b): 12 five-minute book steps without a new Daily bar -> no fill warning (was: warned after 3)");
			m.Decide(D0, 1000000, true, new List<PortStratView> { S(0, d2, EPortState.Long, 1), S(1, new DateTime(2024, 9, 4, 10, 35, 0), EPortState.Flat, 0) });
			Check(nw(j) == 0, "#160 (b): filled on its next Daily bar -> no warning");
			j.Clear(); m = MM(null, j);
			m.Decide(D0, 1000000, true, new List<PortStratView> { S(0, d1, EPortState.Armed, 0) });
			foreach (var t in new[] { d1, d1, d2, d2, d3 }) m.Decide(D0, 1000000, true, new List<PortStratView> { S(0, t, EPortState.Armed, 0) });
			Check(nw(j) == 0, "#160 (b): 2 own bars after the arm -> not yet");
			m.Decide(D0, 1000000, true, new List<PortStratView> { S(0, d4, EPortState.Armed, 0) });
			var fw = j.FirstOrDefault(x => x.Contains("Max % Capital")) ?? "";
			Check(nw(j) == 1 && fw.Contains("no position after 3 of its own bars"), $"#160 (b): 3 own bars approved without a fill -> one Warning, in own bars ({fw})");
			j.Clear(); m = MM(null, j);   // a 1-minute publisher: one own bar per MM step, same as before
			for (int k = 0; k < 4; k++) m.Decide(D0, 1000000, true, new List<PortStratView> { S(0, new DateTime(2024, 9, 4, 9, 30, 0).AddMinutes(k), EPortState.Armed, 0) });
			Check(nw(j) == 1 && j.Any(x => x.Contains("after 3 of its own bars")), "#160 (b): intraday publisher on its own clock still warns after 3 bars");
		}

		// #160 (c): never-Armed fires at StopCalc for a publisher (pm.ver) that never arms; a strategy that never publishes pm.ver
		// (_TestPortArm) gets its own never-published Warning; an arming publisher gets none
		{
			var idle = new PublisherFixture(0, "_Idle@ES"); var armer = new PublisherFixture(1, "_Armer@NQ"); var tpa = new PublisherFixture(2, null, publishVer: false);
			var m = MP(EPortProfile.Starter);
			Check(m.StopCalcLines().Count == 0, "#160 (c): no evaluation -> StopCalc journals nothing");
			DateTime t0 = new DateTime(2024, 9, 3, 9, 30, 0);
			for (int k = 0; k < 5; k++)
			{
				DateTime t = t0.AddMinutes(k);
				idle.Bar(t); armer.Bar(t, k >= 3 ? 1 : 0); tpa.Bar(t);
				if (k == 2) armer.Arm(1, 500, 1, 28601, 50);
				var vs = Views(idle, armer, tpa);
				Check(vs[0].publishes && !vs[2].publishes && (k != 2 || vs[1].state == EPortState.Armed), $"#160 (c): fixture keys parse through _PortView.Read (step {k})");
				m.Decide(t.Date, 100000, true, vs);
			}
			var lines = m.StopCalcLines();
			Check(lines.Count == 2 && lines[0].StartsWith("PORT Warning: _Idle@ES#0 was never Armed in this run (5 MM evaluations)")
				&& lines[1].StartsWith("PORT Warning: _TestPortArm#2 never published pm.ver 1 in this run (5 MM evaluations): the MM denied all its entries"),
				$"#160 (c): StopCalc -> never-Armed for the idle publisher, never-published for _TestPortArm, nothing for the armer ({string.Join(" | ", lines)})");
			var late = new PublisherFixture(2, "_Late@CL"); late.Bar(t0.AddMinutes(9));
			m.Decide(t0.Date, 100000, true, Views(idle, armer, late));
			Check(m.StopCalcLines().Count(x => x.Contains("never published")) == 0 && m.StopCalcLines().Any(x => x.StartsWith("PORT Warning: _Late@CL#2 was never Armed")), "#160 (c): a strategy that starts publishing later is no longer 'never published'");
			Check(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortfolioRiskManager.Strategy.CS")).Contains("foreach (string w in m_mm.StopCalcLines()) Output.WriteLine(w);")
				&& System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortfolioRiskManager.Strategy.CS")).Contains("_PortView.Read(v, k => get(pd, k), ref day)"),
				"#160 (c): _PortfolioRiskManager.StopCalc journals StopCalcLines and view() parses keys with _PortView.Read");
		}
	}

	static void MinOfProposedTests()
	{
		const double B0 = 100000;
		// config, enum, keys
		Check((int)EPortSizing.MinOfProposed == 3 && (int)EPortSizing.CodeSize == 0 && (int)EPortSizing.RiskParity == 1 && (int)EPortSizing.VolTarget == 2, "rev 2.9: EPortSizing.MinOfProposed = 3, no renumbering");
		Check(new PortMmConfig().sizing == EPortSizing.MinOfProposed && PortMmConfig.ForProfile(EPortProfile.ScaledBook).sizing == EPortSizing.MinOfProposed, "migration complete (Ettienne 2026-12-17): MinOfProposed is the default for both profiles (rev 2.9 §5.3c item 1 until then: RiskParity)");
		{
			var w = new List<string>(); var pc = PortMmConfigLoader.Parse("{ \"sizing\": \"MinOfProposed\" }", new PortMmConfig(), w);
			Check(pc.sizing == EPortSizing.MinOfProposed && w.Count == 0, "rev 2.9: JSON sizing MinOfProposed parses");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"sizing\": \"MinOfProposal\" }", new PortMmConfig(), w);
			Check(pc.sizing == EPortSizing.MinOfProposed && w.Count == 1 && w[0].Contains("MinOfProposed"), "rev 2.9: a bad sizing name warns and lists MinOfProposed (field keeps the default, now MinOfProposed)");
			Check(new PortMmConfig().tieBreakSeed == 1 && new PortMmConfig().ToString().Contains("tieBreakSeed(1)"), "rev 2.9: tieBreakSeed default 1, on the RUN line");
		}
		{
			var pd = new Dictionary<string, object>(); Action<string, object> set = (k, v) => pd[k] = v;
			_PortArm.Init(set);
			Check(_PortKeys.UnitCost == "pm.unitCost" && double.IsNaN((double)pd[_PortKeys.UnitCost]), "rev 2.9 §5.3b item 2: key pm.unitCost, NaN until armed");
			Check(_PortKeys.AllocPct == "pm.allocPct" && double.IsNaN((double)pd[_PortKeys.AllocPct]), "#160 Q2: key pm.allocPct, NaN until armed");
			_PortArm.Write(set, 500, double.NaN, 2, UA, 0.5);
			Check(Near((double)pd[_PortKeys.AllocPct], 0.5), "#160 Q2: portfolioArm writes pm.allocPct (fraction 0 to 1)");
			_PortArm.Write(set, 500, double.NaN, 2, UA, 0); bool z = double.IsNaN((double)pd[_PortKeys.AllocPct]);
			_PortArm.Write(set, 500, double.NaN, 2, UA, 1.01); bool o = double.IsNaN((double)pd[_PortKeys.AllocPct]);
			_PortArm.Write(set, 500, double.NaN, 2, UA);
			Check(z && o && double.IsNaN((double)pd[_PortKeys.AllocPct]), "#160 Q2: allocPct outside (0, 1] or not given -> NaN (no stale value)");
			Check(_PortArm.DefaultAllocPct(true, false) == 0.5 && _PortArm.DefaultAllocPct(false, true) == 0.3 && double.IsNaN(_PortArm.DefaultAllocPct(false, false)), "#160 Q2: default AllocationPct futures 0.5, stocks / ETFs 0.3, other classes none (overview §7.8.1)");
			Check(_PortMath.CeilingSize(0.5, 100000, UA) == 1 && _PortMath.CeilingSize(0.3, 100000, 150) == 200 && _PortMath.CeilingSize(double.NaN, 100000, UA) == int.MaxValue && _PortMath.CeilingSize(0.5, 100000, 50000) == 1, "#160 Q2: ceiling = floor(allocPct x book / unitCost)");
			_PortArm.Write(set, 500, double.NaN, 2, UA);
			Check(Near((double)pd[_PortKeys.UnitCost], UA) && (int)pd[_PortKeys.QtyCode] == 2, "rev 2.9: portfolioArm writes pm.unitCost with pm.qtyCode");
			_PortArm.Write(set, 500, double.NaN, 2);
			Check(double.IsNaN((double)pd[_PortKeys.UnitCost]), "rev 2.9: no unitCost given -> NaN (not a stale value)");
			_PortArm.Write(set, 500, double.NaN, 2, -5); bool neg = double.IsNaN((double)pd[_PortKeys.UnitCost]);
			_PortArm.Write(set, 500, double.NaN, 2, double.PositiveInfinity);
			Check(neg && double.IsNaN((double)pd[_PortKeys.UnitCost]), "rev 2.9: unitCost <= 0 or infinite -> NaN");
		}

		// T-P30 / T-P31: n = min(qtyCode, nBook)
		{
			var j = new List<string>(); var d = MOP(j).Decide(D0, B0, true, L(U(0, UA, qty: 1)));
			Check(d[0].allowEntries && d[0].entryContracts == 1 && j.Any(x => x == "PORT Info: allow S0#0 proposed(1) book(2) alloc(3) n(1) bind(Proposal) ceiling(none) remaining(3) unit $28601.00 committed $0.00 of book $100000.00"),
				$"T-P30: qtyCode 1 < nBook 2 -> n = qtyCode, bind(Proposal) ({string.Join(" | ", j)})");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(0, 1000, qty: 5)));
			Check(d[0].allowEntries && d[0].entryContracts == 2 && j.Any(x => x.StartsWith("PORT Info: allow S0#0 proposed(5) book(2) alloc(100) n(2) bind(Book)")), $"T-P31: nBook 2 < qtyCode 5 -> n = nBook, bind(Book) ({string.Join(" | ", j)})");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(0, 40000, qty: 5)));
			Check(d[0].allowEntries && d[0].entryContracts == 2 && j.Any(x => x.StartsWith("PORT Info: allow S0#0 proposed(5) book(2) alloc(2) n(2) bind(Book) ")), "T-P31: nBook == nAlloc -> bind(Book)");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(0, 40000, qty: 5, r: 100)));
			Check(d[0].allowEntries && d[0].entryContracts == 2 && j.Any(x => x.StartsWith("PORT Info: allow S0#0 proposed(5) book(10) alloc(2) n(2) bind(BookAllocation)")), $"rev 2.9: book allocation binds -> bind(BookAllocation) ({string.Join(" | ", j)})");
			var rp = MP(EPortProfile.Starter).Decide(D0, B0, true, L(U(0, UA, qty: 1)));
			Check(rp[0].allowEntries && rp[0].entryContracts == 2, "rev 2.9: RiskParity unchanged (ignores qtyCode and unitCost, n = nBook 2 at 1%)");
		}

		// T-P32: the weekly halve scales n under MinOfProposed instead of denying (CodeSize denies)
		{
			var j = new List<string>(); var m = MOP(j);
			m.Decide(D0, B0, true, L(U(0, 1000, EPortState.Long, 2, pos: 2)));
			m.Decide(D0, B0, true, L(U(0, 1000, EPortState.Flat, 2, pos: 0, pnl: -3000)));   // -3000 / (500 x 2) = -3R: weekly halve
			var d = m.Decide(D0.AddDays(1), B0, true, L(U(0, 1000, qty: 10, pnl: -3000, r: 100)));
			int full = (int)Math.Floor(0.01 * (B0 - 3000) / 100 + 1e-9), half = (int)Math.Floor(0.5 * 0.01 * (B0 - 3000) / 100 + 1e-9);
			Check(d[0].allowEntries && d[0].entryContracts == half && half == 4 && full == 9, $"T-P32: weekly halve -> n {d[0].entryContracts} (half of nBook {full}), not denied ({d[0].reason})");
			var cm = MM(c => c.sizing = EPortSizing.CodeSize);
			cm.Decide(D0, B0, true, L(U(0, 1000, EPortState.Long, 2, pos: 2)));
			cm.Decide(D0, B0, true, L(U(0, 1000, EPortState.Flat, 2, pos: 0, pnl: -3000)));
			var cd = cm.Decide(D0.AddDays(1), B0, true, L(U(0, 1000, qty: 10, pnl: -3000, r: 100)));
			Check(!cd[0].allowEntries && cd[0].reason == "throttle under CodeSize", $"T-P32: same history under CodeSize denies ({cd[0].reason})");
		}

		// T-P33 / T-P34 and the unitCost deny
		{
			var d = MOP().Decide(D0, B0, true, L(U(0, UA, qty: 0)));
			Check(!d[0].allowEntries && d[0].reason == "no qtyCode", $"T-P33: qtyCode 0 -> no qtyCode ({d[0].reason})");
			d = MOP().Decide(D0, B0, true, L(U(0, UA, qty: -1)));
			Check(!d[0].allowEntries && d[0].reason == "no qtyCode", "T-P33: qtyCode < 0 -> no qtyCode");
			d = MOP().Decide(D0, B0, true, L(U(0, UA, qty: 3, r: 2000)));
			Check(!d[0].allowEntries && d[0].reason == "size < minContracts", $"T-P34: nBook 0 -> size < minContracts ({d[0].reason})");
			d = MOP().Decide(D0, B0, true, L(U(0, double.NaN, qty: 1)));
			Check(!d[0].allowEntries && d[0].reason == "no unitCost", $"rev 2.9 §5.3b item 2: unitCost NaN -> no unitCost ({d[0].reason})");
			d = MOP().Decide(D0, B0, true, L(U(0, 0, qty: 1)));
			Check(!d[0].allowEntries && d[0].reason == "no unitCost", "rev 2.9 §5.3b item 2: unitCost 0 -> no unitCost");
			d = MOP().Decide(D0, B0, true, L(V(0, qty: 1)));
			Check(!d[0].allowEntries && d[0].reason == "no unitCost" && MP(EPortProfile.Starter).Decide(D0, B0, true, L(V(0, qty: 1)))[0].allowEntries, "rev 2.9 §5.3b item 7: no unitCost denies under MinOfProposed only");
		}

		// T-P35 / T-P40 property: never n > qtyCode, n > 0 when allowed, Σ committed <= book on every step (constant book)
		{
			var rng = new _Rng(_Rng.Seed(2935, 40)); bool okN = true, okC = true; int allowed = 0, denied = 0; string bad = "";
			for (int run = 0; run < 40; run++)
			{
				var m = MOP(seed: run + 1); int ns = 6; var pos = new int[ns]; var unit = new double[ns]; var armed = new bool[ns]; var qty = new int[ns]; var rd = new double[ns];
				for (int k = 0; k < ns; k++) unit[k] = 5000 + rng.NextInt(60000);
				for (int step = 0; step < 60; step++)
				{
					var l = new List<PortStratView>();
					for (int k = 0; k < ns; k++)
					{
						if (pos[k] != 0 && rng.NextInt(4) == 0) pos[k] = rng.NextInt(2) == 0 ? 0 : Math.Sign(pos[k]) * Math.Max(1, Math.Abs(pos[k]) / 2);   // exit / partial exit
						if (pos[k] == 0 && !armed[k] && rng.NextInt(3) == 0) { armed[k] = true; qty[k] = 1 + rng.NextInt(6); rd[k] = 100 + rng.NextInt(900); }
						var x = U(k, unit[k], pos[k] != 0 ? EPortState.Long : armed[k] ? EPortState.Armed : EPortState.Flat, qty[k], pos[k], 0, rd[k] > 0 ? rd[k] : 500);
						l.Add(x);
					}
					var d = m.Decide(D0, B0, true, l);
					double sum = m.Committed;
					for (int k = 0; k < ns; k++)
					{
						if (!d[k].allowEntries) { if (armed[k] && pos[k] == 0) denied++; continue; }
						allowed++;
						if (!(d[k].entryContracts > 0 && d[k].entryContracts <= qty[k])) { okN = false; bad = $"run {run} step {step} S{k} n {d[k].entryContracts} qty {qty[k]}"; }
						sum += d[k].entryContracts * unit[k];
						pos[k] = d[k].entryContracts; armed[k] = false;   // fills on the next step
					}
					if (sum > B0 + 1e-6) { okC = false; bad = $"run {run} step {step} committed {sum}"; }
				}
			}
			Check(okN && allowed > 100, $"T-P35: never n > qtyCode, n > 0 ({allowed} allowed) {bad}");
			Check(okC && denied > 20, $"T-P40: committed + allowed this step <= book on every step ({denied} denied) {bad}");
		}

		// T-P36: first come, first served across bars; exit releases
		{
			var j = new List<string>(); var m = MOP(j);
			var d1 = m.Decide(D0, B0, true, L(U(0, UA, alloc: 0.5), U(1, UB, EPortState.Flat, alloc: 0.5), U(2, UA, EPortState.Flat, alloc: 0.5)));
			var d2 = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, alloc: 0.5), U(1, UB, alloc: 0.5), U(2, UA, EPortState.Flat, alloc: 0.5)));
			Check(d1[0].allowEntries && d1[0].entryContracts == 1 && d2[1].allowEntries && d2[1].entryContracts == 1 && Near(m.Committed, UA), "T-P36: A bar 1 n 1, B bar 2 n 1");
			var d3 = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, alloc: 0.5), U(1, UB, EPortState.Long, pos: 1, alloc: 0.5), U(2, UA, alloc: 0.5)));
			Check(Near(m.Committed, 74628) && !d3[2].allowEntries && d3[2].reason == "book allocation"
				&& j.Contains("PORT Info: S2#2 skipped: book allocation remaining $25372.00 < unit $28601.00 (committed $74628.00 of book $100000.00)"), $"T-P36: committed 74 628, C bar 3 denied book allocation ({d3[2].reason} | {j.Last()})");
			var d4 = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Flat, pos: 0, alloc: 0.5), U(1, UB, EPortState.Long, pos: 1, alloc: 0.5), U(2, UA, EPortState.Flat, alloc: 0.5)));
			Check(Near(m.Committed, UB), "T-P36: A exits bar 4 -> its 28 601 released");
			var d5 = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Flat, alloc: 0.5), U(1, UB, EPortState.Long, pos: 1, alloc: 0.5), U(2, UA, alloc: 0.5)));
			Check(d5[2].allowEntries && d5[2].entryContracts == 1, $"T-P36: C re-arms bar 5 -> n 1 ({d5[2].reason})");
			int skips = j.Count(x => x.Contains("skipped: book allocation"));
			m.Decide(D0, B0, true, L(U(0, UA, alloc: 0.5), U(1, UB, EPortState.Long, pos: 1, alloc: 0.5), U(2, UA, EPortState.Long, pos: 1, alloc: 0.5), U(3, UB, alloc: 0.5)));
			m.Decide(D0, B0, true, L(U(0, UA, alloc: 0.5), U(1, UB, EPortState.Long, pos: 1, alloc: 0.5), U(2, UA, EPortState.Long, pos: 1, alloc: 0.5), U(3, UB, alloc: 0.5)));
			Check(j.Count(x => x.Contains("skipped: book allocation")) == skips + 2, "rev 2.9: the book allocation skip is journalled once per strategy while it lasts");
		}

		// T-P37 / T-P37b: same-step tie in seeded random order, exactly one allowed, reproducible
		{
			Func<int, List<string>, PortDecision[]> tie = (seed, j) =>
			{
				var m = MOP(j, seed);
				m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1), U(1, UB, EPortState.Flat), U(2, UB, EPortState.Flat)));
				var b = U(1, UB); b.stamp = new DateTime(2024, 3, 11, 9, 31, 0); var dd = U(2, UB); dd.stamp = b.stamp;
				return m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1), b, dd));
			};
			var j1 = new List<string>(); var t1 = tie(1, j1); var j1b = new List<string>(); var t1b = tie(1, j1b);
			int win1 = t1[1].allowEntries ? 1 : 2;
			Check(t1[1].allowEntries != t1[2].allowEntries && t1[3 - win1].reason == "book allocation", $"T-P37: seed 1 -> exactly one of B / D allowed ({t1[1].reason} / {t1[2].reason})");
			Check(t1b[1].allowEntries == t1[1].allowEntries && t1b[2].allowEntries == t1[2].allowEntries && j1.SequenceEqual(j1b), "T-P37: a rerun with the same seed gives the identical order and journal");
			string tl = j1.FirstOrDefault(x => x.StartsWith("PORT Info: tie on"));
			Check(tl == $"PORT Info: tie on 2024-03-11 09:31 seed(1): S{win1}#{win1} > S{3 - win1}#{3 - win1}", $"T-P37: tie journalled once with bar and seed ({tl})");
			Check(j1.Count(x => x.StartsWith("PORT Info: tie on")) == 1, "T-P37: one tie line");
			int flip = -1;
			for (int seed = 2; seed <= 64 && flip < 0; seed++)
			{
				var t = tie(seed, new List<string>());
				Check(t[1].allowEntries != t[2].allowEntries, $"T-P37b: seed {seed} still exactly one allowed");
				if (t[3 - win1].allowEntries) flip = seed;
			}
			Check(flip > 0, $"T-P37b: a different seed flips the order (seed {flip})");
			Check(_PortMath.TieKey(1, 5, 2) == _PortMath.TieKey(1, 5, 2) && _PortMath.TieKey(1, 5, 2) == _Rng.Seed(1, 5, 2) && _PortMath.TieKey(1, 5, 2) != _PortMath.TieKey(2, 5, 2), "rev 2.9: tie key is the counter-based _Rng hash of (seed, arm step, index)");
			Check(!System.Text.RegularExpressions.Regex.IsMatch(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortMM.Function.CS")), @"new\s+(System\.)?Random\s*\("), "rev 2.9: no System.Random in _PortMM");
		}

		// T-P37c: different bars stay first come, first served whatever the seed (D has the lower index and the higher score)
		{
			bool ok = true; string why = "";
			for (int seed = 1; seed <= 32; seed++)
			{
				var m = MOP(null, seed);
				Func<EPortState, int, PortStratView> E = (st, p) => U(4, UB, st, pos: p);
				m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1), U(1, UB, EPortState.Flat), U(2, UB, EPortState.Flat), E(EPortState.Long, 1)));
				var b = U(2, UB); b.score = 0.1;
				var x2 = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1), U(1, UB, EPortState.Flat), b, E(EPortState.Long, 1)));   // B arms bar 2: no room
				var dd = U(1, UB); dd.score = 9;
				var x3 = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1), dd, b, E(EPortState.Flat, 0)));                        // E exits; D arms bar 3
				if (!(x2[2].reason == "book allocation" && x3[2].allowEntries && !x3[1].allowEntries && x3[1].reason == "book allocation")) { ok = false; why = $"seed {seed}: {x2[2].reason} {x3[2].reason} {x3[1].reason}"; }
			}
			Check(ok, $"T-P37c: B armed bar 2, D bar 3 -> B first for every seed, pm.score ignored {why}");
		}

		// T-P38: partial exit releases its share at the frozen unit cost
		{
			var m = MOP();
			m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, 3, pos: 3), U(1, UB, EPortState.Flat)));
			var d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, 3, pos: 3), U(1, UB)));
			Check(Near(m.Committed, 3 * UA) && !d[1].allowEntries && d[1].reason == "book allocation", "T-P38: 3 x 28 601 = 85 803 committed, B denied");
			d = m.Decide(D0, B0, true, L(U(0, 99999, EPortState.Long, 3, pos: 1), U(1, UB)));
			Check(Near(m.Committed, UA) && d[1].allowEntries && d[1].entryContracts == 1, $"T-P38: partial exit 3 -> 1 releases 2 x 28 601 (frozen unit, not the new 99 999), B allowed ({m.Committed})");
			d = m.Decide(D0, B0, true, L(U(0, 99999, EPortState.Short, 1, pos: -2), U(1, UB, EPortState.Long, pos: 1)));
			Check(Near(m.Committed, 2 * 99999 + UB), "rev 2.9: a flip re-freezes the unit cost of the new position (short commits like a long)");
		}

		// T-P39: stock, unitCost = entry price per share
		{
			var j = new List<string>(); var m = MOP(j);
			var d = m.Decide(D0, B0, true, L(U(0, 150, qty: 400, r: 2)));
			Check(d[0].allowEntries && d[0].entryContracts == 400, "T-P39: stock 400 sh at $150, nBook 500, nAlloc 666 -> n 400 (Proposal)");
			m = MOP(j); j.Clear();
			d = m.Decide(D0, B0, true, L(U(1, 125, EPortState.Short, 400, pos: -400, r: 2, side: -1), U(0, 150, qty: 400, r: 2)));
			Check(Near(m.Committed, 50000) && d[1].allowEntries && d[1].entryContracts == 333 && j.Any(x => x.Contains("alloc(333) n(333) bind(BookAllocation)")), $"T-P39: a 400 sh short at $125 commits 50 000 -> n 333 ({d[1].entryContracts} {string.Join(" | ", j)})");
		}

		// T-P41 / T-P42: equity below committed blocks new entries only; recovery by exit or by equity
		{
			var j = new List<string>(); var m = MOP(j);
			m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1), U(1, UB, EPortState.Long, pos: 1), U(2, UA, EPortState.Flat)));
			Check(Near(m.Committed, 74628) && !m.BelowCommitted, "T-P41: committed 74 628 of 100 000");
			var d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, pnl: -15000), U(1, UB, EPortState.Long, pos: 1, pnl: -15000), U(2, UA)));
			Check(m.BelowCommitted && !d[0].forceClose && !d[1].forceClose && !d[0].pause && !d[1].pause && !d[2].allowEntries && d[2].reason == "book allocation"
				&& j.Contains("PORT Info: S2#2 skipped: book allocation remaining $0 (committed $74628.00 > book $70000.00)"), $"T-P41: book 70 000 < committed -> no ForceClose, new arm denied remaining $0 ({d[2].reason} | {j.LastOrDefault()})");
			m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, pnl: -15000), U(1, UB, EPortState.Long, pos: 1, pnl: -15000), U(2, UA)));
			Check(j.Count(x => x.StartsWith("PORT Warning: book equity below committed allocation")) == 1, "T-P41: one Warning while the state lasts");
			d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, pnl: -15000), U(1, UB, EPortState.Flat, pos: 0, pnl: -15000), U(2, UA)));
			Check(!m.BelowCommitted && Near(m.Committed, UA) && d[2].allowEntries && d[2].entryContracts == 1 && j.Count(x => x.StartsWith("PORT Info: book equity back above committed allocation")) == 1, $"T-P41: B exits (committed 28 601) -> next arm allowed, one Info ({d[2].reason})");

			j.Clear(); m = MOP(j);
			m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1), U(1, UB, EPortState.Long, pos: 1), U(2, UA, EPortState.Flat)));
			m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, pnl: -15000), U(1, UB, EPortState.Long, pos: 1, pnl: -15000), U(2, UA, qty: 2)));
			d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, pnl: 5000), U(1, UB, EPortState.Long, pos: 1, pnl: 5000), U(2, UA, qty: 2)));
			Check(!m.BelowCommitted && d[2].allowEntries && d[2].entryContracts == 1 && j.Any(x => x.Contains("book(2) alloc(1) n(1) bind(BookAllocation)")) && j.Count(x => x.StartsWith("PORT Info: book equity back above")) == 1,
				$"T-P42: equity recovers to 110 000 without an exit -> allowed up to the new remainder 35 372 (n 1 of 2) ({d[2].reason})");
		}

		// T-P43 (#160 Q1, Ettienne 2026-11-30 "use current-step equity"): nBook, the AllocationPct ceiling and the book remainder use the
		// book of the SAME Decide call (Σ pm.pnl the strategies wrote earlier in this MM step), never the previous step's book.
		{
			var j = new List<string>(); var m = MOP(j);
			var d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Flat), U(1, UA, qty: 10, r: 100, alloc: 0.5)));
			Check(d[1].entryContracts == 1, "T-P43: book 100 000 -> ceiling 50% / 28 601 = 1");
			d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Flat, pnl: 100000), U(1, UA, qty: 10, r: 100, alloc: 0.5)));
			Check(d[1].allowEntries && d[1].entryContracts == 3 && j.Any(x => x.Contains("ceiling(50% = 3) remaining(6)") && x.EndsWith("of book $200000.00")),
				$"T-P43: same-step book 200 000 -> ceiling 3, remaining 6, nBook 20, n 3 (not last step's 1) ({d[1].entryContracts} | {j.LastOrDefault()})");
			d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Flat, pnl: -60000), U(1, UA, qty: 10, r: 100, alloc: 0.5)));
			Check(!d[1].allowEntries && d[1].reason == "allocation ceiling" && j.Contains("PORT Info: S1#1 skipped: allocation ceiling 50% of book $40000.00 = $20000.00 < unit $28601.00"),
				$"T-P43: same-step book 40 000 -> ceiling 20 000 < unit, denied on this step ({d[1].reason})");
			d = m.Decide(D0, B0, true, L(U(0, UA, EPortState.Flat, pnl: -60000), U(1, UA, qty: 10, r: 100, side: 1, alloc: 0.5)));
			Check(!d[1].allowEntries && Near(m.Book, 40000), $"T-P43: MM Book is the same-step book ({m.Book})");
		}

		// T-P44 (#160 Q2): per-strategy AllocationPct ceiling together with the book remainder: cap = min(own ceiling, remaining)
		{
			var j = new List<string>(); var d = MOP(j).Decide(D0, B0, true, L(U(0, UA, qty: 5, r: 100, alloc: 0.5)));
			Check(d[0].allowEntries && d[0].entryContracts == 1 && j.Any(x => x.StartsWith("PORT Info: allow S0#0 proposed(5) book(10) alloc(1) n(1) bind(Allocation) ceiling(50% = 1) remaining(3)")),
				$"T-P44: ceiling 50% x 100 000 / 28 601 = 1 binds below remaining 3 -> n 1 bind(Allocation) ({string.Join(" | ", j)})");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(0, UA, qty: 5, r: 100, alloc: 0.2)));
			Check(!d[0].allowEntries && d[0].reason == "allocation ceiling" && j.Contains("PORT Info: S0#0 skipped: allocation ceiling 20% of book $100000.00 = $20000.00 < unit $28601.00"), $"T-P44: 20% ceiling < one unit -> denied allocation ceiling ({d[0].reason})");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(1, UB, EPortState.Long, pos: 1, alloc: 0.5), U(0, 20000, qty: 5, r: 100, alloc: 0.5)));
			Check(d[1].allowEntries && d[1].entryContracts == 2 && j.Any(x => x.Contains("alloc(2) n(2) bind(BookAllocation) ceiling(50% = 2) remaining(2)")), $"T-P44: ceiling 2 = remaining 2 -> bind(BookAllocation) ({string.Join(" | ", j)})");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(1, UB, EPortState.Long, pos: 1, alloc: 0.5), U(0, UA, qty: 5, r: 100, alloc: 0.9)));
			Check(d[1].allowEntries && d[1].entryContracts == 1 && j.Any(x => x.Contains("alloc(1) n(1) bind(BookAllocation) ceiling(90% = 3) remaining(1)")), "T-P44: a 90% ceiling still gets only the remainder (first come, first served)");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(0, 150, qty: 400, r: 2, alloc: 0.3)));
			Check(d[0].allowEntries && d[0].entryContracts == 200 && j.Any(x => x.Contains("proposed(400) book(500) alloc(200) n(200) bind(Allocation) ceiling(30% = 200) remaining(666)")), "T-P44: stock 30% of 100 000 at $150 = 200 sh ceiling");
			j.Clear(); d = MOP(j).Decide(D0, B0, true, L(U(0, UA, qty: 5, r: 100)));
			Check(d[0].allowEntries && d[0].entryContracts == 3 && j.Count(x => x.Contains("no pm.allocPct")) == 1 && j.Any(x => x.Contains("ceiling(none) remaining(3)")), "T-P44: no pm.allocPct -> book remainder only, noted once");
			var rp = MP(EPortProfile.Starter).Decide(D0, B0, true, L(U(0, UA, qty: 1, alloc: 0.01)));
			Check(rp[0].allowEntries && rp[0].entryContracts == 2, "T-P44: RiskParity ignores pm.allocPct");
			var m2 = MOP(); m2.Decide(D0, B0, true, L(U(0, UA, EPortState.Long, pos: 1, alloc: 0.5)));
			var r2 = U(0, UA, EPortState.Long, 1, pos: 1, side: -1, alloc: 0.5); r2.riskOpen = 500;
			var x2 = m2.Decide(D0, B0, true, L(r2));
			Check(x2[0].allowEntries && x2[0].entryContracts == 1, "T-P44: a reversal gets its own ceiling on the current book after releasing its closing leg");
		}

		// reversal under MinOfProposed: the closing leg's commitment is released
		{
			var m = MOP(null, 1, c => c.fillCheckEvals = 0);
			m.Decide(D0, B0, true, L(U(0, UB, EPortState.Long, pos: 1), U(1, UA, EPortState.Long, pos: 1)));
			var r = U(0, UB, EPortState.Long, 1, pos: 1, side: -1); r.riskOpen = 500;
			var d = m.Decide(D0, B0, true, L(r, U(1, UA, EPortState.Long, pos: 1)));
			Check(d[0].allowEntries && d[0].allowShort && d[0].entryContracts == 1, $"rev 2.9: a reversal sees the book without its own closing leg ({d[0].reason})");
		}

		// §5.3c item 6: never-Armed publisher warning (all sizing modes)
		{
			var m = MP(EPortProfile.Starter);
			m.Decide(D0, B0, true, L(V(0), V(1, EPortState.Flat), V(2, EPortState.Flat)));
			m.Decide(D0, B0, true, L(V(0, EPortState.Long, pos: 2), V(1, EPortState.Flat), V(2, EPortState.Armed)));
			var w = m.NeverArmedWarnings();
			Check(w.Count == 1 && w[0].StartsWith("PORT Warning: S1#1 was never Armed in this run (2 MM evaluations)"), $"§5.3c item 6: one Warning for the publisher that never armed ({string.Join(" | ", w)})");
			var np = new PortStratView { index = 3, id = "X", publishes = false };
			m.Decide(D0, B0, true, L(V(0, EPortState.Long, pos: 2), V(1, EPortState.Flat), V(2, EPortState.Flat), np));
			Check(m.NeverArmedWarnings().Count == 1, "§5.3c item 6: a non-publisher is not warned");
		}
	}


	// ---------------- #159 shared sizer (_PortSize) ----------------
	// Instruments: margin rows (maintenance, cents) as in InstrumentConfig.margins (InstrumentTests pins the rows themselves).
	struct Ins { public string name; public bool fut, stk; public double bpv; public long marginLong, marginShort; public long Margin(int side) { return side > 0 ? marginLong : marginShort; } }
	static readonly Ins ES = new Ins { name = "ES", fut = true, bpv = 50, marginLong = 2552404, marginShort = 2552404 };
	static readonly Ins NQ = new Ins { name = "NQ", fut = true, bpv = 20, marginLong = 4809887, marginShort = 4805030 };
	static readonly Ins MES = new Ins { name = "MES", fut = true, bpv = 5, marginLong = 255240, marginShort = 255240 };
	static readonly Ins MNQ = new Ins { name = "MNQ", fut = true, bpv = 2, marginLong = 480989, marginShort = 480503 };
	static readonly Ins NES = new Ins { name = "NES", fut = true, bpv = 0.5, marginLong = 25524, marginShort = 25524 };
	static readonly Ins NNQ = new Ins { name = "NNQ", fut = true, bpv = 0.2, marginLong = 48099, marginShort = 48050 };
	static readonly Ins E6 = new Ins { name = "6E", fut = true, bpv = 125000, marginLong = 290592, marginShort = 290592 };
	static readonly Ins CL = new Ins { name = "CL", fut = true, bpv = 1000, marginLong = 1500000, marginShort = 1500000 };
	static readonly Ins AAPL = new Ins { name = "AAPL", stk = true, bpv = 1, marginLong = -1, marginShort = -1 };
	static readonly Ins SPY = new Ins { name = "SPY", stk = true, bpv = 1, marginLong = -1, marginShort = -1 };   // ETF: MC category Stock

	static SizeProposal P3(Ins i, double e, int side, double entry, double stop, double adv, double widened = double.NaN, double alloc = 0, double risk = 0.01, double maxAdv = 0.2)
	{
		double a = _PortSize.ResolveAllocationPct(alloc, i.fut, i.stk);
		return _PortSize.Propose(ESizingMode.ThreeCap, 2, e, a, risk, maxAdv, side, entry, stop, widened, i.bpv, _PortSize.UnitCost(i.fut, i.stk, i.Margin(side), entry, i.bpv), adv);
	}
	static bool Is(SizeProposal p, int qA, int qR, int qV, int q, ESizeBind b) { return p.qA == qA && p.qR == qR && p.qV == qV && p.q == q && p.bind == b; }

	static void Sizer()
	{
		// confirmed constants (Ettienne 2026-12-07) and decided defaults (overview §7.8.1)
		Check(_PortSize.AdvDays == 20 && _PortSize.FixedContractsDefault == 2 && _PortSize.AllocationPctClassDefault == 0 && _PortSize.RiskPctDefault == 0.01 && _PortSize.MaxAdvPctDefault == 0.2, "sizer: defaults 20 days / 2 contracts / alloc 0 / risk 0.01 / adv 0.2");
		Check(_PortSize.ResolveAllocationPct(0, true, false) == 0.5 && _PortSize.ResolveAllocationPct(0, false, true) == 0.3 && double.IsNaN(_PortSize.ResolveAllocationPct(0, false, false))
			&& _PortSize.ResolveAllocationPct(0.25, true, false) == 0.25 && _PortSize.ResolveAllocationPct(1, false, true) == 1 && double.IsNaN(_PortSize.ResolveAllocationPct(1.01, true, false)), "sizer: AllocationPct 0 = class default (0.5 future, 0.3 stock/ETF)");
		Check(_PortArm.AllocPctSpotFx == 0.3 && _PortArm.AllocPctCrypto == 0.3 && _PortSize.ResolveAllocationPct(0, false, false, true, false) == 0.3 && _PortSize.ResolveAllocationPct(0, false, false, false, true) == 0.3
			&& double.IsNaN(_PortSize.ResolveAllocationPct(0, false, false, false, false)), "sizer: AllocationPct 0 = 0.3 for spot FX and crypto (P16), still NaN for other classes");
		// floor (item 3)
		Check(_PortSize.Floor(1.999999) == 1 && _PortSize.Floor(2 - 1e-12) == 2 && _PortSize.Floor(0.9999) == 0 && _PortSize.Floor(double.NaN) == 0 && _PortSize.Floor(-3) == 0
			&& _PortSize.Floor(double.PositiveInfinity) == int.MaxValue && _PortSize.Floor(1e20) == int.MaxValue, "sizer: Floor never rounds up past a cap");
		// unit cost
		Check(_PortSize.UnitCost(true, false, 2552404, 5000, 50) == 25524.04 && double.IsNaN(_PortSize.UnitCost(true, false, -1, 5000, 50)) && _PortSize.UnitCost(false, true, -1, 190.5, 1) == 190.5
			&& double.IsNaN(_PortSize.UnitCost(false, false, 100, 50, 1)), "sizer: unit cost = maintenance margin (future), price x BPV (stock), NaN otherwise");

		// ES: allocation binds at $100k (qA 1 = floor(50000 / 26076)); risk binds at $1m; zero size at $20k
		var p = P3(ES, 100000, 1, 5000, 4990, 1.5e6);
		Check(Is(p, 1, 2, 300000, 1, ESizeBind.Allocation) && !p.widened && Near(p.riskDistance, 10), "ES $100k: qA 1 qR 2 qV 300000 -> 1 Allocation");
		p = P3(ES, 1e6, 1, 5000, 4980, 1.5e6);
		Check(Is(p, 19, 10, 300000, 10, ESizeBind.Risk), "ES $1m: qA 19 qR 10 -> 10 Risk");
		p = P3(ES, 20000, 1, 5000, 4990, 1.5e6);
		Check(Is(p, 0, 0, 300000, 0, ESizeBind.Allocation) && p.Skipped, "ES $20k: zero size skip, bind Allocation (first of the tie)");
		p = P3(ES, 100000, -1, 5000, 5010, 1.5e6);
		Check(Is(p, 1, 2, 300000, 1, ESizeBind.Allocation), "ES short mirrors long");
		// NQ: tie Allocation / Risk -> Allocation; wider stop -> Risk
		p = P3(NQ, 200000, 1, 18000, 17950, 5e5);
		Check(Is(p, 2, 2, 100000, 2, ESizeBind.Allocation), "NQ tie qA = qR = 2 -> bind Allocation (PROPOSED order)");
		p = P3(NQ, 200000, 1, 18000, 17900, 5e5);
		Check(Is(p, 2, 1, 100000, 1, ESizeBind.Risk), "NQ 100-pt stop: Risk binds at 1");
		p = P3(NQ, 40000, -1, 18000, 18030, 5e5);
		Check(Is(p, 0, 0, 100000, 0, ESizeBind.Allocation) && p.Skipped, "NQ $40k: margin 43176 > 50% -> zero size");
		// MES: ADV binds on a thin ADV
		p = P3(MES, 100000, 1, 5000, 4990, 50);
		Check(Is(p, 19, 20, 10, 10, ESizeBind.Adv), "MES thin ADV 50: qV 10 binds");
		p = P3(MES, 100000, 1, 5000, 4990, 4);
		Check(Is(p, 19, 20, 0, 0, ESizeBind.Adv) && p.Skipped, "MES ADV 4: qV 0 -> skip bind Adv");
		// NES (E-nano S&P, 1/100 of ES): allocation binds at $100k; ADV binds on a thin book — mirrors MES
		p = P3(NES, 100000, 1, 5000, 4990, 1.5e6);
		Check(Is(p, 195, 200, 300000, 195, ESizeBind.Allocation) && !p.widened, "NES $100k: qA 195 qR 200 -> 195 Allocation (10x MES)");
		p = P3(NES, 100000, 1, 5000, 4990, 50);
		Check(Is(p, 195, 200, 10, 10, ESizeBind.Adv), "NES thin ADV 50: qV 10 binds");
		p = P3(NES, 100000, 1, 5000, 4990, 4);
		Check(Is(p, 195, 200, 0, 0, ESizeBind.Adv) && p.Skipped, "NES ADV 4: qV 0 -> skip bind Adv");
		p = P3(NES, 100000, -1, 5000, 5010, 1.5e6);
		Check(Is(p, 195, 200, 300000, 195, ESizeBind.Allocation) && NES.marginLong == NES.marginShort, "NES short = long row, same size");
		// NNQ (E-nano Nasdaq, 1/100 of NQ): risk binds; long vs short rows differ — mirrors MNQ
		p = P3(NNQ, 100000, 1, 20000, 19940, 1e5);
		Check(Is(p, 103, 83, 20000, 83, ESizeBind.Risk) && !p.widened, "NNQ: qA 103 qR 83 -> 83 Risk");
		p = P3(NNQ, 100000, 1, 20000, 19940, 1e5, 19900);
		Check(Is(p, 103, 50, 20000, 50, ESizeBind.Risk) && p.widened && Near(p.riskDistance, 100), "NNQ widened stop 100 pts: resized to qR 50, not skipped");
		p = P3(NNQ, 961, 1, 20000, 19990, 1e5); var nnqS = P3(NNQ, 961, -1, 20000, 20010, 1e5);
		Check(p.qA == 0 && nnqS.qA == 1, "NNQ long 480.99 vs short 480.50 at $961: qA 0 long, 1 short (1/100 of the NQ row split)");
		Check(NES.marginLong == (long)Math.Round(ES.marginLong / 100.0) && NNQ.marginLong == (long)Math.Round(NQ.marginLong / 100.0) && NNQ.marginShort == (long)Math.Round(NQ.marginShort / 100.0), "NES/NNQ margins are Round(ES/NQ / 100) cents");
		// MNQ: risk binds; widened stop resizes (item 6), never skips unless floored to 0
		p = P3(MNQ, 100000, 1, 20000, 19940, 1e5);
		Check(Is(p, 10, 8, 20000, 8, ESizeBind.Risk) && !p.widened, "MNQ: qA 10 qR 8 -> 8 Risk");
		p = P3(MNQ, 100000, 1, 20000, 19940, 1e5, 19900);
		Check(Is(p, 10, 5, 20000, 5, ESizeBind.Risk) && p.widened && Near(p.riskDistance, 100), "MNQ widened stop 100 pts: resized to qR 5, not skipped");
		p = P3(MNQ, 100000, 1, 20000, 19940, 1e5, 19970);
		Check(Is(p, 10, 8, 20000, 8, ESizeBind.Risk) && !p.widened, "MNQ widened closer than structural: ignored");
		p = P3(MNQ, 100000, 1, 20000, 19940, 1e5, 15000);
		Check(Is(p, 10, 0, 20000, 0, ESizeBind.Risk) && p.widened && p.Skipped, "MNQ very wide widened stop: floored q 0 -> skip bind Risk");
		p = P3(MNQ, 100000, 1, 20000, 19950, 1e5);
		Check(Is(p, 10, 10, 20000, 10, ESizeBind.Allocation), "MNQ tie qA = qR = 10 -> bind Allocation (PROPOSED order)");
		// 6E: risk binds, then zero
		p = P3(E6, 100000, 1, 1.1, 1.095, 2e5);
		Check(Is(p, 17, 1, 40000, 1, ESizeBind.Risk), "6E: 50-pip stop = $625 -> qR 1");
		p = P3(E6, 50000, -1, 1.1, 1.105, 2e5);
		Check(Is(p, 8, 0, 40000, 0, ESizeBind.Risk) && p.Skipped, "6E $50k: qR 0 -> skip bind Risk");
		// CL: ADV warm-up (item 2)
		p = P3(CL, 100000, 1, 75, 74, double.NaN);
		Check(Is(p, 3, 1, 0, 0, ESizeBind.AdvWarmup) && p.Skipped, "CL ADV warm-up: q 0 bind AdvWarmup even though qA, qR > 0");
		p = P3(CL, 100000, 1, 75, 74, 3e5);
		Check(Is(p, 3, 1, 60000, 1, ESizeBind.Risk), "CL after warm-up: Risk binds at 1");
		p = P3(CL, 100000, 1, 75, 74.8, 3e5);
		Check(Is(p, 3, 5, 60000, 3, ESizeBind.Allocation), "CL narrow stop: Allocation binds at 3 ($15000 margin)");

		// P2 (Ettienne 2026-12-07): separate long / short maintenance rows, the sizer uses the one that matches the direction
		p = P3(NQ, 96101, 1, 18000, 17990, 5e5);
		Check(p.qA == 0 && p.Skipped, "NQ long uses 48098.87: 50% of $96101 = 48050.5 -> qA 0");
		p = P3(NQ, 96101, -1, 18000, 18010, 5e5);
		Check(p.qA == 1 && p.q == 1 && !p.Skipped, "NQ short uses 48050.30: 50% of $96101 = 48050.5 -> qA 1");
		p = P3(MNQ, 9619, 1, 20000, 19990, 1e5); var ps2 = P3(MNQ, 9619, -1, 20000, 20010, 1e5);
		Check(p.qA == 0 && ps2.qA == 1, "MNQ long 4809.89 vs short 4805.03 at $9619: qA 0 long, 1 short");
		var esL = P3(ES, 100000, 1, 5000, 4990, 1.5e6); var esS = P3(ES, 100000, -1, 5000, 5010, 1.5e6);
		Check(esL.qA == esS.qA && esL.qA == 1 && ES.marginLong == ES.marginShort, "ES long = short row (both stored): same size");
		Check(_PortSize.UnitCost(true, false, NQ.Margin(1), 18000, 20) == 48098.87 && _PortSize.UnitCost(true, false, NQ.Margin(-1), 18000, 20) == 48050.30, "unit cost is the margin row for the direction");

		// stock and ETF
		p = P3(AAPL, 100000, 1, 190, 188, 1e6);
		Check(Is(p, 157, 500, 200000, 157, ESizeBind.Allocation), "AAPL: 30% of $100k / $190 = 157 Allocation");
		p = P3(AAPL, 100000, 1, 190, 188, 500);
		Check(Is(p, 157, 500, 100, 100, ESizeBind.Adv), "AAPL thin ADV 500: qV 100 binds");
		p = P3(AAPL, 100000, -1, 190, 200, 1e6);
		Check(Is(p, 157, 100, 200000, 100, ESizeBind.Risk), "AAPL short $10 stop: Risk 100");
		p = P3(SPY, 1e6, 1, 500, 495, 6e7);
		Check(Is(p, 600, 2000, 12000000, 600, ESizeBind.Allocation), "SPY $1m: 600 Allocation");
		p = P3(SPY, 1e6, 1, 500, 495, 6e7, double.NaN, 0.8);
		Check(Is(p, 1600, 2000, 12000000, 1600, ESizeBind.Allocation), "SPY AllocationPct 80 overrides the class default");
		p = P3(SPY, 1000, 1, 500, 495, 6e7);
		Check(Is(p, 0, 2, 12000000, 0, ESizeBind.Allocation) && p.Skipped, "SPY $1k: one share > 30% -> zero size");
		// exact-integer floors: 50% of $104304 / 26076 = 2 exactly
		p = P3(ES, 104304, 1, 5000, 4990, 1.5e6, double.NaN, 0, 0.01);
		Check(p.qA == 2, "ES exact multiple floors to 2, not 1");

		// P13 (Ettienne 2026-12-07): a short stock is sized like a long (price x shares), no Reg-T 150%
		var aL = P3(AAPL, 100000, 1, 190, 180, 1e6); var aS = P3(AAPL, 100000, -1, 190, 200, 1e6);
		Check(aL.qA == 157 && aS.qA == 157 && aL.qR == aS.qR && aL.q == aS.q, "AAPL long and short: same qA (30% / price), no short-sale margin");
		Check(_PortSize.UnitCost(false, true, -1, 190, 1) == 190 && _PortSize.UnitCost(false, true, 123456, 190, 1) == 190, "stock unit cost = price x shares even if a margin value is passed");

		// P10 (Ettienne 2026-12-07): spot FX and crypto size on a margin row when one exists; no row = unknown unit cost (StartCalc refuses first)
		var fxI = new Ins { name = "EURUSD", fut = true, bpv = 100000, marginLong = 300000, marginShort = 300000 };   // illustrative row, not a shipped figure
		p = P3(fxI, 100000, 1, 1.1, 1.095, 1e6, double.NaN, 0.4);
		Check(p.qA == 13 && p.q == p.qR && p.bind != ESizeBind.Invalid, "spot FX with a margin row (3000.00) and an explicit AllocationPct 40: qA 13");
		p = P3(new Ins { name = "BTCUSD", fut = true, bpv = 1, marginLong = -1, marginShort = -1 }, 100000, 1, 60000, 59000, 1e6, double.NaN, 0.4);
		Check(p.bind == ESizeBind.Invalid && p.invalid.Contains("unitCost"), "crypto with no margin row: unit cost unknown -> Invalid");
		Check(_PortSize.ResolveAllocationPct(0, false, false, true, false) == 0.3, "P16: spot FX AllocationPct 0 resolves to 0.3");
		p = _PortSize.Propose(ESizingMode.ThreeCap, 2, 100000, 0.3, 0.01, 0.2, 1, 1.1, 1.095, double.NaN, 100000, 3000, 1e6);
		var pFx0 = _PortSize.Propose(ESizingMode.ThreeCap, 2, 100000, _PortSize.ResolveAllocationPct(0, false, false, true, false), 0.01, 0.2, 1, 1.1, 1.095, double.NaN, 100000, 3000, 1e6);
		Check(pFx0.qA == p.qA && pFx0.qA == 10 && pFx0.bind != ESizeBind.Invalid, "P16: AllocationPct 0 on spot FX sizes at 30%, same as an explicit 30");


		// P6 (Ettienne 2026-12-07): usable pm.book only when a finite positive double
		Check(_PortSize.BookEquity(123456.78) == 123456.78 && double.IsNaN(_PortSize.BookEquity(null)) && double.IsNaN(_PortSize.BookEquity("x")) && double.IsNaN(_PortSize.BookEquity(0.0))
			&& double.IsNaN(_PortSize.BookEquity(-5.0)) && double.IsNaN(_PortSize.BookEquity(double.NaN)) && double.IsNaN(_PortSize.BookEquity(double.PositiveInfinity)) && double.IsNaN(_PortSize.BookEquity(12)), "BookEquity: finite positive double or NaN (fallback)");
		Check(_PortSize.EquityFallbackPortfolio == "portfolio" && _PortSize.AdvDataStreamDefault == 0, "P5/P6 constants: AdvDataStream unset = 0, fallback source name");

		// invalid inputs (stop wrong side = Error + skip, §7.8.1 item 5)
		p = P3(ES, 100000, 1, 5000, 5010, 1.5e6);
		Check(p.bind == ESizeBind.Invalid && p.Skipped && p.invalid.Contains("wrong side"), "long stop above entry -> Invalid");
		p = P3(ES, 100000, -1, 5000, 4990, 1.5e6);
		Check(p.bind == ESizeBind.Invalid && p.invalid.Contains("wrong side"), "short stop below entry -> Invalid");
		p = P3(ES, 100000, 1, 5000, 5000, 1.5e6);
		Check(p.bind == ESizeBind.Invalid, "stop at entry -> Invalid");
		p = P3(ES, 100000, 0, 5000, 4990, 1.5e6);
		Check(p.bind == ESizeBind.Invalid && p.invalid.Contains("side"), "side 0 -> Invalid");
		p = P3(ES, 0, 1, 5000, 4990, 1.5e6);
		Check(p.bind == ESizeBind.Invalid && p.invalid.Contains("equity"), "equity 0 -> Invalid");
		p = P3(new Ins { name = "ZZ", fut = true, bpv = 50, marginLong = -1, marginShort = -1 }, 100000, 1, 5000, 4990, 1.5e6);
		Check(p.bind == ESizeBind.Invalid && p.invalid.Contains("unitCost"), "future with no margin row -> Invalid unitCost (StartCalc fails first)");
		p = _PortSize.Propose(ESizingMode.ThreeCap, 2, 100000, double.NaN, 0.01, 0.2, 1, 50, 49, double.NaN, 1, 50, 1e6);
		Check(p.bind == ESizeBind.Invalid && p.invalid.Contains("AllocationPct"), "unresolved AllocationPct -> Invalid");

		// FixedContracts: q = FixedContracts, no caps and NO risk check (Ettienne 2026-12-07 P9)
		p = _PortSize.Propose(ESizingMode.FixedContracts, 2, 100000, double.NaN, 0.01, 0.2, 1, 5000, 4990, double.NaN, 50, double.NaN, double.NaN);
		Check(Is(p, -1, -1, -1, 2, ESizeBind.Fixed), "Fixed ES 2 contracts, no margin or ADV needed");
		p = _PortSize.Propose(ESizingMode.FixedContracts, 2, 100000, double.NaN, 0.01, 0.2, 1, 5000, 4900, double.NaN, 50, double.NaN, double.NaN);
		Check(Is(p, -1, -1, -1, 2, ESizeBind.Fixed) && !p.Skipped, "Fixed ES 2 x $5000 risk (5% of E): NO risk check, still 2");
		p = _PortSize.Propose(ESizingMode.FixedContracts, 5, 1000, double.NaN, 0.01, 0.2, 1, 5000, 4000, double.NaN, 50, double.NaN, double.NaN);
		Check(p.q == 5 && p.bind == ESizeBind.Fixed, "Fixed ES 5 contracts on $1000 equity: no cap, no risk check, no allocation check");
		p = _PortSize.Propose(ESizingMode.FixedContracts, 0, 100000, double.NaN, 0.01, 0.2, -1, 20000, 20010, double.NaN, 2, double.NaN, double.NaN);
		Check(p.q == 2 && p.bind == ESizeBind.Fixed, "Fixed MNQ: 0 contracts -> default 2");
		p = _PortSize.Propose(ESizingMode.FixedContracts, 3, 50000, double.NaN, 0.01, 0.2, 1, 1.1, 1.0995, 1.098, 125000, double.NaN, double.NaN);
		Check(p.q == 3 && p.bind == ESizeBind.Fixed && p.widened, "Fixed 6E: widened stop wide enough to breach 1% (3 x $250 > $500) is not checked");
		p = _PortSize.Propose(ESizingMode.FixedContracts, 2, 100000, double.NaN, 0.01, 0.2, 1, 5000, 5010, double.NaN, 50, double.NaN, double.NaN);
		Check(p.bind == ESizeBind.Invalid && p.Skipped, "Fixed: a wrong-side stop is still an input error (overview item 5), not a risk check");
		Check(Enum.GetValues(typeof(ESizeBind)).Length == 6 && !Enum.GetNames(typeof(ESizeBind)).Contains("FixedRisk"), "FixedRisk bind removed");

		// validation (§7.8.1 item 5: Warning + default)
		double al = 0, rk = 0.01, mx = 0.2; int fx = 2;
		Check(_PortSize.Validate(ref al, ref rk, ref mx, ref fx) == null, "Validate: defaults valid");
		al = -5; rk = 2; mx = 0; fx = 0;
		string w = _PortSize.Validate(ref al, ref rk, ref mx, ref fx);
		Check(w != null && w.Contains("AllocationPct(-5)") && w.Contains("RiskPct(2)") && w.Contains("MaxAdvPct(0)") && w.Contains("FixedContracts(0)") && al == 0 && rk == 0.01 && mx == 0.2 && fx == 2, "Validate: names each bad input and restores the default");
		al = double.NaN; rk = double.NaN; mx = 1.5; fx = 5;
		w = _PortSize.Validate(ref al, ref rk, ref mx, ref fx);
		Check(w != null && al == 0 && rk == 0.01 && mx == 0.2 && fx == 5, "Validate: NaN / > 1 replaced, valid FixedContracts kept");
		// 0-to-1 rule (Ettienne 2026-12-09): the old percent values are now invalid, the fractions are valid; RiskPct is (0, 1] since 2026-12-13 (default 0.01)
		al = 50; rk = 100; mx = 20; fx = 2;
		w = _PortSize.Validate(ref al, ref rk, ref mx, ref fx);
		Check(w != null && w.Contains("AllocationPct(50)") && w.Contains("RiskPct(100)") && w.Contains("MaxAdvPct(20)") && al == 0 && rk == 0.01 && mx == 0.2, "Validate: the former percent values (50 / 100 / 20) are rejected under the 0-to-1 rule");
		al = 0.5; rk = 0.005; mx = 1; fx = 2;
		Check(_PortSize.Validate(ref al, ref rk, ref mx, ref fx) == null && al == 0.5 && rk == 0.005 && mx == 1, "Validate: 0.5 / 0.005 / 1 valid (RiskPct 0.5% allowed)");
		al = 1; rk = 0.01; mx = 0.2;
		Check(_PortSize.Validate(ref al, ref rk, ref mx, ref fx) == null, "Validate: AllocationPct 1 (= 100%) and RiskPct 0.01 (= 1%) valid");
		al = 1; rk = 1; mx = 1;
		Check(_PortSize.Validate(ref al, ref rk, ref mx, ref fx) == null && rk == 1, "Validate: RiskPct 1 (= 100%, the upper bound) valid");
		al = 1; rk = 1.01; mx = 1;
		w = _PortSize.Validate(ref al, ref rk, ref mx, ref fx);
		Check(w != null && w.Contains("RiskPct(1.01)") && rk == 0.01, "Validate: RiskPct above 1 rejected and restored to 0.01");

		// SIZE lines and skip reasons
		p = P3(ES, 100000, 1, 5000, 4990, 1.5e6);
		string ln = _PortSize.Line("S@ES", 1, p, ESizingMode.ThreeCap, 100000, "chart", 25524.04, 1.5e6, 20);
		Check(ln.StartsWith("SIZE Info: S@ES side(+1) qA(1) qR(2) qV(300000) q(1) bind(Allocation) mode(ThreeCap) E(100000.00 src=chart) unit(25524.04) stop(structural 10) adv(1500000)", StringComparison.Ordinal), "SIZE sized line: " + ln);
		p = P3(CL, 100000, -1, 75, 76, double.NaN);
		ln = _PortSize.Line("S@CL", -1, p, ESizingMode.ThreeCap, 100000, "pm.book", 15000, double.NaN, 7);
		Check(ln.StartsWith("SIZE Info: S@CL skipped side(-1) qA(3) qR(1) qV(0) bind(AdvWarmup)", StringComparison.Ordinal) && !ln.Contains(" q(") && ln.Contains("adv(warmup 7/20)") && ln.Contains("src=pm.book"), "SIZE skip line names ADV warm-up: " + ln);
		Check(_PortSize.SkipReason(ESizeBind.AdvWarmup) == "size 0 (AdvWarmup)" && _PortSize.SkipReason(ESizeBind.Allocation) == "size 0 (Allocation)" && _PortSize.SkipReason(ESizeBind.Risk) == "size 0 (Risk)"
			&& _PortSize.SkipReason(ESizeBind.Adv) == "size 0 (Adv)", "skip reasons name the binding cap (fixed keys for the rate limit)");
		p = P3(ES, 100000, 1, 5000, 5010, 1.5e6);
		ln = _PortSize.Line("S@ES", 1, p, ESizingMode.ThreeCap, 100000, "chart", 26076, 1.5e6, 20);
		Check(ln.Contains("bind(Invalid) invalid(stop(5010) on the wrong side of entry(5000) for side(+1))"), "Invalid line names the reason: " + ln);
		p = P3(MNQ, 100000, 1, 20000, 19950, 1e5, 19900);
		ln = _PortSize.Line("S@MNQ", 1, p, ESizingMode.ThreeCap, 100000, "chart", 4308, 1e5, 20);
		Check(ln.Contains("q(5) bind(Risk)") && ln.Contains("stop(widened 100)"), "widened stop shown: " + ln);
		// D-10 §10 D12: the skipped SIZE line carries the dollar risk per contract (riskDistance x BigPointValue); the sized line does not
		Check(!ln.Contains("risk$/ct"), "D12 sized line has no risk$/ct: " + ln);
		p = P3(MNQ, 100000, 1, 20000, 19950, 1e5, 19900);
		Check(p.riskPerContract == 100 * 2, "D12 riskPerContract = widened distance x BigPointValue (MNQ 100 x 2)");
		p = P3(CL, 100000, -1, 75, 76, double.NaN);
		ln = _PortSize.Line("S@CL", -1, p, ESizingMode.ThreeCap, 100000, "pm.book", 15000, double.NaN, 7);
		Check(ln.EndsWith(" risk$/ct(1000.00)", StringComparison.Ordinal), "D12 skipped line ends with risk$/ct (CL 1 x 1000): " + ln);
		p = P3(ES, 100000, 1, 5000, 5010, 1.5e6);
		ln = _PortSize.Line("S@ES", 1, p, ESizingMode.ThreeCap, 100000, "chart", 26076, 1.5e6, 20);
		Check(double.IsNaN(p.riskPerContract) && ln.EndsWith(" risk$/ct(NA)", StringComparison.Ordinal), "D12 Invalid (no valid stop) line shows risk$/ct(NA): " + ln);
		p = P3(ES, 1000, 1, 5000, 4900, 1.5e6);
		ln = _PortSize.Line("S@ES", 1, p, ESizingMode.ThreeCap, 1000, "chart", 26076, 1.5e6, 20);
		Check(p.Skipped && ln.Contains(" skipped ") && ln.EndsWith(" risk$/ct(5000.00)", StringComparison.Ordinal), "D12 skipped line on a small book names risk$/ct (ES 100 x 50): " + ln);

		// a cap is never exceeded across a sweep (item 3), every instrument
		var all = new[] { ES, NQ, MES, MNQ, NES, NNQ, E6, CL, AAPL, SPY };
		var rng = new Random(159); bool ok = true; int n = 0;
		foreach (var i in all)
			for (int k = 0; k < 400; k++)
			{
				double e = 5000 + rng.NextDouble() * 5e6, entry = i.fut && i.bpv > 1000 ? 0.5 + rng.NextDouble() : 10 + rng.NextDouble() * 20000;
				double d = entry * (0.0005 + rng.NextDouble() * 0.05); int side = k % 2 == 0 ? 1 : -1;
				double adv = k % 5 == 0 ? double.NaN : rng.NextDouble() * 1e6;
				var q = P3(i, e, side, entry, entry - side * d, adv);
				double unit = _PortSize.UnitCost(i.fut, i.stk, i.Margin(side), entry, i.bpv), alloc = i.fut ? 50 : 30;
				bool capsOk = q.q >= 0 && q.q * unit <= alloc / 100 * e + 1e-6 && q.q * d * i.bpv <= 0.01 * e + 1e-6 && (double.IsNaN(adv) ? q.q == 0 : q.q <= 0.2 * adv + 1e-9);
				bool tight = q.qA == _PortSize.Floor(alloc / 100 * e / unit) && q.q == Math.Min(q.qA, Math.Min(q.qR, q.qV));
				if (!capsOk || !tight) { ok = false; Console.WriteLine("  sweep " + i.name + " e " + e + " q " + q.q); }
				n++;
			}
		Check(ok && n == 4000, "sweep: q x unit <= alloc, q x risk <= 1%, q <= 20% ADV, warm-up = 0 (10 instruments x 400)");
	}

	static void Main()
	{
		// config
		Check(new PortMmConfig().Validate() == null, "defaults valid");
		var c0 = PortMmConfig.ForProfile(EPortProfile.ScaledBook);
		Check(c0.sizing == EPortSizing.MinOfProposed && c0.heatCap == 0.04 && c0.clusterCap == 0.02 && c0.dailyLossStop == 0.02 && c0.dailyLossFlatten == 0.03 &&
			c0.ddSteps.Select(s => s.dd).SequenceEqual(new[] { 0.05, 0.10, 0.15 }), "spec defaults (4% heat, 2% cluster, dd 5/10/15, -2%/-3%)");
		var bad = new PortMmConfig { clusterCap = 0.05, dailyLossFlatten = 0.01, minContracts = 0 }.Validate();
		Check(bad != null && bad.Contains("clusterCap") && bad.Contains("dailyLossFlatten") && bad.Contains("minContracts"), "Validate names every bad value");

		// returns ring
		var rr = new _PortReturns(3); var r1 = rr.Append(D0, 0.01);
		Check(rr.Count == 0 && r1.Count == 1, "copy-on-write append");
		var r4 = r1.Append(D0.AddDays(1), 0.02).Append(D0.AddDays(2), 0.03).Append(D0.AddDays(3), 0.04);
		Check(r4.Count == 3 && r4.Day(0) == D0.AddDays(1) && Near(r4.Value(2), 0.04) && r4.Append(D0.AddDays(3), 9) == r4 && r4.Append(D0.AddDays(5), double.NaN) == r4, "capacity, no duplicate/old day, NaN ignored");

		// math
		var rnd = new Random(5); _PortReturns a = new _PortReturns(), b = new _PortReturns(), cneg = new _PortReturns(), shortR = new _PortReturns();
		for (int i = 0; i < 80; i++) { double x = rnd.NextDouble() - 0.5; a = a.Append(D0.AddDays(i), x); b = b.Append(D0.AddDays(i), 2 * x + 0.001); cneg = cneg.Append(D0.AddDays(i), -x); if (i < 30) shortR = shortR.Append(D0.AddDays(i), x); }
		Check(Near(_PortMath.Pearson(a, b, 60, 40), 1, 1e-9) && Near(_PortMath.Pearson(a, cneg, 60, 40), -1, 1e-9) && double.IsNaN(_PortMath.Pearson(a, shortR, 60, 40)), "Pearson on common days, minDays");
		var rho = new double[3, 3]; rho[0, 1] = rho[1, 0] = 0.95; rho[0, 2] = rho[2, 0] = double.NaN; rho[1, 2] = rho[2, 1] = 0.2;
		var cl = _PortMath.Clusters(new[] { "A", "B", "C" }, rho, 0.9);
		Check(cl[0] == cl[1] && cl[2] != cl[0], "union-find merge by rho");
		Check(_PortMath.Clusters(new[] { "EQ", "X", "EQ" }, null, 0.9)[0] == _PortMath.Clusters(new[] { "EQ", "X", "EQ" }, null, 0.9)[2], "same seed always merges");
		var z = new double[2, 2]; Check(Near(_PortMath.Idm(new[] { 0, 1 }, z, new[] { 0, 1 }, 2.5), Math.Sqrt(2)) && Near(_PortMath.Idm(new[] { 0, 1 }, new double[,] { { 1, double.NaN }, { double.NaN, 1 } }, new[] { 0, 0 }, 2.5), 1), "IDM equal weights");
		Check(_PortMath.DdStage(c0.ddSteps, 0.049) == 0 && _PortMath.DdStage(c0.ddSteps, 0.05) == 1 && _PortMath.DdStage(c0.ddSteps, 0.12) == 2 && _PortMath.DdStage(c0.ddSteps, 0.2) == 3, "dd stages");
		var crp = PortMmConfig.ForProfile(EPortProfile.ScaledBook); crp.sizing = EPortSizing.RiskParity;   // explicit RiskParity: c0 now defaults to MinOfProposed
		Check(_PortMath.Size(crp, 1, 100000, 500, 2, double.NaN, 1, 1) == 1 && _PortMath.Size(crp, 1, 1000000, 500, 2, double.NaN, 1, 1) == 10, "risk parity floor(mult x 0.5% x book / R$)");
		var cv = PortMmConfig.ForProfile(EPortProfile.ScaledBook); cv.sizing = EPortSizing.VolTarget; 
		Check(_PortMath.Size(cv, 1, 1000000, 500, 2, 1000, 2, 1.4) == (int)Math.Floor(0.1 / Math.Sqrt(252) * 1000000 * 1.4 / 2000), "vol target size");
		Check(_PortMath.Size(new PortMmConfig { sizing = EPortSizing.CodeSize }, 1, 1, 1, 1, 1, 1, 1) == -1, "code size = -1");

		// deny-all, explicit EntryContracts, non-publisher denied
		var mm = MM(); var views = new List<PortStratView> { V(0), new PortStratView { index = 1, publishes = false }, V(2, EPortState.Flat) };
		var d = mm.Decide(D0, 1000000, true, views);
		Check(d[0].allowEntries && d[0].allowLong && !d[0].allowShort && d[0].entryContracts == 10, "armed long allowed with RiskParity size");
		Check(!d[1].allowEntries && d[1].entryContracts == -1 && !d[2].allowEntries && d[2].entryContracts == -1, "others denied, EntryContracts still explicit (-1)");
		Check(d.All(x => !x.forceClose && !x.pause), "no kills on a normal calc");

		// heat cap: 4% of 1M = 40000; open risk 35000 -> room 5000 -> 10 x 500 ok; next gets 0
		mm = MM(); views = new List<PortStratView> { V(0, EPortState.Long, 1, 500, 2, "", 1, 0, 35000), V(1), V(2) };
		d = mm.Decide(D0, 1000000, true, views);
		Check(d[1].allowEntries && d[1].entryContracts == 10 && !d[2].allowEntries && d[2].reason == "heat cap", $"heat cap reduces/denies ({d[1].entryContracts}, {d[2].reason})");
		// cluster cap 2% = 20000: two strategies in EQIDX, first takes 5000, second limited to 15000/500 = 30 -> but size 10 ok; third ...
		mm = MM(c => { c.riskPerTrade = 0.0075; c.clusterCap = 0.01; }); views = new List<PortStratView> { V(0, cl: "EQ"), V(1, cl: "EQ"), V(2, cl: "EN") };
		d = mm.Decide(D0, 1000000, true, views);
		Check(d[0].entryContracts == 15 && !d[1].allowEntries && d[1].reason == "cluster cap" && d[2].entryContracts == 15, $"cluster cap 2% shared by the seed cluster: no room for 30 -> skipped, never cut ({d[0].entryContracts},{d[1].entryContracts},{d[2].entryContracts})");
		// maxPositions
		mm = MM(c => c.maxPositions = 1); d = mm.Decide(D0, 1000000, true, new List<PortStratView> { V(0), V(1) });
		Check(d[0].allowEntries && !d[1].allowEntries && d[1].reason == "maxPositions", "maxPositions");
		// score order
		mm = MM(c => c.maxPositions = 1); var vs = new List<PortStratView> { V(0), V(1) }; vs[1].score = 2;
		d = mm.Decide(D0, 1000000, true, vs);
		Check(!d[0].allowEntries && d[1].allowEntries, "higher pm.score first");
		// short side, stale, currency, missing R$
		mm = MM(); vs = new List<PortStratView> { V(0, side: -1), V(1), V(2), V(3, r: double.NaN) }; vs[1].stale = true; vs[2].currencyOk = false;
		d = mm.Decide(D0, 1000000, true, vs);
		Check(d[0].allowShort && !d[0].allowLong && !d[1].allowEntries && d[1].reason == "stale" && !d[2].allowEntries && !d[3].allowEntries, "short, stale, currency, no R$");
		Check(!MM().Decide(D0, 1000000, false, new List<PortStratView> { V(0) })[0].allowEntries, "portfolio currency not USD -> deny");
		// CodeSize
		mm = MM(c => c.sizing = EPortSizing.CodeSize); d = mm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, qty: 3) });
		Check(d[0].allowEntries && d[0].entryContracts == -1, "CodeSize allows with EntryContracts -1");
		mm = MM(c => c.sizing = EPortSizing.CodeSize); d = mm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Long, 1, 500, 1, "", 1, 0, 39000), V(1, qty: 3) });
		Check(!d[1].allowEntries && d[1].reason == "heat cap", "CodeSize still heat-capped on qtyCode x R$");

		// drawdown throttle with hysteresis
		var j = new List<string>(); mm = MM(c => { c.dailyLossStop = 0.5; c.dailyLossFlatten = 0.6; }, j);
		Func<double, DateTime, PortDecision> step = (pnl, day) => mm.Decide(day, 1000000, true, new List<PortStratView> { V(0, pnl: pnl) })[0];
		step(0, D0); step(100000, D0.AddDays(1));                       // peak 1.1M
		var x1 = step(100000 - 66000, D0.AddDays(2));                     // dd 6% -> 0.5
		Check(Near(mm.Mult, 0.5) && x1.entryContracts == (int)Math.Floor(0.5 * 0.005 * 1034000 / 500), $"dd 6% -> mult 0.5 ({x1.entryContracts})");
		step(100000 - 140000, D0.AddDays(3));                            // dd 12.7% -> 0.25
		Check(Near(mm.Mult, 0.25), "dd 12.7% -> 0.25");
		step(100000 - 180000, D0.AddDays(4));                            // dd 16.4% -> 0 entries off
		var x0 = step(100000 - 180000, D0.AddDays(5));
		Check(Near(mm.Mult, 0) && !x0.allowEntries && x0.reason == "dd throttle", "dd >= 15% -> entries off");
		step(100000 - 140000, D0.AddDays(6));                            // dd 12.7%: implied 2, needs dd < 7.5% or new 20d high
		Check(mm.DdStageNow == 3, "hysteresis: no recovery at dd 12.7%");
		step(100000 - 80000, D0.AddDays(7));                             // dd 7.3% < 7.5% -> implied stage 1
		Check(mm.DdStageNow == 1 && Near(mm.Mult, 0.5), "recover when dd < half the step");
		Check(j.Any(s => s.Contains("drawdown recovered")), "journaled");

		// daily stop and flatten
		j = new List<string>(); mm = MM(null, j);
		mm.Decide(D0, 1000000, true, new List<PortStratView> { V(0), V(1, EPortState.Long, 1, 500, 1, "", 2) });
		d = mm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, pnl: -21000), V(1, EPortState.Long, 1, 500, 1, "", 2) });
		Check(!d[0].allowEntries && d[0].reason == "daily stop" && !d[1].forceClose && mm.DayStopped, "-2.1% -> deny entries, no flatten");
		d = mm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, pnl: -31000), V(1, EPortState.Long, 1, 500, 1, "", 2) });
		Check(d[1].forceClose && !d[0].forceClose && j.Any(s => s.Contains("flatten")), "-3.1% -> ForceClosePosition on open positions");
		d = mm.Decide(D0.AddDays(1), 1000000, true, new List<PortStratView> { V(0, pnl: -31000), V(1, EPortState.Flat, pos: 0, pnl: 0) });
		Check(d[0].allowEntries && !mm.DayStopped, "new session resets the daily stop");

		// kill switch: -8R over trades -> flatten while in position, pause once flat, never again allowed
		j = new List<string>(); mm = MM(c => c.stratKillR = -2, j);
		Func<int, double, PortDecision> ks = (pos, pnl) => mm.Decide(D0, 10000000, true, new List<PortStratView> { V(0, pos != 0 ? EPortState.Long : EPortState.Armed, 1, 500, 1, "", pos, pnl) })[0];
		ks(0, 0); ks(1, 0); ks(0, -600);   // -1.2R
		ks(1, -600); var k1 = ks(0, -1200); // second trade -1.2R => -2.4R -> killed, flat -> pause
		Check(k1.pause && !k1.allowEntries && j.Any(s => s.Contains("PORT kill")), "cumulative R kill -> pause when flat");
		var k2 = mm.Decide(D0, 10000000, true, new List<PortStratView> { V(0, EPortState.Long, 1, 500, 1, "", 1, -1200) })[0];
		Check(k2.forceClose && !k2.pause, "killed strategy with a position: ForceClosePosition first, no pause");
		var h = mm.Decide(D0, 10000000, true, new List<PortStratView> { V(0), V(1, EPortState.Halted, pos: 2) });
		Check(h[1].forceClose && !h[1].pause, "own Halted state -> flatten");

		// clusters from returns: two seeds with rho ~1 merge -> share the 2% budget
		mm = MM(c => { c.riskPerTrade = 0.0075; c.clusterCap = 0.01; });
		var s0 = V(0, cl: "A"); var s1 = V(1, cl: "B"); s0.uRet = a; s1.uRet = b;
		d = mm.Decide(D0.AddDays(100), 1000000, true, new List<PortStratView> { s0, s1 });
		Check(d[0].entryContracts == 15 && !d[1].allowEntries && d[1].reason == "cluster cap", $"rho >= 0.9 merges clusters ({d[0].entryContracts},{d[1].entryContracts})");
		Check(mm.Rho != null && Near(mm.Rho[0, 1], 1, 1e-9), "rho matrix published");

		// exits are never part of a decision: PortDecision has no exit flags; forceClose only from kill/flatten
		Check(typeof(PortDecision).GetFields().All(f => !f.Name.ToLower().Contains("exit")), "no exit gating in decisions");

		// ---- JSON config (PortMmConfigLoader) ----
		{
			var def = PortMmConfig.ForProfile(EPortProfile.ScaledBook);
			var w = new List<string>();
			var pc = PortMmConfigLoader.Parse("{ \"heatCap\": 0.03, \"Sizing\": \"codesize\", \"_note\": \"x\" }", def, w);
			Check(pc != def && Near(pc.heatCap, 0.03) && pc.sizing == EPortSizing.CodeSize && Near(pc.clusterCap, 0.02) && w.Count == 0, "partial JSON overrides only present fields (case-insensitive, _comments ok)");
			Check(Near(def.heatCap, 0.04) && def.sizing == EPortSizing.MinOfProposed, "defaults object not mutated");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"heatCap\": 0.03, \"bogus\": 1 }", def, w);
			Check(Near(pc.heatCap, 0.03) && w.Count == 1 && w[0].Contains("unknown field 'bogus'"), "unknown field -> warning");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"heatCap\": -1, \"maxPositions\": 2.5, \"sizing\": \"Kelly\", \"riskPerTrade\": \"x\", \"riskPertrade2\": 0 }", def, w);
			Check(Near(pc.heatCap, 0.04) && pc.maxPositions == 6 && pc.sizing == EPortSizing.MinOfProposed && w.Count(x => x.Contains("bad value")) == 4, "bad values -> warning, field keeps default");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"ddSteps\": [ {\"dd\":0.1,\"mult\":0.5}, {\"dd\":0.05,\"mult\":0.25} ] }", def, w);
			Check(pc.ddSteps.Length == 3 && Near(pc.ddSteps[0].dd, 0.05) && w.Count == 1 && w[0].Contains("ddSteps"), "ddSteps must ascend");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"ddSteps\": [ {\"dd\":0.04,\"mult\":0.6}, {\"dd\":0.2,\"mult\":0} ] }", def, w);
			Check(pc.ddSteps.Length == 2 && Near(pc.ddSteps[1].dd, 0.2) && w.Count == 0, "valid ddSteps replace the default list");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"dailyLossStop\": 0.04, \"dailyLossFlatten\": 0.03 }", def, w);
			Check(pc == def && w.Count == 1 && w[0].Contains("rejected"), "daily stop must be < flatten: whole file rejected -> defaults");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"clusterCap\": 0.05 }", def, w);
			Check(pc == def && w[0].Contains("rejected"), "clusterCap > heatCap rejected");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ not json", def, w);
			Check(pc == def && w.Count == 1 && w[0].Contains("not valid JSON"), "malformed JSON -> defaults");
			w.Clear(); pc = PortMmConfigLoader.Parse("[1,2]", def, w);
			Check(pc == def && w[0].Contains("not a JSON object"), "non-object -> defaults");
			w.Clear(); pc = PortMmConfigLoader.Parse("{ \"stratKillR\": 3, \"rhoWin\": 2 }", def, w);
			Check(Near(pc.stratKillR, -8) && pc.rhoWin == 60 && w.Count == 2, "kill R must be negative, windows >= 3");
			var info = new List<string>(); w.Clear();
			Check(PortMmConfigLoader.LoadFile(null, def, w, info) == def && PortMmConfigLoader.LoadFile("", def, w, info) == def && w.Count == 0 && info.Count == 0, "no path -> defaults silently");
			Check(PortMmConfigLoader.LoadFile("/nonexistent/x.json", def, w, info) == def && w.Count == 1 && w[0].Contains("not found"), "missing file -> warning + defaults");
			string tmp = System.IO.Path.GetTempFileName(); System.IO.File.WriteAllText(tmp, "{ \"maxPositions\": 3 }"); w.Clear();
			pc = PortMmConfigLoader.LoadFile(tmp, def, w, info);
			Check(pc.maxPositions == 3 && w.Count == 0 && info.Count == 1 && info[0].Contains("maxPositions(3)"), "file load logs the effective config at Info");
			System.IO.File.Delete(tmp);
			string sample = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../samples/PortMmConfig.example.json");
			var st = new PortMmConfig(); w.Clear(); info.Clear(); pc = PortMmConfigLoader.LoadFile(sample, def, w, info);
			Check(w.Count == 0 && info.Count == 1 && pc.ToString() == st.ToString() && Near(pc.idmCap, st.idmCap) && pc.rhoMinDays == st.rhoMinDays && pc.ddRecoverHighDays == st.ddRecoverHighDays && Near(pc.bookVolTarget, st.bookVolTarget),
				$"samples/PortMmConfig.example.json (profile Starter) parses cleanly onto a ScaledBook base and equals the Starter defaults ({string.Join(" | ", w)})");
			var cp = def.Copy(); cp.ddSteps[0].dd = 0.07; Check(Near(def.ddSteps[0].dd, 0.05), "Copy is deep");
		}

		// T-P19 (rev 2 §3): portfolioArm always writes pm.R$w (NaN when not widened), pm.riskNew = Rw x qtyCode, pm.R$ stays structural.
		{
			var pd = new Dictionary<string, object>(); Action<string, object> set = (k, v) => pd[k] = v;
			_PortArm.Init(set);
			Check(pd.ContainsKey(_PortKeys.RDollarW) && double.IsNaN((double)pd[_PortKeys.RDollarW]), "T-P19 startPortfolio initialises pm.R$w = NaN");
			Check(_PortKeys.RDollarW == "pm.R$w" && _PortKeys.Version == 1, "T-P19 key name pm.R$w, pm.ver stays 1");
			double bpv = 50, entry = 5000, stop = 4998, wide = 4996.5;   // ES: 8-tick structural, 14-tick floor
			double rd = Math.Abs(entry - stop) * bpv, rdw = _PortArm.RDollarW(entry, stop, wide, bpv);
			Check(Near(rd, 100) && Near(rdw, 175), "T-P19 R$w = |entry - widened| x BPV");
			_PortArm.Write(set, rd, rdw, 5);
			Check(Near((double)pd[_PortKeys.RDollar], 100) && Near((double)pd[_PortKeys.RDollarW], 175) && (int)pd[_PortKeys.QtyCode] == 5 && Near((double)pd[_PortKeys.RiskNew], 875),
				"T-P19 widened arm: R$ structural, R$w widened, riskNew = R$w x qty");
			_PortArm.Write(set, rd, _PortArm.RDollarW(entry, stop, double.NaN, bpv), 5);
			Check(double.IsNaN((double)pd[_PortKeys.RDollarW]) && Near((double)pd[_PortKeys.RiskNew], 500), "T-P19 later arm without widenedStop overwrites pm.R$w with NaN (no stale key), riskNew = R$ x qty");
			Check(double.IsNaN(_PortArm.RDollarW(entry, stop, 4999, bpv)), "T-P19 widened stop closer than structural -> NaN");
			Check(double.IsNaN(_PortArm.RDollarW(entry, stop, double.PositiveInfinity, bpv)), "T-P19 infinite widened stop -> NaN");
			Check(Near(_PortArm.RDollarW(entry, stop, stop, bpv), 100), "T-P19 widened == structural -> R$w = R$");
			Check(Near(_PortArm.RDollarW(5000, 5002, 5003.5, bpv), 175), "T-P19 short side");
			Check(Near(_PortArm.RiskNew(100, double.NaN, -1), 0), "T-P19 riskNew never negative");
		}
		// T-P21 (rev 2 §5.1 step 5): sizeForRisk sizes on the structural stop; skips (returns 0, never a smaller qty) only when it will not arm
		// and finalQty x widened R$ > 1% of equity; exactly 1% is allowed.
		{
			double bpv = 50, eq = 100000, budget = eq * _PortArm.TradeBudgetFraction, entry = 5000;
			Func<double, int> qty = r => (int)Math.Floor(0.005 * eq / r);   // CS-4 0.5% on the structural stop
			int q8 = qty(100);   // 8 ticks
			Check(q8 == 5 && !_PortArm.SkipForBudget(false, q8, entry, 4998, 4996.5, bpv, budget), "T-P21 8-tick structural, 14-tick floor: 5 x 175 = 875 <= 1000, trade");
			int q4 = qty(50);    // 4 ticks
			Check(q4 == 10 && _PortArm.SkipForBudget(false, q4, entry, 4999, 4996.5, bpv, budget), "T-P21 4-tick structural: 10 x 175 = 1750 > 1000, skip");
			Check(!_PortArm.SkipForBudget(false, 3, entry, 4999, 4996.5, bpv, budget), "T-P21 finalQty after maxQty(3): 525 <= 1000, trade");
			Check(!_PortArm.SkipForBudget(false, 5, entry, 4998, 4996, bpv, budget), "T-P21 exactly 1% (5 x 200 = 1000) is allowed");
			Check(_PortArm.SkipForBudget(false, 5, entry, 4998, 4995.75, bpv, budget), "T-P21 just over 1% skips");
			Check(!_PortArm.SkipForBudget(true, q4, entry, 4999, 4996.5, bpv, budget), "T-P21 portfolio Data1 (arms): no skip, MM decides");
			Check(!_PortArm.SkipForBudget(false, q4, entry, 4999, double.NaN, bpv, budget), "T-P21 no widenedStop: no skip");
			Check(!_PortArm.SkipForBudget(false, q4, entry, 4999, 4999.5, bpv, budget), "T-P21 widened closer than structural: ignored");
			Check(_PortArm.SkipForBudget(false, q4, 5000, 5001, 5003.5, bpv, budget), "T-P21 short side skips");
			Check(!_PortArm.SkipForBudget(false, 0, entry, 4999, 4996.5, bpv, budget), "T-P21 qty 0: nothing to skip");
			bool warned = false;
			Check(!_PortArm.WarnCloserOnce(ref warned, entry, 4998, double.NaN) && !_PortArm.WarnCloserOnce(ref warned, entry, 4998, 4996.5) && !_PortArm.WarnCloserOnce(ref warned, entry, 4998, 4998) && !warned,
				"T-P21 no warning for NaN, wider or equal widened stop");
			Check(_PortArm.WarnCloserOnce(ref warned, entry, 4998, 4999) && warned, "T-P21 closer widened stop warns the first time");
			Check(!_PortArm.WarnCloserOnce(ref warned, entry, 4998, 4999) && !_PortArm.WarnCloserOnce(ref warned, 5000, 5002, 5001), "T-P21 closer widened stop warns only once per instance");
			Check(_PortArm.WidenedCloser(5000, 5002, 5001) && double.IsNaN(_PortArm.RDollarW(5000, 5002, 5001, bpv)) && !_PortArm.SkipForBudget(false, 100, 5000, 5002, 5001, bpv, budget),
				"T-P21 closer widened stop: structural used (R$w NaN, no skip even at a large qty)");
		}

		// T-P23 (rev 2.7, PR-E; Ettienne 2026-11-01): roundLots never overrides the maxQty / notional caps; on a conflict the capped qty
		// is kept and a Warning names roundLots, the cap that won, both quantities and the symbol. Without a binding cap rounding is unchanged.
		{
			int rounded; bool conflict;
			Check(_PortLots.Floor(99) == 99 && _PortLots.Floor(100) == 100 && _PortLots.Floor(250) == 200 && _PortLots.Floor(1) == 1 && _PortLots.Floor(0) == 0,
				"T-P23 Floor: odd lot below 100 kept, else floor to 100s, never 0 for qty > 0");
			Check(_PortLots.CapWon(300, 300, 300) == null && _PortLots.CapWon(300, 250, 250) == _PortLots.CapMaxQty && _PortLots.CapWon(300, 250, 180) == _PortLots.CapNotional
				&& _PortLots.CapWon(300, 300, 180) == _PortLots.CapNotional && _PortLots.CapWon(300, 250, 260) == _PortLots.CapMaxQty, "T-P23 CapWon: none / maxQty / notional (notional wins when it lowers the maxQty result)");
			Check(_PortLots.Apply(250, true, _PortLots.CapMaxQty, out rounded, out conflict) == 250 && rounded == 200 && conflict, "T-P23 maxQty 250 + roundLots: 250 kept (not 200), conflict");
			Check(_PortLots.Apply(333, true, _PortLots.CapNotional, out rounded, out conflict) == 333 && rounded == 300 && conflict, "T-P23 notional cap 333 + roundLots: 333 kept (not 300), conflict");
			Check(_PortLots.Apply(300, true, _PortLots.CapMaxQty, out rounded, out conflict) == 300 && rounded == 300 && !conflict, "T-P23 capped qty already a round lot: no conflict, no warning");
			Check(_PortLots.Apply(80, true, _PortLots.CapNotional, out rounded, out conflict) == 80 && !conflict, "T-P23 capped odd lot < 100: kept, no conflict");
			Check(_PortLots.Apply(250, true, null, out rounded, out conflict) == 200 && rounded == 200 && !conflict, "T-P23 no binding cap: roundLots floors as before (250 -> 200), no warning");
			Check(_PortLots.Apply(250, false, _PortLots.CapMaxQty, out rounded, out conflict) == 250 && !conflict && _PortLots.Apply(250, false, null, out rounded, out conflict) == 250 && !conflict,
				"T-P23 roundLots off: qty unchanged, never a conflict");
			int[] riskQtys = { 1, 99, 100, 101, 199, 250, 999, 1000, 12345 }; bool neverAbove = true, neverBelowCap = true;
			foreach (int rq in riskQtys) foreach (int mq in new[] { 0, 50, 150, 250, 1000 }) foreach (int nc in new[] { -1, 120, 333 })
			{
				int afterMax = mq > 0 && rq > mq ? mq : rq, afterNot = nc >= 0 ? Math.Min(afterMax, nc) : afterMax;
				if (afterNot <= 0) continue;
				string cw = _PortLots.CapWon(rq, afterMax, afterNot);
				int f = _PortLots.Apply(afterNot, true, cw, out rounded, out conflict);
				if (f > afterNot) neverAbove = false;
				if (cw != null && f != afterNot) neverBelowCap = false;
			}
			Check(neverAbove && neverBelowCap, "T-P23 sweep: final qty never above the capped qty, and equals it whenever a cap bound");
			Check(_PortLots.ConflictWarning("@ES", _PortLots.CapMaxQty, 250, 200) == "sizeForRisk - roundLots ignored on @ES: maxQty qty(250) kept, roundLots would give qty(200)"
				&& _PortLots.ConflictWarning("MSFT", _PortLots.CapNotional, 333, 300) == "sizeForRisk - roundLots ignored on MSFT: notional cap qty(333) kept, roundLots would give qty(300)",
				"T-P23 warning text names roundLots, the cap, both quantities and the symbol");
			// T-P27 (PR-E, Analyst review): the conflict Warning is traced once per instance per (cap, capped, rounded); Apply never gives 0
			var seen = new HashSet<string>();
			Check(_PortLots.FirstConflict(seen, _PortLots.CapMaxQty, 250, 200) && !_PortLots.FirstConflict(seen, _PortLots.CapMaxQty, 250, 200)
				&& _PortLots.FirstConflict(seen, _PortLots.CapNotional, 250, 200) && _PortLots.FirstConflict(seen, _PortLots.CapMaxQty, 260, 200)
				&& _PortLots.FirstConflict(seen, _PortLots.CapMaxQty, 250, 100) && !_PortLots.FirstConflict(seen, _PortLots.CapNotional, 250, 200)
				&& _PortLots.FirstConflict(new HashSet<string>(), _PortLots.CapMaxQty, 250, 200) && !_PortLots.FirstConflict(null, _PortLots.CapMaxQty, 1, 0),
				"T-P27 dedupe: first (cap, capped, rounded) logs, a repeat does not; another cap / qty logs; a new instance (set) logs again");
			bool neverZero = true;
			foreach (int q0 in Enumerable.Range(1, 1000))
				foreach (string cw in new[] { null, _PortLots.CapMaxQty, _PortLots.CapNotional })
					foreach (bool rl in new[] { false, true })
						if (_PortLots.Apply(q0, rl, cw, out rounded, out conflict) <= 0) neverZero = false;
			Check(neverZero, "T-P27 Apply never returns 0 for qty > 0 (the removed '0 after round lots' trace was unreachable)");
		}

		// T-P24 (rev 2.7, PR-E; Ettienne 2026-11-01): portfolioArm makes the widened stop active, so pm.riskOpen is the widened risk right after the fill.
		{
			double bpv = 50;
			Check(Near(_PortArm.ActiveStop(5000, 4998, 4996.5, bpv), 4996.5), "T-P24 long: valid widened stop is the active stop");
			Check(Near(_PortArm.ActiveStop(5000, 5002, 5003.5, bpv), 5003.5), "T-P24 short: valid widened stop is the active stop");
			Check(Near(_PortArm.ActiveStop(5000, 4998, double.NaN, bpv), 4998) && Near(_PortArm.ActiveStop(5000, 4998, 4999, bpv), 4998) && Near(_PortArm.ActiveStop(5000, 4998, double.NegativeInfinity, bpv), 4998),
				"T-P24 no / closer / infinite widened stop: structural stop stays active");
			Check(Near(_PortArm.ActiveStop(5000, 4998, 4998, bpv), 4998), "T-P24 widened == structural: same stop");
			double fillLong = _PortArm.RiskOpen(5, 5000, 5000, _PortArm.ActiveStop(5000, 4998, 4996.5, bpv), bpv);
			Check(Near(fillLong, 5 * 175), $"T-P24 long fill at entry: riskOpen = 5 x 175 (widened), not 5 x 100 ({fillLong})");
			double fillShort = _PortArm.RiskOpen(-5, 5000, 5000, _PortArm.ActiveStop(5000, 5002, 5003.5, bpv), bpv);
			Check(Near(fillShort, 5 * 175), $"T-P24 short fill at entry: riskOpen = 5 x 175 ({fillShort})");
			Check(Near(_PortArm.RiskOpen(5, 5000, 5000, _PortArm.ActiveStop(5000, 4998, double.NaN, bpv), bpv), 500), "T-P24 no widened stop: riskOpen on the structural stop (unchanged)");
			Check(_PortArm.RiskOpen(0, 5000, 5000, 4996.5, bpv) == 0 && _PortArm.RiskOpen(5, 5000, 5000, double.NaN, bpv) == 0 && _PortArm.RiskOpen(5, 5000, 5010, 5001, bpv) == 0
				&& _PortArm.RiskOpen(5, 5000, 4990, 4996.5, bpv) == 0 && _PortArm.RiskOpen(5, 5000, 5000, 4996.5, 0) == 0, "T-P24 riskOpen 0: flat, no stop, stop beyond breakeven, price through the stop, bad BPV");
			Check(Near(_PortArm.RiskOpen(5, 5000, 5000, 5000 - 3.5, bpv), _PortArm.RiskNew(100, _PortArm.RDollarW(5000, 4998, 4996.5, bpv), 5)), "T-P24 riskOpen at the fill = pm.riskNew armed (R$w x qtyCode)");
		}

		// Total open-risk cap (spec §5.4 item 0, TotalRiskCapPct [Input]) and the Info-level skip journal (spec §5.6).
		{
			string w;
			Check(Near(_PortRiskCap.Fraction(0.1, out w), 0.10) && w == null && Near(_PortRiskCap.DefaultPct, 0.1), "cap: 0.1 (10%) -> 0.10, no warning; default 0.1");
			Check(Near(_PortRiskCap.Fraction(1, out w), 1.0) && w == null, "cap: 1 (100%) allowed");
			Check(Near(_PortRiskCap.Fraction(0, out w), 0.10) && w != null && Near(_PortRiskCap.Fraction(-5, out w), 0.10) && w != null && Near(_PortRiskCap.Fraction(double.NaN, out w), 0.10) && w != null,
				"cap: <= 0 / NaN rejected -> default 10% with a warning");
			Check(Near(_PortRiskCap.Fraction(1.5, out w), 1.0) && w != null && w.Contains("clamped") && _PortRiskCap.Fraction(10, out w) == 1.0 && w != null, "cap: > 1 (including the former percent 10) clamped to 100% with a warning");
			Check(Near(new PortMmConfig().totalRiskCap, 0.10) && new PortMmConfig { totalRiskCap = 0 }.Validate() != null && new PortMmConfig { totalRiskCap = 1.5 }.Validate() != null, "cap: default 0.10, Validate range (0, 1]");
			Check(Near(_PortRiskCap.Rw(500, double.NaN), 500) && Near(_PortRiskCap.Rw(500, 400), 500) && Near(_PortRiskCap.Rw(500, 700), 700), "cap: Rw = R$w when finite and >= R$, else R$");
			Check(!_PortRiskCap.Breaks(15000, 5000, 20000) && _PortRiskCap.Breaks(15000, 5000.01, 20000) && _PortRiskCap.Breaks(0, double.NaN, 20000), "cap: exactly at the cap allowed, over or unknown breaks");

			var tj = new List<string>();
			var tmm = MM(c => c.totalRiskCap = 0.02, tj);   // $20k on a $1M book; heat 4% = $40k
			var open0 = V(0, EPortState.Flat, pos: 1, riskOpen: 15000);
			var c1 = V(1, r: 500); c1.rDollarW = 1000;   // RiskParity q = 10, widened 10 x 1000 = $10k
			var td = tmm.Decide(D0, 1000000, true, new List<PortStratView> { open0, c1 });
			Check(!td[1].allowEntries && td[1].reason == "total risk cap", "cap: widened risk over the cap -> skipped (not cut)");
			Check(tj.Exists(x => x == "PORT Info: skip S1#1 total risk cap: risk $10000.00 total $15000.00 cap $20000.00"), "cap: skip journaled at Info with total $, new risk $ and cap $ (" + string.Join(" | ", tj) + ")");
			int nLog = tj.Count; tmm.Decide(D0, 1000000, true, new List<PortStratView> { open0, c1 });
			Check(tj.Count == nLog, "cap: the same pending skip is journaled once, not every bar");
			c1.rDollarW = double.NaN;
			td = MM(c => c.totalRiskCap = 0.02).Decide(D0, 1000000, true, new List<PortStratView> { open0, c1 });
			Check(td[1].allowEntries && td[1].entryContracts == 10, "cap: structural risk 10 x 500 = $5k reaches exactly $20k -> allowed, full size");
			var mm2 = MM(c => c.totalRiskCap = 0.02);
			var c2 = V(2, r: 500); c2.rDollarW = 600; var c3 = V(3, r: 500); c3.rDollarW = 600;
			td = mm2.Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Flat, pos: 1, riskOpen: 9000), c2, c3 });
			Check(td[1].allowEntries && !td[2].allowEntries && td[2].reason == "total risk cap" && Near(mm2.TotalRisk, 15000), "cap: entries accepted in the same step count toward the total");
			td = MM(c => c.heatCap = 0.04).Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Flat, pos: 1, riskOpen: 39800), V(1) });
			Check(!td[1].allowEntries && td[1].reason == "heat cap", "cap: heat (4%) tighter than the 10% total cap binds");
			td = MM(c => c.sizing = EPortSizing.CodeSize).Decide(D0, 1000000, true, new List<PortStratView> { V(0, r: double.NaN) });
			Check(!td[0].allowEntries && td[0].reason == "no R$", "CodeSize with unknown R$ is skipped as no R$");
			{   // review #67: size never cut to heat/cluster room; pre-candidate rejections at Info; dedupe re-logs on change/clear
				var lj = new List<string>(); var lm = MM(c => { c.riskPerTrade = 0.0075; c.heatCap = 0.04; }); lm.journal = x => lj.Add(x);
				var lv = new List<PortStratView> { V(0, EPortState.Flat, pos: 1, riskOpen: 35000), V(1) };   // wants 15 x 500 = 7500, room 5000
				var ld = lm.Decide(D0, 1000000, true, lv);
				Check(!ld[1].allowEntries && ld[1].entryContracts == -1 && ld[1].reason == "heat cap", "room 5000 < risk 7500 -> skipped, not trimmed to 10");
				Check(lj.Any(x => x.StartsWith("PORT Info: skip") && x.Contains("heat cap") && x.Contains("risk $7500.00") && x.Contains("room $5000.00")), "room skip journaled at Info with risk $ and room $");
				lj.Clear(); var sv = V(1); sv.stale = true;
				lm.Decide(D0, 1000000, true, new List<PortStratView> { sv });
				Check(lj.Count == 1 && lj[0].StartsWith("PORT Info: skip") && lj[0].Contains(" stale:") && lj[0].Contains("risk $") && lj[0].Contains("cap $"), "stale rejection journaled at Info");
				lm.Decide(D0, 1000000, true, new List<PortStratView> { sv });
				Check(lj.Count == 1, "same reason pending -> not re-journaled");
				var nv = V(1, r: double.NaN); lm.Decide(D0, 1000000, true, new List<PortStratView> { nv });
				Check(lj.Count == 2 && lj[1].Contains(" no R$:"), "reason change -> re-journaled (no R$ at Info)");
				lm.Decide(D0, 1000000, true, new List<PortStratView> { V(1) });   // clears (allowed)
				lm.Decide(D0, 1000000, true, new List<PortStratView> { nv });
				Check(lj.Count == 3, "after the skip clears, the same reason is journaled again");
				lj.Clear(); var ucv = V(1); ucv.currencyOk = false; lm.Decide(D0, 1000000, true, new List<PortStratView> { ucv });
				Check(lj.Count == 1 && lj[0].Contains("currency not USD"), "currency rejection journaled at Info");
				lj.Clear(); var pv = V(1); pv.paused = true; lm.Decide(D0, 1000000, true, new List<PortStratView> { pv });
				Check(lj.Count == 1 && lj[0].Contains("paused/killed"), "paused rejection journaled at Info");
				lj.Clear(); lm.Decide(D0, 1000000, true, new List<PortStratView> { V(1, EPortState.Long, pos: 1), V(2, EPortState.Flat) });
				Check(lj.Count(x => !x.Contains("no pm.day")) == 0, "in position / not Armed are not entry attempts -> silent");
				lj.Clear(); lm.Decide(D0, 1000000, true, new List<PortStratView> { nv }); var cd = MM(c => c.sizing = EPortSizing.CodeSize); var cj = new List<string>(); cd.journal = x => cj.Add(x);
				cd.Decide(D0, 1000000, true, new List<PortStratView> { V(0, r: double.NaN) });
				cj.RemoveAll(x => x.StartsWith("PORT advisory")); Check(cj.Count == 1 && cj[0].StartsWith("PORT Info: skip") && cj[0].Contains(" no R$:"), "CodeSize no R$ journaled at Info");
			}

			// every skip touched logs at Info (Ettienne's rule)
			Func<List<string>, string, bool> info = (lj, reason) => lj.Exists(x => x.StartsWith("PORT Info: skip ") && x.Contains(" " + reason + ": "));
			tj = new List<string>(); MM(c => c.maxPositions = 1, tj).Decide(D0, 1000000, true, new List<PortStratView> { V(0), V(1) });
			Check(info(tj, "maxPositions"), "Info: maxPositions skip");
			tj = new List<string>(); MM(null, tj).Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Flat, pos: 1, riskOpen: 39800), V(1) });
			Check(info(tj, "heat cap"), "Info: heat cap skip");
			tj = new List<string>(); MM(null, tj).Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Flat, pos: 1, riskOpen: 19800, cl: "X"), V(1, cl: "X") });
			Check(info(tj, "cluster cap"), "Info: cluster cap skip");
			tj = new List<string>(); MM(c => c.minContracts = 2, tj).Decide(D0, 1000000, true, new List<PortStratView> { V(0, r: 5000) });
			Check(info(tj, "size < minContracts"), "Info: minContracts skip");
			tj = new List<string>(); var mm3 = MM(null, tj); mm3.Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Flat) });
			mm3.Decide(D0, 1000000, true, new List<PortStratView> { V(0, pnl: -50000) });
			Check(info(tj, "daily stop"), "Info: daily stop skip");
			tj = new List<string>(); MM(c => { c.sizing = EPortSizing.CodeSize; c.heatCap = 0.0005; c.clusterCap = 0.0005; }, tj).Decide(D0, 1000000, true, new List<PortStratView> { V(0) });
			Check(info(tj, "heat cap"), "Info: CodeSize heat cap skip");
			string src = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_CustomSignal.Strategy.CS"));
			Check(!System.Text.RegularExpressions.Regex.IsMatch(src, @"trace\(ETraceLevel\.(Debug|Verbose), \$?""sizeForRisk - 0") && System.Text.RegularExpressions.Regex.Matches(src, @"trace\(ETraceLevel\.Info, \$?""sizeForRisk - 0").Count == 5,
				"Info: every sizeForRisk skip (bad args, minStopTicks, zero size, notional cap, 1% budget) traces at Info");
			Check(!src.Contains("sizeForRisk - 0 after round lots") && System.Text.RegularExpressions.Regex.Matches(src, @"_PortLots\.FirstConflict\(m_lotWarned, capWon, capped, rounded\)\) trace\(ETraceLevel\.Warning, _PortLots\.ConflictWarning\(").Count == 1,
				"T-P27 source: the unreachable '0 after round lots' trace is gone; the roundLots Warning is gated by FirstConflict");
		}

		{   // PR-B: widened risk (pm.R$w) for the 1% per-trade budget, heat and cluster caps; skip, never cut
			Func<int, double, double, string, PortStratView> W = (wi, wr, ww, wcl) => { var x = V(wi, r: wr, cl: wcl); x.rDollarW = ww; return x; };
			var bj = new List<string>(); var bm = MM(null, bj);
			var bd = bm.Decide(D0, 1000000, true, new List<PortStratView> { W(0, 250, 350, "") });
			Check(bd[0].allowEntries && bd[0].entryContracts == 20, "T-P16: n from structural (20, not 14); widened 7000 <= 1% -> allowed");
			bd = MM(null, bj).Decide(D0, 1000000, true, new List<PortStratView> { W(0, 250, 600, "") });
			Check(!bd[0].allowEntries && bd[0].entryContracts == -1 && bd[0].reason == "per-trade budget", "T-P16: widened 12000 > 1% -> skipped 'per-trade budget', never resized");
			Check(bj.Any(x => x.StartsWith("PORT Info: skip") && x.Contains("per-trade budget") && x.Contains("$12000.00") && x.Contains("budget $10000.00")), "per-trade skip at Info with risk $ and budget $");
			bd = MM().Decide(D0, 1000000, true, new List<PortStratView> { W(0, 250, 500, "") });
			Check(bd[0].allowEntries && bd[0].entryContracts == 20, "T-P16: exactly 1% (10000) -> allowed (> not >=)");
			bd = MM().Decide(D0, 1000000, true, new List<PortStratView> { W(0, 250, double.NaN, "") });
			Check(bd[0].allowEntries && bd[0].entryContracts == 20, "T-P16: pm.R$w NaN -> Rw = pm.R$");
			var wj = new List<string>(); var wm = MM(null, wj);
			bd = wm.Decide(D0, 1000000, true, new List<PortStratView> { W(0, 250, 200, "") });
			wm.Decide(D0, 1000000, true, new List<PortStratView> { W(0, 250, 200, "") });
			Check(bd[0].allowEntries && bd[0].entryContracts == 20 && wj.Count(x => x.StartsWith("PORT Warning") && x.Contains("pm.R$w")) == 1, "T-P16: pm.R$w < pm.R$ -> Rw = pm.R$, one warning per strategy");
			bd = MM(c => { c.heatCap = 0.015; c.clusterCap = 0.015; }).Decide(D0, 1000000, true, new List<PortStratView> { V(9, EPortState.Flat, pos: 1, riskOpen: 8000), W(1, 250, 400, "") });
			Check(!bd[1].allowEntries && bd[1].entryContracts == -1 && bd[1].reason == "heat cap", "T-P18 heat on widened: 8000 + 20x400 = 16000 > 15000 -> skipped (structural 13000 would pass)");
			bd = MM(c => c.clusterCap = 0.01).Decide(D0, 1000000, true, new List<PortStratView> { W(0, 250, 300, "EQ"), W(1, 250, 300, "EQ") });
			Check(bd[0].allowEntries && bd[0].entryContracts == 20 && !bd[1].allowEntries && bd[1].reason == "cluster cap", "T-P18 cluster on widened: 6000 + 6000 > 10000 -> second skipped, first keeps n (structural 10000 would pass)");
			var cm = MM(c => c.sizing = EPortSizing.CodeSize); var cx = W(0, 250, 600, ""); cx.qtyCode = 20;
			bd = cm.Decide(D0, 1000000, true, new List<PortStratView> { cx });
			Check(!bd[0].allowEntries && bd[0].reason == "per-trade budget", "T-P18(iii) CodeSize qtyCode 20 x 600 = 12000 -> 'per-trade budget'");
			cx.rDollarW = 350; cm = MM(c => c.sizing = EPortSizing.CodeSize);
			bd = cm.Decide(D0, 1000000, true, new List<PortStratView> { cx });
			Check(bd[0].allowEntries && bd[0].entryContracts == -1 && Near(cm.TotalRisk, 7000) && Near(cm.Heat, 0.007), "T-P18(iii) CodeSize allowed; heat/total use 20 x Rw 350 = 7000");
			var vc = new PortMmConfig { maxTradeRisk = 0.02 }; Check(vc.Validate() != null, "maxTradeRisk 0.02 > 0.01 -> invalid");
			vc = new PortMmConfig { riskPerTrade = 0.015 }; Check(vc.Validate() != null, "riskPerTrade > maxTradeRisk -> invalid");
			var mw = new List<string>(); var mc = PortMmConfigLoader.Parse("{ \"maxTradeRisk\": 0.02 }", new PortMmConfig(), mw);
			Check(Near(mc.maxTradeRisk, 0.01) && mw.Count > 0, "T-P10 add: JSON maxTradeRisk 0.02 rejected -> defaults");
			mw.Clear(); mc = PortMmConfigLoader.Parse("{ \"maxTradeRisk\": 0.008 }", new PortMmConfig { riskPerTrade = 0.005 }, mw);   // rev 2.9: Starter riskPerTrade 0.01 > 0.008
			Check(Near(mc.maxTradeRisk, 0.008) && mw.Count == 0, "JSON maxTradeRisk 0.008 accepted");
			Check(!System.Text.RegularExpressions.Regex.IsMatch(System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../_PortMM.Function.CS")), @"q\s*=\s*qMax|Math\.Floor\(room"), "no rev 1 heat-room trimming left in _PortMM");
		}
		{   // PT 'Max % Capital at Risk per Position' drop detector (approved, never filled)
			var fj = new List<string>(); var fm = MM(null, fj);
			Func<List<string>, int> nw = l => l.Count(x => x.StartsWith("PORT Warning") && x.Contains("Max % Capital at Risk per Position"));
			var a0 = V(0, r: 250);
			for (int k = 0; k < 2; k++) fm.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			Check(nw(fj) == 0, "fill check: no warning before the window (3 evaluations)");
			fm.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			fm.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			var fw = fj.FirstOrDefault(x => x.Contains("Max % Capital at Risk per Position")) ?? "";
			Check(nw(fj) == 1 && fw.Contains("S0#0") && fw.Contains("qty 20") && fw.Contains("risk $5000.00") && fw.Contains(">= 1%"), "fill check: approved 3 times with no position -> one Warning with strategy, qty and risk $");
			for (int k = 0; k < 5; k++) fm.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			Check(nw(fj) == 1, "fill check: one Warning per strategy, no spam");
			fm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Long, pos: 20, riskOpen: 5000) });
			for (int k = 0; k < 4; k++) fm.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			Check(nw(fj) == 2, "fill check: re-armed after a fill -> warns again on the next silent drop");
			var gj = new List<string>(); var gm = MM(null, gj);
			gm.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			gm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Long, pos: 20, riskOpen: 5000) });
			for (int k = 0; k < 3; k++) { gm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, EPortState.Flat) }); gm.Decide(D0, 1000000, true, new List<PortStratView> { a0 }); }
			Check(nw(gj) == 0, "fill check: filled entry, or signal withdrawing (not Armed) -> no warning");
			var hj = new List<string>(); var hm = MM(c => c.heatCap = 0.04, hj);
			hm.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			for (int k = 0; k < 5; k++) hm.Decide(D0, 1000000, true, new List<PortStratView> { V(9, EPortState.Flat, pos: 1, riskOpen: 39000), a0 });
			Check(nw(hj) == 0, "fill check: entry later skipped by the MM (not approved) -> no warning");
			var oj = new List<string>(); var om = MM(c => c.fillCheckEvals = 0, oj);
			for (int k = 0; k < 6; k++) om.Decide(D0, 1000000, true, new List<PortStratView> { a0 });
			Check(nw(oj) == 0, "fill check: fillCheckEvals 0 -> off");
		}
		{   // PR-C: per-strategy session / weekly throttles (§5.4 4a/4b), T-P5/6/7/11/12/13/14
			double[] cum = { 0 };
			Func<int, DateTime, EPortState, int, PortStratView> TV = (ti, td, ts, tp) => { var x = V(ti, ts, pos: tp, pnl: cum[0]); x.day = td; return x; };
			Action<_PortMM, DateTime, double> TR = (tm, td, tr) =>
			{   // one closed trade of 10 contracts x R$500 (1R = $5000) on the strategy's day td
				tm.Decide(td, 100000000, true, new List<PortStratView> { TV(0, td, EPortState.Long, 10) });
				cum[0] += tr * 5000;
				tm.Decide(td, 100000000, true, new List<PortStratView> { TV(0, td, EPortState.Flat, 0) });
			};
			Func<_PortMM, DateTime, PortDecision> PR = (tm, td) => tm.Decide(td, 100000000, true, new List<PortStratView> { TV(0, td, EPortState.Armed, 0) })[0];
			var tj = new List<string>(); var tm1 = MM(null, tj);
			TR(tm1, D0, -1); Check(PR(tm1, D0).allowEntries, "T-P5: one loss -> still allowed");
			TR(tm1, D0, 2); TR(tm1, D0, -1);
			var t5 = PR(tm1, D0);
			Check(!t5.allowEntries && t5.reason == "session stop" && !t5.forceClose && !t5.pause, "T-P5: 2 losses in a session (winner between does not reset) -> session stop, no force-close/pause");
			Check(tj.Any(x => x.StartsWith("PORT Info: skip") && x.Contains("session stop") && x.Contains("risk $") && x.Contains("budget $")), "T-P5: session stop skip logged at Info with risk $ and budget $");
			var t5b = PR(tm1, D0.AddDays(1));
			Check(t5b.allowEntries && t5b.entryContracts > 0, "T-P5: allowed again on the strategy's next pm.day");
			// T-P14 scratch boundary
			cum[0] = 0; var tm2 = MM();
			TR(tm2, D0, -0.05); TR(tm2, D0, -0.05); Check(PR(tm2, D0).allowEntries, "T-P14: R -0.05 x2 are scratches, not losses");
			TR(tm2, D0, -0.0501); TR(tm2, D0, -0.0501); Check(PR(tm2, D0).reason == "session stop", "T-P14: R -0.0501 x2 are losses");
			// T-P6 weekly
			cum[0] = 0; var wj = new List<string>(); var tm3 = MM(null, wj);
			TR(tm3, D0, -2.9); var w0 = PR(tm3, D0.AddDays(1));
			Check(w0.allowEntries && w0.entryContracts == (int)Math.Floor(0.005 * (100000000 + cum[0]) / 500 + 1e-9), "T-P6: -2.9R week -> full size");
			TR(tm3, D0.AddDays(1), -0.1); var w1 = PR(tm3, D0.AddDays(2));
			int full = (int)Math.Floor(0.005 * (100000000 + cum[0]) / 500 + 1e-9);
			Check(w1.allowEntries && w1.entryContracts == (int)Math.Floor(0.5 * 0.005 * (100000000 + cum[0]) / 500 + 1e-9) && w1.entryContracts < full, "T-P6: -3.0R week -> size halved");
			Check(wj.Any(x => x.StartsWith("PORT weekly halve")), "T-P6: halve journalled");
			TR(tm3, D0.AddDays(2), -3); var w2 = PR(tm3, D0.AddDays(3));
			Check(!w2.allowEntries && w2.reason == "weekly observe" && wj.Any(x => x.Contains("PORT observe")), "T-P6: -6R week -> observe only (PORT observe)");
			var w3 = PR(tm3, new DateTime(2024, 3, 17));   // Sunday-evening ETH key: Monday's week
			Check(w3.allowEntries && w3.entryContracts == (int)Math.Floor(0.005 * (100000000 + cum[0]) / 500 + 1e-9), "T-P6: Sunday key belongs to next week -> observe and halve cleared, full size");
			Check(_PortMM.IsoWeek(new DateTime(2024, 3, 17)) == new DateTime(2024, 3, 18) && _PortMM.IsoWeek(new DateTime(2024, 3, 16)) == D0, "T-P6: ISO week mapping (Sat -> this Monday, Sun -> next Monday)");
			// T-P7 interplay: dd 0.5 x weekly 0.5 = 0.25
			cum[0] = 0; var tm4 = MM(c => { c.dailyLossStop = 0.5; c.dailyLossFlatten = 0.6; }); TR(tm4, D0, -3);
			cum[0] = 20000000; tm4.Decide(D0.AddDays(1), 100000000, true, new List<PortStratView> { TV(0, D0.AddDays(1), EPortState.Flat, 0) });   // peak 1.2e8
			cum[0] = 20000000 - 8400000; var w4 = PR(tm4, D0.AddDays(2));   // dd 7% -> 0.5
			Check(tm4.Mult == 0.5 && w4.entryContracts == (int)Math.Floor(0.25 * 0.005 * (100000000 + cum[0]) / 500 + 1e-9), $"T-P7: dd 0.5 x weekly 0.5 = 0.25 size ({w4.entryContracts} {tm4.Mult})");
			// T-P11 reversal
			cum[0] = 0; var tm5 = MM();
			tm5.Decide(D0, 100000000, true, new List<PortStratView> { TV(0, D0, EPortState.Long, 10) });
			cum[0] -= 5000; tm5.Decide(D0, 100000000, true, new List<PortStratView> { TV(0, D0, EPortState.Short, -10) });
			cum[0] -= 5000; tm5.Decide(D0, 100000000, true, new List<PortStratView> { TV(0, D0, EPortState.Flat, 0) });
			Check(PR(tm5, D0).reason == "session stop", "T-P11: reversal (+10 -> -10) records a closed trade");
			// T-P12 per-strategy day keys
			cum[0] = 0; var tm6 = MM(); TR(tm6, D0, -1); TR(tm6, D0, -1);
			var es = TV(0, D0, EPortState.Armed, 0); var clv = V(1); clv.day = D0.AddDays(1); clv.cluster = "x";
			var d12 = tm6.Decide(D0.AddDays(1), 100000000, true, new List<PortStratView> { es, clv });
			Check(!d12[0].allowEntries && d12[0].reason == "session stop" && d12[1].allowEntries, "T-P12: ES session stop not reset by CL's new pm.day");
			// T-P13 CodeSize
			cum[0] = 0; var tm7 = MM(c => c.sizing = EPortSizing.CodeSize); TR(tm7, D0, -3);
			var w7 = PR(tm7, D0.AddDays(1));
			Check(!w7.allowEntries && w7.reason == "throttle under CodeSize", "T-P13: CodeSize + weekly halve -> skip");
			cum[0] = 20000000; var tm8 = MM(c => { c.sizing = EPortSizing.CodeSize; c.dailyLossStop = 0.5; c.dailyLossFlatten = 0.6; });
			tm8.Decide(D0, 100000000, true, new List<PortStratView> { TV(0, D0, EPortState.Flat, 0) });
			cum[0] = 20000000 - 8400000; var w8 = PR(tm8, D0.AddDays(1));
			Check(!w8.allowEntries && w8.reason == "throttle under CodeSize", "T-P13: CodeSize + ddSteps 0.5 -> skip");
			// T-P22 reversal entries (rev 2.5): opposite entry while in position is allowed through every other gate
			Func<int, EPortState, int, int, double, string, PortStratView> RV = (ri, rs, rpos, rside, rOpen, rcl) => { var x = V(ri, rs, side: rside, pos: rpos, riskOpen: rOpen, cl: rcl); x.day = D0; return x; };
			{
				var rj = new List<string>(); var rm = MM(null, rj);
				var rd = rm.Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, -1, 1000, "") });
				Check(rd[0].allowEntries && rd[0].allowShort && !rd[0].allowLong && rd[0].entryContracts == 10 && rd[0].reason == "allowed", "T-P22: long +2 with pending short -> reversal allowed (short only, RiskParity size)");
				Check(rj.Any(x => x.StartsWith("PORT Info: reversal S0#0 long->short allowed") && x.Contains("released $1000.00")), "T-P22: reversal allowed journalled at Info with released risk");
				var rs2 = MM().Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Short, -3, 1, 0, "") });
				Check(rs2[0].allowEntries && rs2[0].allowLong && !rs2[0].allowShort, "T-P22: short -> long reversal allowed");
				var add = MM().Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, 1, 1000, "") });
				Check(!add[0].allowEntries && (add[0].reason == "Long" || add[0].reason == "in position"), "T-P22: same-direction add while long still refused (state Long / in position, not an entry attempt)");
				var add2 = MM().Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Armed, 2, 1, 1000, "") });
				Check(!add2[0].allowEntries && add2[0].reason == "in position", "T-P22: same-direction add (state Armed, long) -> in position");
				var noSide = MM().Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, 0, 1000, "") });
				Check(!noSide[0].allowEntries && noSide[0].reason == "Long", "T-P22: in position without a pending side -> in position");
				// maxPositions: a reversal does not add a position
				var mp = MM(c => c.maxPositions = 1).Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, -1, 0, "") , RV(1, EPortState.Armed, 0, 1, 0, "") });
				Check(mp[0].allowEntries && !mp[1].allowEntries && mp[1].reason == "maxPositions", "T-P22: maxPositions 1, one open: the reversal passes, a new flat entry is denied");
				// caps: closing leg released (heat 4% of 1e6 = 40000; open risk 38000, new leg 10 x 500 = 5000)
				var hc = MM().Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, -1, 38000, "") });
				Check(hc[0].allowEntries, "T-P22: heat counts new leg only after releasing the closing leg (38000 - 38000 + 5000 <= 40000)");
				var hj = new List<string>();
				var hc2 = MM(null, hj).Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, -1, 1000, "EQ"), RV(1, EPortState.Long, 1, 1, 37000, "EQ2") });
				Check(!hc2[0].allowEntries && hc2[0].reason == "heat cap" && hj.Any(x => x.StartsWith("PORT Info: skip S0#0 heat cap") && x.Contains("released $1000.00") && x.Contains("risk $5000.00")), "T-P22: other open risk still counts: 37000 + 5000 > 40000 -> heat cap skip at Info with risk and released $");
				var cc = MM().Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, -1, 18000, "EQ") });
				Check(cc[0].allowEntries, "T-P22: cluster cap releases the closing leg (18000 - 18000 + 5000 <= 20000)");
				var tc = MM(c => c.totalRiskCap = 0.03).Decide(D0, 1000000, true, new List<PortStratView> { RV(0, EPortState.Long, 2, -1, 28000, "") });
				Check(tc[0].allowEntries, "T-P22: total cap releases the closing leg (28000 - 28000 + 5000 <= 30000)");
				// session stop / weekly observe still block a reversal
				cum[0] = 0; var sm = MM(); TR(sm, D0, -1); TR(sm, D0, -1);
				var rsv = TV(0, D0, EPortState.Long, 10); rsv.side = -1;
				var sd = sm.Decide(D0, 100000000, true, new List<PortStratView> { rsv })[0];
				Check(!sd.allowEntries && sd.reason == "session stop", "T-P22: reversal blocked by session stop");
				cum[0] = 0; var om = MM(); TR(om, D0, -6);
				var osv = TV(0, D0.AddDays(1), EPortState.Short, -10); osv.side = 1;
				var od = om.Decide(D0.AddDays(1), 100000000, true, new List<PortStratView> { osv })[0];
				Check(!od.allowEntries && od.reason == "weekly observe", "T-P22: reversal blocked by weekly observe");
				cum[0] = 0; var cm = MM(c => c.sizing = EPortSizing.CodeSize); TR(cm, D0, -3);
				var csv = TV(0, D0.AddDays(1), EPortState.Long, 10); csv.side = -1;
				Check(cm.Decide(D0.AddDays(1), 100000000, true, new List<PortStratView> { csv })[0].reason == "throttle under CodeSize", "T-P22: reversal under CodeSize + weekly halve -> throttle skip");
			}
			var w9 = MM(c => c.sizing = EPortSizing.CodeSize).Decide(D0, 100000000, true, new List<PortStratView> { TV(0, D0, EPortState.Armed, 0) })[0];
			Check(w9.allowEntries && w9.entryContracts == -1, "T-P13: CodeSize at mult 1 -> allowed with code qty");
			// validation + JSON
			Check(new PortMmConfig { weeklyObserveR = -3, weeklyHalveR = -3 }.Validate() != null && new PortMmConfig { weeklyHalveMult = 1 }.Validate() != null
				&& new PortMmConfig { stratDailyLosses = 0 }.Validate() != null && new PortMmConfig { scratchR = 1 }.Validate() != null && new PortMmConfig().Validate() == null, "PR-C config validation");
		}
		{   // PR-C review: F8 JSON keys, F6 missing pm.day warning, F2 gate order
			var jw = new List<string>();
			var jc = PortMmConfigLoader.Parse("{\"stratDailyLosses\": 3, \"scratchR\": 0.1, \"weeklyHalveR\": -2, \"weeklyHalveMult\": 0.25, \"weeklyObserveR\": -5}", new PortMmConfig(), jw);
			Check(jc.stratDailyLosses == 3 && Near(jc.scratchR, 0.1) && Near(jc.weeklyHalveR, -2) && Near(jc.weeklyHalveMult, 0.25) && Near(jc.weeklyObserveR, -5) && jw.Count == 0, "F8: JSON parses all five PR-C keys");
			var jw2 = new List<string>();
			var jc2 = PortMmConfigLoader.Parse("{\"weeklyHalveR\": 1}", new PortMmConfig(), jw2);
			Check(Near(jc2.weeklyHalveR, -3) && jw2.Any(x => x.Contains("weeklyHalveR")), "F8: bad weeklyHalveR (1) warns and keeps -3");
			var jw3 = new List<string>();
			var jc3 = PortMmConfigLoader.Parse("{\"weeklyHalveR\": -6, \"weeklyObserveR\": -3}", new PortMmConfig(), jw3);
			Check(new PortMmConfig { weeklyHalveR = -6, weeklyObserveR = -3 }.Validate() != null && Near(jc3.weeklyHalveR, -3) && Near(jc3.weeklyObserveR, -6) && jw3.Count > 0, "F8: halve -6 / observe -3 rejected (defaults kept, warned)");
			var nj = new List<string>(); var nm = MM(null, nj);
			for (int k = 0; k < 3; k++) { nm.Decide(D0.AddDays(k), 1000000, true, new List<PortStratView> { V(0, EPortState.Long, pos: 2) }); nm.Decide(D0.AddDays(k), 1000000, true, new List<PortStratView> { V(0) }); }
			Check(nj.Count(x => x.Contains("no pm.day, 4a/4b use book day")) == 1, "F6: missing pm.day -> one Warning per strategy");
			var oj = new List<string>(); var om = MM(c => { c.sizing = EPortSizing.CodeSize; c.maxPositions = 1; c.dailyLossStop = 0.5; c.dailyLossFlatten = 0.6; }, oj);
			om.Decide(D0, 1000000, true, new List<PortStratView> { V(0, pnl: 200000), V(1, EPortState.Long, pos: 2, pnl: 0) });
			var od = om.Decide(D0.AddDays(1), 1000000, true, new List<PortStratView> { V(0, pnl: 130000), V(1, EPortState.Long, pos: 2, pnl: 0) });
			Check(om.Mult < 1 && od[0].reason == "maxPositions", $"F2: maxPositions checked before the CodeSize throttle ({od[0].reason} {om.Mult})");
		}
		{   // PR-D: risk profiles (§5.1/§5.1a) T-P1/2/8/9/10/15/17, P2 (c) T-P20, T-P5/T-P6 under both profiles
			var st = PortMmConfig.ForProfile(EPortProfile.Starter); var sb = PortMmConfig.ForProfile(EPortProfile.ScaledBook);
			Func<PortMmConfig, string> dds = c => string.Join(",", c.ddSteps.Select(x => x.dd + ">" + x.mult));
			Check(st.Validate() == null && sb.Validate() == null, "T-P1: both profiles validate");
			Check(st.profile == EPortProfile.Starter && Near(st.bookVolTarget, 0.12) && Near(st.heatCap, 0.015) && Near(st.clusterCap, 0.0075) && st.maxPositions == 2 && dds(st) == "0.03>0.5,0.06>0.25,0.1>0", "T-P1: Starter values (§5.1)");
			Check(sb.profile == EPortProfile.ScaledBook && Near(sb.bookVolTarget, 0.10) && Near(sb.heatCap, 0.04) && Near(sb.clusterCap, 0.02) && sb.maxPositions == 6 && dds(sb) == "0.05>0.5,0.1>0.25,0.15>0", "T-P1: ScaledBook values (§5.1)");
			Check(new PortMmConfig().ToString() == st.ToString() && dds(new PortMmConfig()) == dds(st), "T-P1: new PortMmConfig() equals Starter");
			var sbx = sb.Copy(); sbx.profile = EPortProfile.Starter; sbx.bookVolTarget = 0.12; sbx.heatCap = 0.015; sbx.clusterCap = 0.0075; sbx.maxPositions = 2; sbx.ddSteps = st.ddSteps; sbx.riskPerTrade = 0.01;
			Check(Near(st.riskPerTrade, 0.01) && Near(new PortMmConfig().riskPerTrade, 0.01) && Near(sb.riskPerTrade, 0.005), "T-P1 rev 2.9: Starter riskPerTrade 1%, ScaledBook pinned at 0.5% (§5.1)");
			Check(sbx.ToString() == st.ToString(), "T-P1: every other field identical in both profiles");

			// T-P2 starter heat, book 1M: heat 15 000, cluster 7 500, per-trade 10 000. Rev 2.9: Starter riskPerTrade is 1%; these cap
			// tests keep their 0.5% sizes (n 10 at R$ 500) by pinning riskPerTrade, so they still test the caps, not the book fraction.
			Func<EPortProfile, _PortMM> MP5 = pf => MP(pf, c => c.riskPerTrade = 0.005);
			var d2 = MP5(EPortProfile.Starter).Decide(D0, 1000000, true, new List<PortStratView> { W(0, 500, "A"), W(1, 500, "B") });
			Check(d2[0].allowEntries && d2[1].allowEntries && d2[0].entryContracts == 10 && d2[1].entryContracts == 10, "T-P2: two 5 000 entries in different clusters allowed");
			d2 = MP5(EPortProfile.Starter).Decide(D0, 1000000, true, new List<PortStratView> { W(0, 500, "A"), W(1, 500, "A") });
			Check(d2[0].allowEntries && !d2[1].allowEntries && d2[1].reason == "cluster cap", "T-P2: same cluster second 5 000 -> 10 000 > 7 500 cluster cap");
			d2 = MP5(EPortProfile.Starter).Decide(D0, 1000000, true, new List<PortStratView> { W(0, 100, "A"), W(1, 100, "B"), W(2, 100, "C") });
			Check(d2[0].allowEntries && d2[1].allowEntries && !d2[2].allowEntries && d2[2].reason == "maxPositions", $"T-P2: third denied by maxPositions 2 with heat room ({d2[2].reason})");
			d2 = MP5(EPortProfile.Starter).Decide(D0, 1000000, true, new List<PortStratView> { W(0, 900, "A"), W(1, 900, "B") });
			Check(d2[0].allowEntries && d2[0].entryContracts == 10 && !d2[1].allowEntries && d2[1].reason == "heat cap", $"T-P2: 9 000 + 9 000 -> second heat cap, first keeps n ({d2[1].reason})");

			// T-P20 P2 (c)
			Func<EPortProfile, List<PortStratView>, PortDecision[]> D = (pf, l) => MP5(pf).Decide(D0, 1000000, true, l);
			var e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 900, "EQ") });
			Check(e[0].allowEntries && e[0].entryContracts == 10, "T-P20 (i): lone ES 9 000 > cluster 7 500 in an empty cluster -> allowed, n unchanged");
			Check(D(EPortProfile.Starter, new List<PortStratView> { W(0, 750, "EQ") })[0].allowEntries && D(EPortProfile.Starter, new List<PortStratView> { W(0, 1000, "EQ") })[0].allowEntries, "T-P20 (i): 7 500 and 10 000 allowed");
			e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 1000.1, "EQ") });
			Check(!e[0].allowEntries && e[0].reason == "per-trade budget", $"T-P20 (i): 10 001 -> per-trade budget, not cluster cap ({e[0].reason})");
			e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 900, "EQ", EPortState.Long, 10, 9000), W(1, 500, "EQ") });
			Check(!e[1].allowEntries && e[1].reason == "cluster cap", $"T-P20 (ii): ES open 9 000 + NQ 5 000 -> cluster cap ({e[1].reason})");
			e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 900, "EQ"), W(1, 500, "EQ") });
			Check(e[0].allowEntries && e[0].entryContracts == 10 && !e[1].allowEntries && e[1].reason == "cluster cap", "T-P20 (iii): same step, entry allowed earlier counts as holding");
			e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 900, "EQ", EPortState.Long, 10, 9000), W(1, 500, "CL") });
			Check(e[1].allowEntries && e[1].entryContracts == 10, "T-P20 (iv): ES open + CL 5 000 (other cluster) allowed");
			e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 900, "EQ", EPortState.Flat), W(1, 900, "EQ") });
			Check(e[1].allowEntries && e[1].entryContracts == 10, "T-P20 (v): after ES closes, NQ 9 000 allowed");
			var sbc = MP(EPortProfile.ScaledBook, c => c.clusterCap = 0.005).Decide(D0, 1000000, true, new List<PortStratView> { W(0, 900, "EQ"), W(1, 500, "EQ") });
			Check(sbc[0].allowEntries && sbc[0].entryContracts == 10 && !sbc[1].allowEntries && sbc[1].reason == "cluster cap", "T-P20 (vi): ScaledBook same rule (lone not checked, second checked)");
			e = D(EPortProfile.ScaledBook, new List<PortStratView> { W(0, 900, "EQ", EPortState.Long, 20, 15000), W(1, 900, "EQ") });
			Check(!e[1].allowEntries && e[1].reason == "cluster cap", "T-P20 (vi): ScaledBook 15 000 open + 9 000 > 20 000 -> cluster cap");
			e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 500, "EQ", EPortState.Flat, 0, 5000), W(1, 500, "EQ") });
			Check(!e[1].allowEntries && e[1].reason == "cluster cap", "T-P20 (vii): flat publisher with seeded riskOpen 5 000 occupies the cluster -> cluster cap");
			e = D(EPortProfile.Starter, new List<PortStratView> { W(0, 500, "EQ", EPortState.Flat, 0, 0), W(1, 500, "EQ") });
			Check(e[1].allowEntries, "T-P20 (vii): riskOpen 0 -> cluster empty -> allowed");

			// T-P10 / T-P17 JSON + fallback
			var w = new List<string>();
			var pj = PortMmConfigLoader.Parse("{\"maxPositions\": 3, \"profile\": \"scaledbook\"}", st, w);
			Check(pj.profile == EPortProfile.ScaledBook && Near(pj.heatCap, 0.04) && pj.maxPositions == 3 && w.Count == 0, "T-P10: profile applied first (even listed last), fields override");
			w.Clear(); pj = PortMmConfigLoader.Parse("{\"profile\": \"Huge\"}", sb, w);
			Check(pj.profile == EPortProfile.ScaledBook && Near(pj.heatCap, 0.04) && w.Count == 1 && w[0].Contains("unknown profile"), "T-P10: unknown profile -> warning, subclass base kept");
			w.Clear(); pj = PortMmConfigLoader.Parse("{\"profile\": 1}", st, w);
			Check(pj.profile == EPortProfile.Starter && w.Count == 1, "T-P10: non-string profile -> warning");
			string tf = System.IO.Path.GetTempFileName(); var inf = new List<string>(); bool fb;
			System.IO.File.WriteAllText(tf, "{\"clusterCap\": 0.02}"); w.Clear();
			var rc = PortMmConfigLoader.Resolve(PortMmConfig.ForProfile(EPortProfile.Starter), EPortProfile.Starter, tf, w, inf, out fb);
			Check(fb && rc.ToString() == st.ToString() && w.Any(x => x.Contains("rejected")), "T-P10: starter file clusterCap 0.02 rejected -> ForProfile(Starter), fallback");
			System.IO.File.WriteAllText(tf, "{\"maxTradeRisk\": 0.02}"); w.Clear();
			rc = PortMmConfigLoader.Resolve(PortMmConfig.ForProfile(EPortProfile.ScaledBook), EPortProfile.ScaledBook, tf, w, inf, out fb);
			Check(fb && rc.ToString() == sb.ToString(), "T-P10 add.: maxTradeRisk 0.02 rejected -> ForProfile(ScaledBook), fallback");
			System.IO.File.WriteAllText(tf, "{\"maxPositions\": 1}"); w.Clear();
			rc = PortMmConfigLoader.Resolve(PortMmConfig.ForProfile(EPortProfile.Starter), EPortProfile.Starter, tf, w, inf, out fb);
			Check(!fb && rc.maxPositions == 1 && w.Count == 0, "T-P10: valid file -> no fallback");
			System.IO.File.Delete(tf); w.Clear();
			var badStarter = PortMmConfig.ForProfile(EPortProfile.Starter); badStarter.clusterCap = 0.5;
			rc = PortMmConfigLoader.Resolve(badStarter, EPortProfile.Starter, null, w, inf, out fb);
			Check(fb && rc.ToString() == st.ToString() && rc.profile == EPortProfile.Starter && w.Count == 1, "T-P17: invalid starter subclass Config -> ForProfile(Starter) (not ScaledBook), config=fallback");
			rc = PortMmConfigLoader.Resolve(null, EPortProfile.ScaledBook, null, w, inf, out fb);
			Check(fb && rc.profile == EPortProfile.ScaledBook, "T-P17: null Config -> ForProfile(Profile)");

			// T-P25 (rev 2.7, PR-E; Analyst Q1/Q3/Q9): config=fallback in Status, scratchR [0, 1), loader messages
			Check(_PortMM.StatusLine(EPortState.Armed, "2", 1, 0, "", false) == "Armed n=2 mult=1.00 cl=0 ", "T-P25 Q1: Status format unchanged without fallback");
			Check(_PortMM.StatusLine(EPortState.Armed, "-", 0.5, 1, "heat cap", true).EndsWith("cl=1 heat cap config=fallback")
				&& _PortMM.StatusLine(EPortState.Armed, "2", 1, 0, "", true).EndsWith("cl=0 config=fallback"), "T-P25 Q1: ' config=fallback' appended, no double space");
			var fbm = MP(EPortProfile.Starter); fbm.configFallback = true;
			var fbd = fbm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "ES"), V(1, st: EPortState.Halted, cl: "CL") });
			Check(fbd.All(x => x.status.EndsWith(" config=fallback") && !x.status.Contains("  ")), "T-P25 Q1: every Status carries config=fallback when the MM fell back");
			var okd = MP(EPortProfile.Starter).Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "ES") });
			Check(okd.All(x => !x.status.Contains("config=fallback")), "T-P25 Q1: no suffix without a fallback");
			w.Clear(); var sc0 = PortMmConfigLoader.Parse("{\"scratchR\": 0}", st, w);
			Check(Near(sc0.scratchR, 0) && w.Count == 0, "T-P25 Q3: scratchR 0 accepted (no scratch band)");
			w.Clear(); var sc1 = PortMmConfigLoader.Parse("{\"scratchR\": 1}", st, w);
			Check(Near(sc1.scratchR, st.scratchR) && w.Count == 1 && w[0].Contains("bad value for 'scratchR'") && w[0].Contains("[0, 1)"), "T-P25 Q3: scratchR 1 rejected, default kept, message says [0, 1)");
			w.Clear(); var sc9 = PortMmConfigLoader.Parse("{\"scratchR\": 0.999}", st, w);
			Check(Near(sc9.scratchR, 0.999) && w.Count == 0, "T-P25 Q3: scratchR 0.999 accepted");
			w.Clear(); var scn = PortMmConfigLoader.Parse("{\"scratchR\": -0.01}", st, w);
			Check(Near(scn.scratchR, st.scratchR) && w.Count == 1, "T-P25 Q3: scratchR < 0 rejected");
			w.Clear(); PortMmConfigLoader.Parse("{ not json", st, w); PortMmConfigLoader.Parse("[1]", st, w); PortMmConfigLoader.Parse("{\"clusterCap\": 0.02}", st, w);
			Check(w.Count == 3 && w[0].StartsWith("PortMmConfig: json rejected (not valid JSON: ") && w[0].EndsWith(")") && w[1] == "PortMmConfig: json rejected (not a JSON object)"
				&& w[2].StartsWith("PortMmConfig: json rejected (") && w[2].EndsWith(")") && !w.Any(x => x.Contains("using")), "T-P25 Q9: Parse messages end at 'rejected (...)', no 'using ...'");
			string tf3 = System.IO.Path.GetTempFileName(); System.IO.File.WriteAllText(tf3, "{\"clusterCap\": 0.02}"); w.Clear();
			rc = PortMmConfigLoader.Resolve(st, EPortProfile.Starter, tf3, w, inf, out fb); System.IO.File.Delete(tf3);
			Check(fb && w.Count == 2 && w[0].EndsWith(")") && !w[0].Contains("using") && w[1] == $"PortMmConfig: '{tf3}' rejected, using ForProfile(Starter) (config=fallback)", "T-P25 Q9: Resolve logs the limits it uses for a rejected file");
			w.Clear(); rc = PortMmConfigLoader.Resolve(null, EPortProfile.ScaledBook, null, w, inf, out fb);
			Check(fb && w.Count == 1 && w[0].Contains("using ForProfile(ScaledBook)"), "T-P25 Q9: invalid code Config names ForProfile(P)");
			// T-P26 (rev 2.7, PR-E; Analyst Q9 ruling, approved by Ettienne 2026-11-01): ConfigPath set but the file is missing /
			// unreadable, or ConfigPath throws => config=fallback + Warning, code Config used
			var cust = PortMmConfig.ForProfile(EPortProfile.Starter); cust.maxPositions = 1; w.Clear();
			rc = PortMmConfigLoader.Resolve(cust, EPortProfile.Starter, "/nonexistent/m-port.json", w, inf, out fb);
			Check(fb && rc.maxPositions == 1 && w.Count == 1 && w[0] == "PortMmConfig: ConfigPath file not found '/nonexistent/m-port.json', using code Config (config=fallback)", $"T-P26 (#160): missing file -> code Config, config=fallback, ONE Warning naming the path ({string.Join(" | ", w)})");
			string tdir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "portmm-dir-" + Guid.NewGuid().ToString("N")); System.IO.Directory.CreateDirectory(tdir); w.Clear();
			rc = PortMmConfigLoader.Resolve(cust, EPortProfile.Starter, tdir, w, inf, out fb);
			bool rjd, unr; var w2 = new List<string>(); PortMmConfigLoader.LoadFile(tdir, cust, w2, inf, out rjd, out unr); System.IO.Directory.Delete(tdir);
			Check(fb && rc.maxPositions == 1 && w.Any(x => x.EndsWith("using code Config (config=fallback)")) && unr && !rjd, "T-P26: unreadable path (a directory) -> code Config, config=fallback");
			w.Clear(); rc = PortMmConfigLoader.Resolve(cust, EPortProfile.Starter, null, "IOException: boom", w, inf, out fb);
			Check(fb && rc.maxPositions == 1 && w.Count == 1 && w[0] == "PortMmConfig: ConfigPath failed (IOException: boom), using code Config (config=fallback)", "T-P26/T-P27: ConfigPath threw -> code Config, config=fallback, ONE Warning naming the error");
			w.Clear(); rc = PortMmConfigLoader.Resolve(null, EPortProfile.ScaledBook, "/ignored.json", "IOException: boom", w, inf, out fb);
			Check(fb && rc.profile == EPortProfile.ScaledBook && w.Count(x => x.Contains("ConfigPath")) == 1 && w.Last() == "PortMmConfig: ConfigPath failed (IOException: boom), using ForProfile(ScaledBook) (config=fallback)", "T-P27: ConfigPath threw + invalid code Config -> ForProfile(P), one ConfigPath Warning");
			w.Clear(); rc = PortMmConfigLoader.Resolve(null, EPortProfile.ScaledBook, "/nonexistent/m-port.json", w, inf, out fb);
			Check(fb && rc.profile == EPortProfile.ScaledBook && w.Last().EndsWith("using ForProfile(ScaledBook) (config=fallback)"), "T-P26: invalid code Config + missing file -> ForProfile(P)");
			w.Clear(); rc = PortMmConfigLoader.Resolve(cust, EPortProfile.Starter, null, null, w, inf, out fb);
			Check(!fb && rc.maxPositions == 1 && w.Count == 0, "T-P26: no ConfigPath -> code Config, no fallback, silent");
			var nj = new List<string>(); var stl = V(0, cl: "ES"); stl.stale = true;
			MP(EPortProfile.Starter, null, nj).Decide(D0, 1000000, true, new List<PortStratView> { stl });
			Check(nj.Any(x => x.Contains("skip") && x.Contains("stale") && x.Contains("heat $0.00 heat cap $15000.00 total cap $100000.00")), "T-P25 nit: pre-filter detail keeps heat, heat cap and total cap apart (" + string.Join(" | ", nj) + ")");
			Check(nj.Any(x => x.Contains("stale") && x.Contains("risk $1000.00 ")), "T-P27 pre-filter risk = R$ x qtyCode (" + string.Join(" | ", nj) + ")");
			var nj0 = new List<string>(); var st0 = V(0, cl: "ES", qty: 0); st0.stale = true;
			MP(EPortProfile.Starter, null, nj0).Decide(D0, 1000000, true, new List<PortStratView> { st0 });
			Check(nj0.Any(x => x.Contains("stale") && x.Contains("risk $0.00 ")), "T-P27 pre-filter uses Max(0, qtyCode) like the other skip details: qtyCode 0 -> risk $0.00 (" + string.Join(" | ", nj0) + ")");

			// T-P8 / T-P9 / T-P15 advisory counts
			var aj = new List<string>(); var am = MP(EPortProfile.Starter, null, aj);
			am.Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "ES"), V(1, cl: "CL"), V(2, cl: "GC") });
			Check(am.Uncorr == 3, $"T-P8: ES + CL + GC -> uncorr 3 ({am.Uncorr})");
			Check(aj.Count(x => x.StartsWith("PORT advisory")) == 1 && am.config.profile == EPortProfile.Starter && Near(am.config.heatCap, 0.015), "T-P9: one advisory line, no automatic switch");
			am.Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "ES"), V(1, cl: "CL"), V(2, cl: "GC") });
			Check(aj.Count(x => x.StartsWith("PORT advisory")) == 1, "T-P9: advisory once per day");
			var bm = MP(EPortProfile.Starter); bm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "EQIDX"), V(1, cl: "EQIDX"), V(2, cl: "CL") });
			Check(bm.Uncorr == 2, "T-P8: ES + NQ (same seed) + CL -> 2");
			var pv = V(2, cl: "GC"); pv.paused = true; var stv = V(3, cl: "SI"); stv.stale = true; var npv = V(4, cl: "HG"); npv.publishes = false;
			var cm = MP(EPortProfile.Starter); cm.Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "ES"), V(1, cl: "CL"), pv, stv, npv });
			Check(cm.Uncorr == 2, "T-P8: paused / stale / non-publishing excluded");
			var lm2 = MP(EPortProfile.Starter, c => c.liveIds = new[] { "S0" }); lm2.Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "ES"), V(1, cl: "CL") });
			Check(lm2.Uncorr == 1, "T-P8: liveIds restricts live set");
			int u, u3;
			_PortMM.Counts(3, i => true, new[] { 0, 1, 1 }, new[] { "A", "B", "C" }, new double[,] { { 1, 0.1, 0.2 }, { 0.1, 1, 0.95 }, { 0.2, 0.95, 1 } }, out u, out u3);
			Check(u == 2 && u3 == 2, "T-P8: CL/GC rho >= 0.9 merged -> uncorr 2");
			var R = new double[,] { { 1, 0.1, 0.5, 0.2, 0.1 }, { 0.1, 1, 0.2, 0.35, 0.0 }, { 0.5, 0.2, 1, 0.1, 0.1 }, { 0.2, 0.35, 0.1, 1, 0.25 }, { 0.1, 0.0, 0.1, 0.25, 1 } };
			_PortMM.Counts(5, i => true, new[] { 0, 1, 2, 3, 4 }, new[] { "A", "B", "C", "D", "E" }, R, out u, out u3);
			Check(u == 5 && u3 == 3, $"T-P15: greedy rho<0.3 on a fixed matrix -> {{0,1,4}} = 3 ({u3})");
			_PortMM.Counts(5, i => i != 1, new[] { 0, 1, 2, 3, 4 }, new[] { "A", "B", "C", "D", "E" }, R, out u, out u3);
			Check(u == 4 && u3 == 3, $"T-P15: non-live skipped -> {{0,3,4}} ({u3})");
			R[0, 1] = R[1, 0] = double.NaN; _PortMM.Counts(2, i => true, new[] { 0, 1 }, new[] { "A", "B" }, R, out u, out u3);
			Check(u3 == 1, "T-P15: unknown rho counts as correlated");
			Check(_PortMM.AdvisoryLine(EPortProfile.Starter, 0.9, 3, 3).Contains("- scaled-book eligible") && _PortMM.AdvisoryLine(EPortProfile.Starter, 0.9, 3, 2).Contains("not eligible")
				&& _PortMM.AdvisoryLine(EPortProfile.Starter, 0.9, 2, 3).Contains("not eligible") && _PortMM.AdvisoryLine(EPortProfile.Starter, 0.9, 3, 3).Contains("uncorr≥3 and uncorr03≥3; switch manually"), "T-P9: eligible only when both counts >= 3");

			// PR-D review: F1 scaled-book sample, F2 rejected flag, ρ unknown + picked ids in the advisory
			string ssb = System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../samples/PortMmConfig.scaled-book.json"); w.Clear(); inf.Clear(); bool rj;
			var psb = PortMmConfigLoader.LoadFile(ssb, st, w, inf, out rj);
			Check(!rj && w.Count == 0 && psb.ToString() == sb.ToString() && Near(psb.bookVolTarget, 0.10), $"F1: samples/PortMmConfig.scaled-book.json on a Starter base equals ForProfile(ScaledBook) ({string.Join(" | ", w)})");
			w.Clear(); PortMmConfigLoader.Parse("{\"clusterCap\": 0.02}", st, w, out rj); bool rj2; PortMmConfigLoader.Parse("{\"maxPositions\": 3}", st, w, out rj2); bool rj3; PortMmConfigLoader.Parse("[1]", st, w, out rj3);
			Check(rj && !rj2 && rj3, "F2: Parse reports rejected via out flag");
			w.Clear(); string tf2 = System.IO.Path.GetTempFileName(); System.IO.File.WriteAllText(tf2, "{\"_note\": \"rejected ( text only in a comment\", \"maxPositions\": 3}");
			rc = PortMmConfigLoader.Resolve(st, EPortProfile.Starter, tf2, w, inf, out fb); System.IO.File.Delete(tf2);
			Check(!fb && rc.maxPositions == 3, "F2: fallback no longer depends on warning text");
			int uk; List<int> pk; R[0, 1] = R[1, 0] = double.NaN;
			_PortMM.Counts(3, i => true, new[] { 0, 1, 2 }, new[] { "A", "B", "C" }, R, out u, out u3, out uk, out pk);
			Check(uk == 1 && u3 == 1 && pk.SequenceEqual(new[] { 0 }), $"advisory: unknown pairs counted ({uk}, {u3})");
			string al = _PortMM.AdvisoryLine(EPortProfile.Starter, 0.9, 3, 1, 2, new[] { "S0" });
			Check(al.Contains("ρ unknown for 2 pair(s)") && al.Contains("uncorr03=1 [S0]") && al.Contains("not eligible"), "advisory line: ρ unknown + picked ids");
			Check(!_PortMM.AdvisoryLine(EPortProfile.Starter, 0.9, 3, 3, 0, new string[0]).Contains("unknown"), "advisory line: no ρ unknown note when all known");
			var ajx = new List<string>(); MP(EPortProfile.Starter, null, ajx).Decide(D0, 1000000, true, new List<PortStratView> { V(0, cl: "ES"), V(1, cl: "CL"), V(2, cl: "GC") });
			Check(ajx.Any(x => x.StartsWith("PORT advisory") && x.Contains("uncorr03=1 [S0]") && x.Contains("ρ unknown for 3 pair(s)")), "advisory: no history -> ρ unknown, picked S0");

			// T-P5 / T-P6 under both profiles (P5: same results)
			foreach (var pf in new[] { EPortProfile.Starter, EPortProfile.ScaledBook })
			{
				double[] cum = { 0 }; string L = " [" + pf + "]";
				Func<int, DateTime, EPortState, int, PortStratView> TV = (ti, td, ts, tp) => { var x = V(ti, ts, pos: tp, pnl: cum[0]); x.day = td; return x; };
				Action<_PortMM, DateTime, double> TR = (tm, td, tr) =>
				{
					tm.Decide(td, 100000000, true, new List<PortStratView> { TV(0, td, EPortState.Long, 10), V(1, cl: "o") });
					cum[0] += tr * 5000;
					tm.Decide(td, 100000000, true, new List<PortStratView> { TV(0, td, EPortState.Flat, 0), V(1, cl: "o") });
				};
				Func<_PortMM, DateTime, PortDecision[]> PR = (tm, td) => tm.Decide(td, 100000000, true, new List<PortStratView> { TV(0, td, EPortState.Armed, 0), V(1, cl: "o") });
				var t1 = MP(pf);
				TR(t1, D0, -1); Check(PR(t1, D0)[0].allowEntries, "T-P5: one loss -> allowed" + L);
				TR(t1, D0, 2); TR(t1, D0, -1); var p5 = PR(t1, D0);
				Check(!p5[0].allowEntries && p5[0].reason == "session stop" && !p5[0].forceClose && p5[1].allowEntries, "T-P5: 2 losses (winner between) -> session stop, other strategy allowed, no force-close" + L);
				Check(PR(t1, D0.AddDays(1))[0].allowEntries, "T-P5: allowed on next pm.day" + L);
				cum[0] = 0; var wj = new List<string>(); var t3 = MP(pf, null, wj);
				double rpt = PortMmConfig.ForProfile(pf).riskPerTrade;   // rev 2.9: Starter 0.01, ScaledBook 0.005
				Func<int> full = () => (int)Math.Floor(rpt * (100000000 + cum[0]) / 500 + 1e-9);
				TR(t3, D0, -2.9); Check(PR(t3, D0.AddDays(1))[0].entryContracts == full(), "T-P6: -2.9R -> full size" + L);
				TR(t3, D0.AddDays(1), -0.1); var h6 = PR(t3, D0.AddDays(2))[0];
				Check(h6.allowEntries && h6.entryContracts == (int)Math.Floor(0.5 * rpt * (100000000 + cum[0]) / 500 + 1e-9), "T-P6: -3.0R -> halved" + L);
				TR(t3, D0.AddDays(2), -3); var o6 = PR(t3, D0.AddDays(3))[0];
				Check(!o6.allowEntries && o6.reason == "weekly observe" && wj.Any(x => x.Contains("PORT observe")), "T-P6: -6R -> observe" + L);
				var r6 = PR(t3, new DateTime(2024, 3, 17))[0];
				Check(r6.allowEntries && r6.entryContracts == full(), "T-P6: next ISO week (Sunday key) -> both cleared, full size" + L);
			}
		}
		M6fCluster();
		BookPublishLogTests();
		MinOfProposedTests();
		NativeCheckTests();
		Sizer();
		AddLegsTests();
		AddLegsPolishTests();
		AddLegsReview2Tests();
		JsonZeroFloatTests();
		Console.WriteLine($"PortMMTests: {s_pass} passed, {s_fail} failed");
		Environment.Exit(s_fail == 0 ? 0 : 1);
	}
}
