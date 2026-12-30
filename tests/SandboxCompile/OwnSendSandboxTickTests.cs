using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

// GX spec rev 1.4 §4.14.4 and §4.14.8 item 4 (tick rounding phase 4, group 2: the other 12 own-send sandbox studies, AV-08, DV-02, DV-08, DV-15, MT-01,
// MT-02, OF-07, PS-05, SW-02, TS-01, TS-03, VW-05). Each study sends its own stop and limit orders, so every order price is rounded on the orderTick() grid
// (MinMove / PriceScale): stop and limit entries the harder way (StopEntry / LimitEntry), stops and targets away from the entry (Stop / Target), and the
// plan runs stopsOk on BOTH the rounded structural and the rounded widened stop before proposeSize (tick-relative tolerance 1e-6 x tick), which gets the
// rounded structural and widened stops. Source checks per host, then the template behaviour probes (stopsOk, riskCt, sized) on the stub chart (built SandboxLib).
static partial class Program
{
	/// <summary>The rounded price sites each own-send study must keep, as they read after the change.</summary>
	static readonly Dictionary<string, string[]> OwnSendSandboxSites = new Dictionary<string, string[]>
	{
		{ "_AV_08_", new[] {
			"double structural = roundPx(EPriceRole.Stop, side > 0, c - side * Cfg.stopTicks * orderTick());",
			"if (!stopsOk(side > 0, c, structural, structural)) return;",
			"proposeSize(side, c, m_structural, m_stop)" } },
		{ "_DV_02_", new[] {
			"double entryPx = roundPx(EPriceRole.LimitEntry, side > 0, m_level);",
			"double stopPx = widen(side > 0, entryPx, entryPx - side * m_br);",
			"m_lxStp.Send(roundPx(EPriceRole.Stop, true, e - m_sd)); m_lxLmt.Send(roundPx(EPriceRole.Target, true, e + m_br));",
			"m_sxStp.Send(roundPx(EPriceRole.Stop, false, e + m_sd)); m_sxLmt.Send(roundPx(EPriceRole.Target, false, e - m_br));",
			"?.Send(m_entryPx, m_q)",
			"m_q = proposeSize(side, entry, m_armStructural, stop);",
			"m_armStructural = m_structural;" } },
		{ "_DV_08_", new[] {
			"double entryPx = roundPx(EPriceRole.LimitEntry, true, lv.price);",
			"double stopPx = widen(true, entryPx, entryPx - br);",
			"m_lxStp.Send(roundPx(EPriceRole.Stop, true, e - m_sd)); m_lxLmt.Send(roundPx(EPriceRole.Target, true, e + m_br));",
			"m_q = proposeSize(side, entry, m_armStructural, stop);",
			"m_armStructural = m_structural;" } },
		{ "_DV_15_", new[] {
			"double entry = roundPx(EPriceRole.LimitEntry, side > 0, m_ema);",
			"double stop = widen(side > 0, entry, entry - side * bracketFrac() * DailyContext.Atr20d);",
			"int q = proposeSize(side, entry, m_structural, stop);",
			"m_target = roundPx(EPriceRole.Target, side > 0, entry + side * d);" } },
		{ "_MT_01_", new[] {
			"trig = roundPx(EPriceRole.StopEntry, true, BarsOfData(2).High[0] + tick);",
			"double stop = widen(true, trig, hl.price - tick);",
			"m_target = roundPx(EPriceRole.Target, true, sh.price);",
			"m_q = proposeSize(side, entry, m_armStructural, stop);",
			"m_armStructural = m_structural;" } },
		{ "_MT_02_", new[] {
			"double structural = roundPx(EPriceRole.Stop, true, m_vah - Cfg.stopHeight * m_height); m_target = roundPx(EPriceRole.Target, true, m_vah + Cfg.targetHeight * m_height);",
			"m_stop = widen(true, Bars.Close[0], structural);",
			"proposeSize(1, Bars.Close[0], m_structural, m_stop)" } },
		{ "_OF_07_", new[] {
			"double stop = widen(side > 0, c, (h + l) / 2);",
			"proposeSize(side, c, m_structural, stop)",
			"m_target = roundPx(EPriceRole.Target, side > 0, c + side * Cfg.targetR * r);" } },
		{ "_PS_05_", new[] {
			"double trig = roundPx(EPriceRole.StopEntry, m_side > 0,",
			"double stop = widen(m_side > 0, trig, m_side < 0 ? s.rthHigh + tick : s.rthLow - tick);",
			"m_poc = roundPx(EPriceRole.Target, m_side > 0, m_poc);",
			"m_q = proposeSize(side, entry, m_armStructural, m_stop);",
			"m_armStructural = m_structural;" } },
		{ "_SW_02_", new[] {
			"double stop = widen(true, c, c - Cfg.disasterAtr * atr);",
			"m_q = proposeSize(1, c, m_structural, stop);" } },
		{ "_TS_01_", new[] {
			"double structural = roundPx(EPriceRole.Stop, true, planned - Cfg.disasterAtr * atr);",
			"m_stop = roundPx(EPriceRole.Stop, true, planned - structural < m_floorTicks * tick ? planned - m_floorTicks * tick : structural);",
			"if (!stopsOk(true, planned, structural, m_stop)) { m_stop = double.NaN; return; }",
			"proposeSize(1, planned, m_structural, m_stop)" } },
		{ "_TS_03_", new[] {
			"double stop = widen(side > 0, entry, entry - side * atr);",
			"proposeSize(side, entry, m_structural, stop)" } },
		{ "_VW_05_", new[] {
			"double stop = widen(a > 0, px, px - a * atr);",
			"proposeSize(a, px, m_structural, stop)" } },
	};

