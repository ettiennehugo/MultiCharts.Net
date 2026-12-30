using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

// GX spec rev 1.4 §4.14.4 and §4.14.8 item 4 (tick rounding phase 4, group 1: the A2 own-send sandbox studies). Each study sends its own stop and
// limit orders, so every order price is rounded on the orderTick() grid (MinMove / PriceScale): stop and limit entries the harder way (StopEntry /
// LimitEntry), stops and targets away from the entry (Stop / Target), and the plan runs stopsOk on BOTH the rounded structural and the rounded widened
// stop before proposeSize (tick-relative tolerance 1e-6 x tick), which gets the rounded structural and widened stops. Source checks per host, then the
// template behaviour probes (stopsOk, riskCt, sized) on the stub chart (built SandboxLib).
static partial class Program
{
	/// <summary>The rounded price sites each own-send study must keep, as they read after the change.</summary>
	static readonly Dictionary<string, string[]> OwnSendSites = new Dictionary<string, string[]>
	{
		{ "_A2_04_", new[] {
			"structural = roundPx(EPriceRole.Stop, true, Math.Max(structural, cap));",
			"double stop = roundPx(EPriceRole.Stop, true, entry - structural < floor ? entry - floor : structural);",
			"if (!stopsOk(true, entry, structural, stop)) { m_done = true; return; }",
			"m_q = entryOpen() ? proposeSize(1, entry, m_structural, stop) : 0;",
			"m_target = roundPx(EPriceRole.Target, true, entry + risk);" } },
		{ "_A2_49_", new[] {
			"double stop = widen(side > 0, entry, entry - side * Cfg.disasterR * (m_hi - m_lo));",
			"double stop = widen(side > 0, entry, entry - side * Cfg.disasterR * width);",
			"entry = roundPx(EPriceRole.StopEntry, true, m_hi + tick);",
			"entry = roundPx(EPriceRole.StopEntry, false, m_lo - tick);",
			"m_q = entryOpen() ? proposeSize(side, entry, m_structural, stop) : 0;",
			"m_q = proposeSize(side, entry, m_structural, stop);" } },
		{ "_A2_51_", new[] {
			"m_stop = roundPx(EPriceRole.Stop, pos > 0, e - Math.Sign(pos) * d);",
			"ext = roundPx(EPriceRole.Stop, pos > 0, ext);",
			"double stop = widen(side > 0, c, c - side * Cfg.disasterTr * tr);",
			"m_q = entryOpen() ? proposeSize(side, c, m_structural, stop) : 0;" } },
		{ "_A2_52_", new[] {
			"m_stop = widen(buy, entry, buy ? m_orl - orderTick() : m_orh + orderTick());",
			"m_target = roundPx(EPriceRole.Target, buy, buy ? entry + w : entry - w);" } },
		{ "_A2_54_", new[] {
			"m_stop = roundPx(EPriceRole.Stop, !up, up ? s.rthHigh + tick : s.rthLow - tick);",
			"m_stop = roundPx(EPriceRole.Stop, !up, m_stop);",
			"m_restPx = roundPx(EPriceRole.StopEntry, !up, up ? s.priorRthClose - tick : s.priorRthClose + tick);",
			"if (!stopsOk(!up, m_restPx, structural, m_stop)) { m_done = true; return; }",
			"m_restQty = proposeSize(m_side, m_restPx, m_structural, m_stop);" } },
		{ "_A2_56_", new[] {
			"m_stop = roundPx(EPriceRole.Stop, pos > 0, StrategyInfo.AvgEntryPrice);",
			"m_stop = roundPx(EPriceRole.Stop, pos > 0, pos > 0 ? m_fhL - tick : m_fhH + tick);",
			"m_stop = roundPx(EPriceRole.Stop, pos > 0, e - Math.Sign(pos) * optionalCostFloor(1) * tick);",
			"double buy = roundPx(EPriceRole.StopEntry, true, m_fhH + tick), sell = roundPx(EPriceRole.StopEntry, false, m_fhL - tick);",
			"buyOk = buyOk && stopsOk(true, buy, sell, sell); sellOk = sellOk && stopsOk(false, sell, buy, buy);",
			"proposeSize(1, buy, sell, sell)",
			"proposeSize(-1, sell, buy, buy)" } },
		{ "_A2_57_", new[] {
			"double trigger = roundPx(EPriceRole.StopEntry, true, h + tick);",
			"double planStop = widen(true, trigger, Math.Min(l, double.IsNaN(prevLow) ? l : prevLow) - tick);",
			"m_stop = Math.Max(m_stop, roundPx(EPriceRole.Stop, true, Math.Max(m_entry, trail)));",
			"m_q = proposeSize(side, entry, m_structural, stop);" } },
		{ "_A2_58_", new[] {
			"m_stop = widen(side > 0, c, c - side * Cfg.stopAtr * atr);",
			"m_q = entryOpen() ? proposeSize(side, c, m_structural, m_stop) : 0;" } },
		{ "_A2_60_", new[] {
			"m_stop = widen(buy, entry, m_stop);" } },
		{ "_A2_62_", new[] {
			"m_buyHigh = roundPx(EPriceRole.Target, true, m_runHi);",
			"m_stop = widen(true, entry, priorLo - 0.5 * atr);",
			"double limitPx = roundPx(EPriceRole.LimitEntry, true, priorLo);",
			"m_stop = widen(true, limitPx, priorLo - 0.5 * atr);",
			"(entryOpen() ? m_ll : null)?.Send(limitPx, m_q);" } },
		{ "_A2_65_", new[] {
			"m_stop = widen(buy, entry, buy ? entry - 2.5 * atr : entry + 2.5 * atr);",
			"m_q = entryOpen() ? proposeSize(buy ? 1 : -1, entry, m_structural, m_stop) : 0;" } },
		{ "_A2_66_", new[] {
			"m_stop = widen(true, entry, entry - 2.5 * atr);",
			"m_q = entryOpen() ? proposeSize(1, entry, m_structural, m_stop) : 0;" } },
		{ "_A2_67_", new[] {
			"m_stop = widen(true, entry, entry - 2 * atr);",
			"m_q = entryOpen() ? proposeSize(1, entry, m_structural, m_stop) : 0;" } },
		{ "_A2_69_", new[] {
			"double tgt = roundPx(EPriceRole.Target, pos > 0, StrategyInfo.AvgEntryPrice + Math.Sign(pos) * 2.0 * m_atrAtEntry);",
			"double stop = atr20 > 0 ? roundPx(EPriceRole.Stop, side > 0, planned - side * atr20) : double.NaN;",
			"m_q = atr20 > 0 && stopsOk(side > 0, planned, stop, stop) ? proposeSize(side, planned, stop, stop) : 0;" } },
		{ "_A2_70_", new[] {
			"m_stop = roundPx(EPriceRole.Stop, pos > 0, StrategyInfo.AvgEntryPrice - Math.Sign(pos) * m_r);",
			"double target = roundPx(EPriceRole.Target, pos > 0, referencePrice(s));",
			"double buyAt = roundPx(EPriceRole.LimitEntry, true, reference - band), sellAt = roundPx(EPriceRole.LimitEntry, false, reference + band);",
			"double lStop = widen(true, buyAt, buyAt - 2 * m * m_atr), lStructural = m_structural;",
			"double sStop = widen(false, sellAt, sellAt + 2 * m * m_atr), sStructural = m_structural;",
			"proposeSize(1, buyAt, lStructural, lStop)",
			"proposeSize(-1, sellAt, sStructural, sStop)",
			"if (!double.IsNaN(lStop)) m_lxStp.Send(lStop); if (!double.IsNaN(sStop)) m_sxStp.Send(sStop);" } },
	};

