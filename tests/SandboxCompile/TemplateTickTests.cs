using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

// GX spec rev 1.4 / 1.4 §4.14.4 and §4.14.8 item 2 (tick rounding phase 2, catalogue templates): every catalogue template rounds its entry (StopEntry /
// LimitEntry), structural stop and widened stop (Stop role, orderTick() = MinMove / PriceScale) and runs stopsOk on BOTH the rounded structural and
// the rounded widened stop before proposeSize (tick-relative tolerance 1e-6 x tick); the target is rounded away from the entry (rev 1.4: a target 1 tick
// away is kept). Source checks per host, and behaviour probes that run each host's own stopsOk / widen / sized / arm on the stub chart (built SandboxLib).
static partial class Program
{
	static readonly string[] TplTrading = { "_A2_53_", "_AV_05_", "_AV_06_", "_AV_09_", "_AV_12_", "_DV_01_", "_DV_09_", "_DV_11_", "_DV_22_", "_KD_02_", "_KD_06_", "_KD_10_",
		"_LE_01_", "_LE_02_", "_LE_03_", "_LE_04_", "_LE_06_", "_LE_07_", "_MT_04_", "_MT_05_", "_MT_06_", "_OF_04_", "_OF_05_", "_OF_09_", "_PF_08_", "_PS_04_", "_PS_18_",
		"_SP_01_", "_SP_02_", "_SP_03_", "_SP_04_", "_SP_05_", "_SP_06_", "_SP_08_", "_SP_09_", "_SW_03_", "_TS_02_", "_TS_05_", "_VW_02_", "_YV_01_", "_YV_03_", "_YV_04_",
		"_YV_07_", "_YV_08_", "_YV_09_", "_YV_10_", "_YV_11_", "_YV_12_" };
	static readonly string[] TplOther = { "_A2_28_", "_A2_35_", "_A2_68_", "_VW_08_" };
	static readonly string[] TplJournal = { "_A2_74_", "_A2_75_", "_A2_76_", "_A2_77_", "_A2_79_", "_AV_10_", "_AV_13_", "_DV_16_", "_DV_20_", "_EX_01_", "_EX_02_", "_EX_03_",
		"_EX_04_", "_EX_05_", "_EX_06_", "_EX_07_", "_EX_08_", "_EX_09_", "_EX_10_", "_EX_11_", "_EX_12_", "_EX_13_", "_KD_01_", "_KD_03_", "_KD_04_", "_KD_07_", "_KD_09_",
		"_KD_11_", "_L2_01_", "_L2_02_", "_L2_03_", "_L2_04_", "_L2_05_", "_L2_06_", "_L2_07_", "_LE_05_", "_OF_02_", "_OF_03_", "_OF_06_", "_OF_08_", "_OF_10_", "_PF_01_",
		"_PF_02_", "_PF_04_", "_PF_05_", "_PF_06_", "_PF_07_", "_RG_01_", "_RG_02_", "_RG_04_", "_RG_05_", "_RG_06_", "_RG_08_", "_RG_09_", "_RG_10_", "_TS_07_", "_VW_07_",
		"_VX_01_", "_VX_02_", "_VX_03_", "_VX_04_", "_VX_05_", "_VX_06_", "_VX_07_", "_VX_08_", "_YV_02_", "_YV_05_", "_YV_06_" };