	/// <summary>The stop check (stopsOk, or the widen that runs it) and the sizing call or the armed stop it must precede.</summary>
	static readonly Dictionary<string, string[][]> OwnSendSandboxOrder = new Dictionary<string, string[][]>
	{
		{ "_AV_08_", new[] { new[] { "if (!stopsOk(side > 0, c, structural, structural))", "proposeSize(side, c, m_structural, m_stop)" } } },
		{ "_DV_02_", new[] { new[] { "double stopPx = widen(side > 0, entryPx,", "m_sd = Math.Abs(entryPx - stopPx);" } } },
		{ "_DV_08_", new[] { new[] { "double stopPx = widen(true, entryPx,", "m_sd = entryPx - stopPx;" } } },
		{ "_DV_15_", new[] { new[] { "double stop = widen(side > 0, entry,", "proposeSize(side, entry, m_structural, stop)" } } },
		{ "_MT_01_", new[] { new[] { "double stop = widen(true, trig,", "m_trigger = trig; m_stop = stop;" } } },
		{ "_MT_02_", new[] { new[] { "m_stop = widen(true, Bars.Close[0], structural);", "proposeSize(1, Bars.Close[0], m_structural, m_stop)" } } },
		{ "_OF_07_", new[] { new[] { "double stop = widen(side > 0, c,", "proposeSize(side, c, m_structural, stop)" } } },
		{ "_PS_05_", new[] { new[] { "double stop = widen(m_side > 0, trig,", "m_trigger = trig; m_stop = stop;" } } },
		{ "_SW_02_", new[] { new[] { "double stop = widen(true, c,", "proposeSize(1, c, m_structural, stop)" } } },
		{ "_TS_01_", new[] { new[] { "if (!stopsOk(true, planned, structural, m_stop))", "proposeSize(1, planned, m_structural, m_stop)" } } },
		{ "_TS_03_", new[] { new[] { "double stop = widen(side > 0, entry,", "proposeSize(side, entry, m_structural, stop)" } } },
		{ "_VW_05_", new[] { new[] { "double stop = widen(a > 0, px,", "proposeSize(a, px, m_structural, stop)" } } },
	};