	/// <summary>The stop check (stopsOk, or the widen that runs it) and the sizing / arming call that must follow it.</summary>
	static readonly Dictionary<string, string[][]> OwnSendOrder = new Dictionary<string, string[][]>
	{
		{ "_A2_04_", new[] { new[] { "if (!stopsOk(true, entry, structural, stop))", "proposeSize(1, entry, m_structural, stop)" } } },
		{ "_A2_49_", new[] { new[] { "double stop = widen(side > 0, entry, entry - side * Cfg.disasterR * (m_hi - m_lo));", "proposeSize(side, entry, m_structural, stop)" }, new[] { "double stop = widen(side > 0, entry, entry - side * Cfg.disasterR * width);", "proposeSize(side, entry, m_structural, stop)" } } },
		{ "_A2_51_", new[] { new[] { "double stop = widen(side > 0, c, c - side * Cfg.disasterTr * tr);", "proposeSize(side, c, m_structural, stop)" } } },
		{ "_A2_52_", new[] { new[] { "m_stop = widen(buy, entry,", "sized(entry, m_stop)" } } },
		{ "_A2_54_", new[] { new[] { "if (!stopsOk(!up, m_restPx, structural, m_stop))", "proposeSize(m_side, m_restPx, m_structural, m_stop)" } } },
		{ "_A2_56_", new[] { new[] { "buyOk = buyOk && stopsOk(true, buy, sell, sell); sellOk = sellOk && stopsOk(false, sell, buy, buy);", "proposeSize(1, buy, sell, sell)" } } },
		{ "_A2_57_", new[] { new[] { "double planStop = widen(true, trigger,", "m_planStop = planStop;" } } },
		{ "_A2_58_", new[] { new[] { "m_stop = widen(side > 0, c,", "proposeSize(side, c, m_structural, m_stop)" } } },
		{ "_A2_60_", new[] { new[] { "m_stop = widen(buy, entry, m_stop);", "sized(entry, m_stop)" } } },
		{ "_A2_62_", new[] { new[] { "m_stop = widen(true, entry, priorLo", "sized(entry, m_stop)" }, new[] { "m_stop = widen(true, limitPx,", "sized(limitPx, m_stop)" } } },
		{ "_A2_65_", new[] { new[] { "m_stop = widen(buy, entry,", "proposeSize(buy ? 1 : -1, entry, m_structural, m_stop)" } } },
		{ "_A2_66_", new[] { new[] { "m_stop = widen(true, entry,", "proposeSize(1, entry, m_structural, m_stop)" } } },
		{ "_A2_67_", new[] { new[] { "m_stop = widen(true, entry,", "proposeSize(1, entry, m_structural, m_stop)" } } },
		{ "_A2_69_", new[] { new[] { "stopsOk(side > 0, planned, stop, stop)", "proposeSize(side, planned, stop, stop)" } } },
		{ "_A2_70_", new[] { new[] { "double lStop = widen(true, buyAt,", "proposeSize(1, buyAt, lStructural, lStop)" }, new[] { "double sStop = widen(false, sellAt,", "proposeSize(-1, sellAt, sStructural, sStop)" } } },
	};