	/// <summary>The entry each stop / limit entry host must round (step 1), as it reads after the change.</summary>
	static readonly Dictionary<string, string[]> TplEntries = new Dictionary<string, string[]>
	{
		{ "_AV_12_", new[] { "double entry = roundPx(EPriceRole.StopEntry, false, Bars.Low[0] - orderTick());" } },
		{ "_DV_01_", new[] { "double entry = roundPx(EPriceRole.LimitEntry, buy, prior.poc);" } },
		{ "_DV_09_", new[] { "double entry = roundPx(EPriceRole.LimitEntry, up, band);" } },
		{ "_DV_11_", new[] { "m_limit = roundPx(EPriceRole.LimitEntry, !m_sell, m_sell ? vwap + sig : vwap - sig);" } },
		{ "_DV_22_", new[] { "double D = roundPx(EPriceRole.LimitEntry, false, C + (B - A));" } },
		{ "_KD_06_", new[] { "double entry = roundPx(EPriceRole.StopEntry, true, Math.Max(Bars.High[0], Bars.High[1]) + orderTick());" } },
		{ "_KD_10_", new[] { "double entry = roundPx(EPriceRole.StopEntry, true, Math.Max(Bars.High[0], Bars.High[1]) + orderTick());" } },
		{ "_MT_04_", new[] { "double entry = roundPx(EPriceRole.StopEntry, true, hi + orderTick());" } },
		{ "_MT_05_", new[] { "double entry = roundPx(EPriceRole.StopEntry, true, hi + orderTick());" } },
		{ "_MT_06_", new[] { "double entry = roundPx(EPriceRole.StopEntry, false, Bars.Low[0] - orderTick());" } },
		{ "_OF_05_", new[] { "double entry = roundPx(EPriceRole.StopEntry, false, Bars.Low[0] - orderTick());" } },
		{ "_SP_02_", new[] { "double entry = roundPx(EPriceRole.StopEntry, false, Bars.Low[0] - orderTick());" } },
		{ "_SP_04_", new[] { "double entry = roundPx(EPriceRole.StopEntry, false, Bars.Low[0] - orderTick());" } },
		{ "_SP_06_", new[] { "double entry = roundPx(EPriceRole.StopEntry, true, fhi + orderTick());" } },
		{ "_SP_08_", new[] { "double entry = roundPx(EPriceRole.StopEntry, true, barHi + orderTick());" } },
		{ "_SP_09_", new[] { "double entry = roundPx(EPriceRole.LimitEntry, buy, buy ? d.hi : d.lo);" } },
		{ "_YV_07_", new[] { "double entry = roundPx(EPriceRole.StopEntry, false, Bars.Low[0] - orderTick());" } },
		{ "_YV_08_", new[] { "double entry = roundPx(EPriceRole.LimitEntry, true, mid);" } },
		{ "_YV_11_", new[] { "double entry = roundPx(EPriceRole.StopEntry, up, up ? h5 + orderTick() : l5 - orderTick());" } },
		{ "_YV_12_", new[] { "double entry = roundPx(EPriceRole.StopEntry, !sell, sell ? bl - orderTick() : bh + orderTick());" } },
		{ "_PF_08_", new[] { "double buy = roundPx(EPriceRole.StopEntry, true, extreme(m_hi, 55, true) + tick);", "double sell = roundPx(EPriceRole.StopEntry, false, extreme(m_lo, 55, false) - tick);" } },
	};

	/// <summary>The rounding each host with its own plan code must keep (steps 2, 3 and 5).</summary>
	static readonly Dictionary<string, string[]> TplRound = new Dictionary<string, string[]>
	{
		{ "_A2_28_", new[] { "structural = roundPx(EPriceRole.Stop, m_side > 0, structural);", "widened = roundPx(EPriceRole.Stop, m_side > 0, widened);", "target = roundPx(EPriceRole.Target, longSide, target);" } },
		{ "_A2_35_", new[] { "double structural = roundPx(EPriceRole.Stop, longSide, longSide ? m_vah - 0.3 * height : m_val + 0.3 * height);", "stop = roundPx(EPriceRole.Stop, longSide, stop);",
			"double stop = roundPx(EPriceRole.Stop, longSide, longSide ? Bars.Low[0] - tick : Bars.High[0] + tick);", "target = roundPx(EPriceRole.Target, longSide, target);", "t1Price = roundPx(EPriceRole.Target, longSide, t1Price);" } },
		{ "_A2_68_", new[] { "double structural = roundPx(EPriceRole.Stop, true, runLow - tick);", "stop = roundPx(EPriceRole.Stop, true, stop);", "target = roundPx(EPriceRole.Target, true, target);" } },
		{ "_VW_08_", new[] { "double stop = roundPx(EPriceRole.Stop, side > 0, entry - side * orderTick());" } },
		{ "_PF_08_", new[] { "double s = roundPx(EPriceRole.Stop, side > 0, stop);" } },
		{ "_LE_01_", new[] { "double stop = roundPx(EPriceRole.Stop, side > 0, e - side * a);" } },
		{ "_LE_02_", new[] { "double stop = roundPx(EPriceRole.Stop, side > 0, e - side * a);" } },
		{ "_LE_03_", new[] { "double stop = roundPx(EPriceRole.Stop, side > 0, e - side * a);" } },
		{ "_LE_07_", new[] { "double stop = roundPx(EPriceRole.Stop, side > 0, e - side * a);" } },
	};