	static void OwnSendSandboxTickChecks(List<string> files, string dll)
	{
		Func<string, string> find = p => files.Find(x => Path.GetFileName(x).StartsWith(p, StringComparison.Ordinal));
		string canon = Regex.Replace(Regex.Replace(MethodBody(TplCode(File.ReadAllText(find("_A2_53_"))), @"private double widen\(bool buy, double entry, double stop\)"), @"int ticks = [^\n]*\n", ""), @"\s+", " ");
		var hosts = new List<string>(OwnSendSandboxSites.Keys);
		int n = 0;
		foreach (string p in hosts)
		{
			string f = find(p);
			Check(f != null, "tick rounding phase 4 (own-send, group 2): " + p + " found");
			if (f == null) continue;
			n++;
			string code = TplCode(File.ReadAllText(f));
			Check(!code.Contains("tickSize()"), p + " §4.14.2 item 1: order prices, distances and checks use orderTick() (MinMove / PriceScale), no tickSize()");
			Check(!Regex.IsMatch(code, @"Math\.(Round|Floor|Ceiling)\([^;\n]*/\s*tick\)\s*\*\s*tick"), p + " §4.14.8 item 4: no local nearest / floor / ceiling order-price rounding (TickGrid via roundPx only; an integer anchor id such as DV-15's is not a price)");
			string so = MethodBody(code, @"private bool stopsOk\(bool buy, double entry, double structural, double widened\)");
			int sIdx = so.IndexOf("stopOk(buy, entry, structural, tick)", StringComparison.Ordinal), wIdx = so.IndexOf("stopOk(buy, entry, widened, tick)", StringComparison.Ordinal);
			Check(sIdx > 0 && wIdx > sIdx && so.Contains("logSkip(\"stop-beyond-entry\"") && so.Contains("m_structural = structural;") && so.Contains("rule(StopOk on the rounded \" + rule + \" stop")
				&& so.Contains("risk$/ct(\" + riskCt(buy, entry, widened, bpvS) + \") structuralRisk$/ct(\" + riskCt(buy, entry, structural, bpvS) + \")"),
				p + " §4.14.4 step 4: stopsOk checks the rounded structural and widened stops; the stop-beyond-entry line names the failed rule and risk$/ct at both (n/a with the reason)");
			Check(code.Contains("double tol = 1e-6 * tick;") && code.Contains("return buy ? stop <= entry - tick + tol : stop >= entry + tick - tol;"), p + " §4.14.4 step 4: stopOk is tick-relative (1e-6 x tick)");
			if (code.Contains("private double widen("))
			{
				string w = Regex.Replace(Regex.Replace(MethodBody(code, @"private double widen\(bool buy, double entry, double stop\)"), @"int ticks = [^\n]*\n", ""), @"\s+", " ");
				Check(w == canon, p + " §4.14.4 steps 2-4: the template widen (structural rounded, widened to the cost floor and re-rounded, stopsOk on both), the same text as the catalogue templates");
			}
			if (code.Contains("private bool sized("))
				Check(code.Contains("private bool sized(double entry, double stop) { if (double.IsNaN(stop)) { m_q = 0; return false; } m_q = proposeSize(entry > stop ? 1 : -1, entry, m_structural, stop); return m_q >= 1; }"),
					p + " §4.14.4 step 6: sized never sizes a NaN (refused) stop and passes the rounded structural and widened stops");
			foreach (string s in OwnSendSandboxSites[p]) Check(code.Contains(s), p + " §4.14.4: the order price is rounded / checked: " + s);
			foreach (string[] pr in OwnSendSandboxOrder[p])
			{
				int a = code.IndexOf(pr[0], StringComparison.Ordinal), b = a < 0 ? -1 : code.IndexOf(pr[1], a, StringComparison.Ordinal);
				Check(a > 0 && b > a, p + " §4.14.4 step 4 before step 6: " + pr[0] + " runs before " + pr[1]);
			}
			foreach (Match m in Regex.Matches(code, @"proposeSize\(([^()]|\([^()]*\))*\)"))
				Check(Regex.Matches(m.Value, ",").Count >= 3, p + " §4.14.4 step 6: every proposeSize call passes the rounded structural and widened stops: " + m.Value);
		}
		Check(n == 12, "tick rounding phase 4 (own-send, group 2): " + n + " sandbox own-send studies checked");
		TemplateTickProbes(dll, hosts);
	}
}