	static void OwnSendTickChecks(List<string> files, string dll)
	{
		Func<string, string> find = p => files.Find(x => Path.GetFileName(x).StartsWith(p, StringComparison.Ordinal));
		string canon = Regex.Replace(Regex.Replace(MethodBody(TplCode(File.ReadAllText(find("_A2_53_"))), @"private double widen\(bool buy, double entry, double stop\)"), @"int ticks = [^\n]*\n", ""), @"\s+", " ");
		var hosts = new List<string>(OwnSendSites.Keys);
		int n = 0;
		foreach (string p in hosts)
		{
			string f = find(p);
			Check(f != null, "tick rounding phase 4 (own-send): " + p + " found");
			if (f == null) continue;
			n++;
			string code = TplCode(File.ReadAllText(f));
			Check(!code.Contains("tickSize()"), p + " §4.14.2 item 1: order prices, distances and checks use orderTick() (MinMove / PriceScale), no tickSize()");
			Check(!Regex.IsMatch(code, @"Math\.(Round|Floor|Ceiling)\([^;\n]*/\s*tick\)"), p + " §4.14.8 item 4: no local nearest / floor / ceiling order-price rounding (TickGrid via roundPx only)");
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
			foreach (string s in OwnSendSites[p]) Check(code.Contains(s), p + " §4.14.4: the order price is rounded / checked: " + s);
			foreach (string[] pr in OwnSendOrder[p])
			{
				int a = code.IndexOf(pr[0], StringComparison.Ordinal), b = a < 0 ? -1 : code.IndexOf(pr[1], a, StringComparison.Ordinal);
				Check(a > 0 && b > a, p + " §4.14.4 step 4 before step 6: " + pr[0] + " runs before " + pr[1]);
			}
			foreach (Match m in Regex.Matches(code, @"proposeSize\(([^()]|\([^()]*\))*\)"))
				Check(Regex.Matches(m.Value, ",").Count >= 3, p + " §4.14.4 step 6: every proposeSize call passes the rounded structural and widened stops: " + m.Value);
		}
		Check(n == 15, "tick rounding phase 4 (own-send, group 1): " + n + " A2 own-send studies checked");
		TemplateTickProbes(dll, hosts);
	}
}