	/// <summary>Where each non-template-sizing host runs stopsOk before it sizes (the call, then the sizing call that must follow it).</summary>
	static readonly Dictionary<string, string[]> TplStopsSites = new Dictionary<string, string[]>
	{
		{ "_LE_01_", new[] { "if (!stopsOk(side > 0, e, stop, stop)) { m_q = 0; return false; }", "m_q = proposeSize(side, e, stop, stop);" } },
		{ "_LE_02_", new[] { "if (!stopsOk(side > 0, e, stop, stop)) { m_q = 0; return false; }", "m_q = proposeSize(side, e, stop, stop);" } },
		{ "_LE_03_", new[] { "if (!stopsOk(side > 0, e, stop, stop)) { m_q = 0; return false; }", "m_q = proposeSize(side, e, stop, stop);" } },
		{ "_LE_07_", new[] { "if (!stopsOk(side > 0, e, stop, stop)) { m_q = 0; return false; }", "m_q = proposeSize(side, e, stop, stop);" } },
		{ "_PF_08_", new[] { "if (!stopsOk(side > 0, entry, s, s)) return 0;", "return proposeSize(side, entry, s, s);" } },
		{ "_VW_08_", new[] { "if (!stopsOk(side > 0, entry, stop, stop)) return 0;", "return proposeSize(side, entry, stop, stop);" } },
		{ "_A2_28_", new[] { "if (!stopsOk(m_side > 0, entry, structural, widened)) { m_done = true; return; }", "if (!sized(entry, widened))" } },
		{ "_A2_35_", new[] { "if (!stopsOk(longSide, entry, structural, stop) || !ok(entry, stop, target, longSide)) { m_done = true; return; }", "if (!stopsOk(longSide, entry, stop, stop) || !ok(entry, stop, m_poc, longSide)) { m_done = true; return; }" } },
		{ "_A2_68_", new[] { "if (!stopsOk(true, entry, structural, stop)) { m_done = true; return; }", "if (!sized(entry, stop))" } },
	};

	static string TplCode(string text)
	{
		var sb = new System.Text.StringBuilder();
		foreach (string l in text.Replace("\r\n", "\n").Split('\n')) if (!l.TrimStart().StartsWith("//", StringComparison.Ordinal)) sb.Append(l).Append('\n');
		return sb.ToString();
	}

	static void TemplateTickChecks(List<string> files, string dll)
	{
		Func<string, string> find = p => files.Find(x => Path.GetFileName(x).StartsWith(p, StringComparison.Ordinal));
		var all = new List<string>(TplTrading); all.AddRange(TplOther); all.AddRange(TplJournal);
		string canon = null;
		int n = 0;
		foreach (string p in all)
		{
			string f = find(p);
			Check(f != null, "tick rounding phase 2 (templates): " + p + " found");
			if (f == null) continue;
			n++;
			string code = TplCode(File.ReadAllText(f));
			string ticks = Regex.Replace(code, @"_ProfileStats\.(Histogram|ProfileMixture)\([^\n]*", "");
			Check(!ticks.Contains("tickSize()"), p + " §4.14.2 item 1: order prices, deltas and checks use orderTick() (MinMove / PriceScale), no tickSize() outside profile binning");
			string so = MethodBody(code, @"private bool stopsOk\(bool buy, double entry, double structural, double widened\)");
			int sIdx = so.IndexOf("stopOk(buy, entry, structural, tick)", StringComparison.Ordinal), wIdx = so.IndexOf("stopOk(buy, entry, widened, tick)", StringComparison.Ordinal);
			Check(sIdx > 0 && wIdx > sIdx && so.Contains("logSkip(\"stop-beyond-entry\"") && so.Contains("risk$/ct(") && so.Contains("m_structural = structural;")
				&& so.Contains("string rule = !stopOk(buy, entry, structural, tick) ? \"structural\" : \"widened\";") && so.Contains("rule(StopOk on the rounded \" + rule + \" stop")
				&& so.Contains("risk$/ct(\" + riskCt(buy, entry, widened, bpvS) + \") structuralRisk$/ct(\" + riskCt(buy, entry, structural, bpvS) + \")"),
				p + " §4.14.4 step 4: stopsOk checks the rounded STRUCTURAL stop and the rounded widened stop; the stop-beyond-entry line names the failed rule and risk$/ct at both rounded stops (n/a with the reason)");
			Check(code.Contains("double tol = 1e-6 * tick;") && code.Contains("return buy ? stop <= entry - tick + tol : stop >= entry + tick - tol;"), p + " §4.14.4 step 4: stopOk is tick-relative (1e-6 x tick)");
			if (code.Contains("ExitMarket mkt")) Check(code.Contains("mkt.Tick = orderTick();"), p + " §4.14.2: GX gets the MinMove / PriceScale tick (mkt.Tick = orderTick())");
			if (code.Contains("private double widen("))
			{
				string w = Regex.Replace(MethodBody(code, @"private double widen\(bool buy, double entry, double stop\)"), @"int ticks = [^\n]*\n", "");
				w = Regex.Replace(w, @"\s+", " ");
				if (canon == null) canon = w;
				Check(w == canon && w.Contains("double structural = roundPx(EPriceRole.Stop, buy, stop);") && w.Contains("widened = roundPx(EPriceRole.Stop, buy, widened);")
					&& w.Contains("return stopsOk(buy, entry, structural, widened) ? widened : double.NaN;"), p + " §4.14.4 steps 2-4: the shared template widen (structural rounded, widened re-rounded, stopsOk on both)");
			}
			if (code.Contains("private bool sized("))
				Check(code.Contains("private bool sized(double entry, double stop) { if (double.IsNaN(stop)) { m_q = 0; return false; } m_q = proposeSize(entry > stop ? 1 : -1, entry, m_structural, stop); return m_q >= 1; }"),
					p + " §4.14.4 step 6: sized never sizes a NaN (refused) stop and passes the rounded structural and widened stops to proposeSize");
			if (Regex.IsMatch(code, @"bool has = Math\.Abs\(target - entry\)"))
				Check(code.Contains("target = roundPx(EPriceRole.Target, buy, target);") && code.Contains("double tk = orderTick(); bool has = Math.Abs(target - entry) >= tk - 1e-6 * tk;"),
					p + " §4.14.4 step 5: arm rounds the target away from the entry; rev 1.4: a target 1 tick away is kept");
			bool trading = Array.IndexOf(TplTrading, p) >= 0;
			if (trading)
			{
				foreach (Match m in Regex.Matches(code, @"(=|\()\s*widen\("))
				{
					int i = m.Index;
					string after = code.Substring(i, Math.Min(900, code.Length - i));
					Check(after.Contains("sized("), p + " §4.14.4: each widen() (stopsOk inside) is followed by sized(), so proposeSize sees no refused stop");
				}
			}
			string[] ents;
			if (TplEntries.TryGetValue(p, out ents)) foreach (string e in ents) Check(code.Contains(e), p + " §4.14.4 step 1: the stop / limit entry is rounded the harder way: " + e);
			string[] rnd;
			if (TplRound.TryGetValue(p, out rnd)) foreach (string e in rnd) Check(code.Contains(e), p + " §4.14.4 steps 2, 3 and 5: the plan price is rounded: " + e);
			string[] site;
			if (TplStopsSites.TryGetValue(p, out site))
			{
				int a = code.IndexOf(site[0], StringComparison.Ordinal), b = code.IndexOf(site[1], StringComparison.Ordinal);
				Check(a > 0 && b > a, p + " §4.14.4 step 4: stopsOk on the rounded structural and widened stop runs before the sizing call");
			}
		}
		Check(n == 122 - 2, "tick rounding phase 2 (templates): " + n + " template hosts checked (OF-01 is in Of01Tests; GX-00 only switches its tick)");
		string gx00 = TplCode(File.ReadAllText(find("_GX_00_")));
		Check(gx00.Contains("double tick = orderTick();") && gx00.Contains("mkt.Tick = tick;") && !gx00.Contains("tickSize()"), "GX_00 §4.14.2: the test host passes the MinMove / PriceScale tick to GX");
		TemplateTickProbes(dll, all);
	}

	static object TplMember(object o, string name)
	{
		for (Type b = o.GetType(); b != null; b = b.BaseType)
		{
			PropertyInfo pi = b.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
			if (pi != null) return pi.GetValue(o);
			FieldInfo fi = b.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
			if (fi != null) return fi.GetValue(o);
		}
		return null;
	}

	static object TplStub(Type t, double minMove, double priceScale, double bpv)
	{
		object o = NewStubStrategy(t);
		object info = FieldUp(t, "Bars").GetValue(o).GetType().GetProperty("Info").GetValue(FieldUp(t, "Bars").GetValue(o));
		Type it = info.GetType();
		it.GetProperty("MinMove").SetValue(info, minMove); it.GetProperty("PriceScale").SetValue(info, priceScale); it.GetProperty("BigPointValue").SetValue(info, bpv);
		PropertyInfo tl = t.GetProperty("TraceLevel");
		if (tl != null) tl.SetValue(o, Enum.Parse(tl.PropertyType, "Info"));
		return o;
	}

	static string TplRun(object o)
	{
		FieldInfo tf = null;
		for (Type b = o.GetType(); b != null && tf == null; b = b.BaseType) { FieldInfo f = b.GetField("m_skip", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly); if (f != null && f.FieldType.GetMethod("RunLine") != null) tf = f; }
		object tally = tf == null ? null : tf.GetValue(o);
		return tally == null ? "" : (string)tally.GetType().GetMethod("RunLine").Invoke(tally, null);
	}

	static void TemplateTickProbes(string dll, List<string> prefixes)
	{
		Assembly a = null;
		try { a = Assembly.LoadFrom(Path.GetFullPath(dll)); } catch (Exception) { }
		Check(a != null, "SandboxLib loads for the template tick probes");
		if (a == null) return;
		var byPrefix = new Dictionary<string, Type>();
		foreach (Type t in a.GetTypes())
			if (t.Namespace == "PowerLanguage.Strategy" && t.Name.Length > 7) foreach (string p in prefixes) if (t.Name.StartsWith(p, StringComparison.Ordinal)) byPrefix[p] = t;
		int probed = 0;
		foreach (string p in prefixes)
		{
			Type t;
			Check(byPrefix.TryGetValue(p, out t), p + " type found in SandboxLib (template tick probes)");
			if (t == null) continue;
			probed++;
			string err = null;
			try
			{
				// ES: MinMove 25 / PriceScale 100 = 0.25, BPV 50.
				object o = TplStub(t, 25, 100, 50);
				MethodInfo so = MethodUp(t, "stopsOk", 4);
				Func<object, bool, double, double, double, bool> S = (x, buy, e, s, w) => (bool)so.Invoke(x, new object[] { buy, e, s, w });
				Check(S(o, true, 5000, 4999.75, 4999.75) && S(o, false, 5000, 5000.25, 5000.25) && S(o, true, 5000, 4999.75, 4996.5),
					p + " stopsOk ES (0.25): a structural and a widened stop exactly 1 tick beyond the entry pass, long and short");
				Check(!S(o, true, 5000, 5000.25, 4996.5) && !S(o, true, 5000, 5000, 4996.5) && !S(o, false, 5000, 4999.75, 5003.5) && !S(o, false, 5000, 5000, 5003.5) && !S(o, true, 5000, double.NaN, 4996.5),
					p + " stopsOk ES: a STRUCTURAL stop on or across the entry (or NaN) fails although the floor-widened stop is valid, long and short (the audit case)");
				Check(!S(o, true, 5000, 4999.75, 5000) && !S(o, false, 5000, 5000.25, 4999.75), p + " stopsOk ES: a widened stop on or across the entry fails");
				Check((double)TplMember(o, "m_structural") == 5000.25 && TplRun(o).Contains("stop-beyond-entry="), p + " stopsOk records the structural stop for sized() and counts the stop-beyond-entry skip: " + TplRun(o));
				MethodInfo rc = null;
				for (Type b = t; b != null && rc == null; b = b.BaseType) rc = b.GetMethod("riskCt", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly);
				Func<bool, double, double, double, string> R = (buy, e, s, bpv) => (string)rc.Invoke(null, new object[] { buy, e, s, bpv });
				Check(R(true, 5000, 4999.75, 50) == "12.5" && R(false, 5000, 5003.5, 50) == "175" && R(true, 5000, 5000.25, 50) == "n/a: stop on or across the entry" && R(false, 5000, 5000, 50) == "n/a: stop on or across the entry"
					&& R(true, 5000, double.NaN, 50) == "n/a: no stop" && R(true, double.NaN, 4999, 50) == "n/a: no entry price" && R(true, 5000, 4999, double.NaN) == "n/a: no big point value",
					p + " skip-log rule: risk$/ct at a rounded stop (ES 1 tick = 12.5, short 14 ticks = 175), else n/a with the reason (across the entry, no stop, no entry, no BPV)");
				MethodInfo sz = MethodUp(t, "sized", 2);
				if (sz != null)
				{
					FieldUp(t, "m_q").SetValue(o, 7);
					Check(!(bool)sz.Invoke(o, new object[] { 5000.0, double.NaN }) && (int)FieldUp(t, "m_q").GetValue(o) == 0, p + " sized(entry, NaN) is false with q 0 and never reaches proposeSize");
				}
				MethodInfo arm = MethodUp(t, "arm", 6) ?? MethodUp(t, "arm", 7) ?? MethodUp(t, "arm", 5);
				if (arm != null && arm.GetParameters()[0].ParameterType == typeof(bool) && arm.GetParameters()[3].ParameterType == typeof(double))
				{
					Func<bool, double, double, double, object> A = (buy, e, s, tg) =>
					{
						ParameterInfo[] ps = arm.GetParameters(); var args = new object[ps.Length];
						for (int i = 0; i < ps.Length; i++) args[i] = i == 0 ? (object)buy : i == 1 ? e : i == 2 ? s : i == 3 ? tg : ps[i].ParameterType == typeof(string) ? "TT" : ps[i].ParameterType == typeof(int) ? (object)0 : (object)false;
						try { arm.Invoke(o, args); } catch (TargetInvocationException) { }   // exitPlan on the stub chart may refuse; GxConfig is set before it
						object cfg = TplMember(o, "GxConfig");
						return cfg;
					};
					object c1 = A(true, 5000, 4990, 5010.1);
					double v1 = (double)TplMember(c1, "FinalTargetValue");
					object c2 = A(false, 5000, 5010, 4989.9);
					double v2 = (double)TplMember(c2, "FinalTargetValue");
					object c3 = A(true, 5000, 4990, 5000.1);
					double v3 = (double)TplMember(c3, "FinalTargetValue"); string m3 = TplMember(c3, "TargetMode").ToString();
					Check(v1 == 10.25 && v2 == 10.25 && v3 == 0.25 && m3 != "None", p + " arm: the target rounds away from the entry (long 5010.1 -> 10.25 points, short 4989.9 -> 10.25), and a 0.1-point target rounds out to 1 tick and is kept (rev 1.4): " + v1 + " / " + v2 + " / " + v3 + " " + m3);
				}
				// A 0.01 tick (MinMove 1 / PriceScale 100, BPV 1, as a stock): the same code, no futures tick.
				object k = TplStub(t, 1, 100, 1);
				Check(S(k, true, 100, 99.99, 99.99) && S(k, false, 100, 100.01, 100.01) && !S(k, true, 100, 100.005, 99.9) && !S(k, false, 100, 99.995, 100.1),
					p + " stopsOk 0.01 tick: exactly 1 tick passes; a structural stop half a tick across the entry fails (long and short)");
				// A 1e-8 tick (crypto spot): the tolerance is tick-relative.
				object c = TplStub(t, 1, 100000000, 1);
				Check(S(c, true, 1, 0.99999999, 0.99999999) && !S(c, true, 1, 0.9999999905, 0.99999999) && !S(c, false, 1, 1.0000000095, 1.00000001), p + " stopsOk 1e-8 tick: 1 tick passes; 0.95 tick fails, long and short (tick-relative 1e-6 x tick; an absolute 1e-9 would pass it)");
			}
			catch (TargetInvocationException e) { err = e.InnerException.GetType().Name + ": " + e.InnerException.Message; }
			catch (Exception e) { err = e.GetType().Name + ": " + e.Message; }
			Check(err == null, p + " template tick probes ran: " + (err ?? "ok"));
		}
		Check(probed == prefixes.Count, "template tick probes: " + probed + " hosts");
	}
}
