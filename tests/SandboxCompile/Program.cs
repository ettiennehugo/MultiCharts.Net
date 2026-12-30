using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

// Naming and header checks. The semantic C# 7.3 compile is Generated/SandboxLib.csproj,
// built before this program starts (see SandboxCompile.csproj). It compiles _CustomSignal,
// the volume-profile bases, the engines, and every sandbox strategy against McStubs.
// A type error fails that build, so this process only runs after the semantic compile succeeds.
static partial class Program
{
	static int s_pass, s_fail;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }

	static readonly string[] Header =
	{
		"// ## 1. Identity", "// ## 2. Provenance", "// ## 3. Hypothesis", "// ## 4. Trade walkthrough",
		"// ## 5. Timing", "// ## 6. Position and re-entry", "// ## 7. Instruments", "// ## 8. Data",
		"// ## 9. Entry and filters", "// ## 10. Position sizing and risk", "// ## 11. Orders, execution, and costs",
		"// ## 12. Trade management", "// ## 13. Exits", "// ## 14. Regimes", "// ## 15. Dependencies",
		"// ## 16. Pitfalls", "// ## 17. Parameters", "// ## 18. Acceptance policy", "// ## 19. Validation",
		"// ## 20. Edge monitoring", "// ## 21. Log diagnostics", "// ## 22. Notes",
	};

	static readonly HashSet<string> OriginalTen = new HashSet<string>(StringComparer.Ordinal)
	{
		"_A2_49_MiddayBreakout.Strategy.CS", "_A2_56_FirstHourBreak.Strategy.CS", "_A2_69_KaufmanThreeDay.Strategy.CS",
		"_A2_70_OpenFadeHvGate.Strategy.CS", "_AV_08_PeriodAvwapLayer.Strategy.CS", "_DV_15_EmaVwapPullback.Strategy.CS",
		"_SW_02_SwingPullback.Strategy.CS", "_TS_01_EuropeanOpenDrift.Strategy.CS", "_TS_03_CloseDrift.Strategy.CS",
		"_VW_05_LateDayVwap.Strategy.CS",
	};

	static int Main()
	{
		string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
		string sandbox = Path.Combine(root, "sandbox");
		var files = new List<string>(Directory.GetFiles(sandbox, "_*.Strategy.CS"));
		files.Sort(StringComparer.Ordinal);
		Check(files.Count >= 30, "sandbox strategies found: " + files.Count);
		var nameRx = new Regex(@"^_[A-Z][A-Z0-9]*_[0-9]{2}_[A-Z][A-Za-z0-9]*\.Strategy\.CS$", RegexOptions.CultureInvariant);
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string text = File.ReadAllText(path);
			Check(nameRx.IsMatch(name), "file name " + name);
			string stem = name.Substring(0, name.Length - ".Strategy.CS".Length);
			string code = Regex.Replace(text, @"//[^\n]*", "");
			var classes = new List<string>();
			foreach (Match m in Regex.Matches(code, @"\bpublic\s+class\s+(_\w+)")) classes.Add(m.Groups[1].Value);
			Check(classes.Count == 1 && classes[0] == stem, name + " class " + string.Join(",", classes.ToArray()));
			int at = -1; bool order = true;
			foreach (string h in Header)
			{
				int i = text.IndexOf(h, StringComparison.Ordinal);
				if (i < 0 || i <= at) { order = false; break; }
				at = i;
			}
			Check(order, name + " has the 22 header sections in order");
			if (!OriginalTen.Contains(name))
				Check(text.IndexOf("IOGMode.Disabled", StringComparison.Ordinal) >= 0, name + " sets IOGMode.Disabled");
		}
		var bodies = new Dictionary<string, string>(StringComparer.Ordinal);
		int dup = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			if (OriginalTen.Contains(name)) continue;
			string key = CalcBarKey(File.ReadAllText(path));
			if (key.Length < 40) continue;
			string prior;
			if (bodies.TryGetValue(key, out prior))
			{
				dup++;
				Console.WriteLine("FAIL duplicate CalcBar " + name + " == " + prior);
			}
			else bodies[key] = name;
		}
		Check(dup == 0, "CalcBar bodies are unique apart from names, string literals and numeric literals (" + dup + " duplicates)");
		ConfigChecks(files);
		LookbackChecks(files);
		OwnSourceChecks(files);
		BookChecks(files);
		BookOrderChecks(files);
		BugfixBatchChecks(files);
		AtrRollChecks(files);
		RollTableChecks(files);
		CalendarKeyChecks(files);
		EarlyFlatChecks(files);
		RuntimeFlatChecks(root);
		HoldChecks(files);
		FillBarUnarmedChecks(files, root);
		GateSourceChecks(files);
		GateWiringChecks(files);
		GateRuleProbes(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Generated", "bin", "Release", "net8.0", "SandboxLib.dll"));
		SkipLogChecks(files, root);
		SkipLogProbes(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Generated", "bin", "Release", "net8.0", "SandboxLib.dll"));
		SizerMigrationChecks(files);
		CostFloorChecks(files, root);
		SizerMigrationProbes(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Generated", "bin", "Release", "net8.0", "SandboxLib.dll"));
		TemplateTickChecks(files, Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Generated", "bin", "Release", "net8.0", "SandboxLib.dll"));
		OwnSendTickChecks(files, Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Generated", "bin", "Release", "net8.0", "SandboxLib.dll"));

		Console.WriteLine("SandboxCompile: semantic compile succeeded; " + s_pass + " checks passed, " + s_fail + " failed");
		return s_fail == 0 ? 0 : 1;
	}

	// Studies whose session-profile reads are left on MC's Volume Profile on purpose (header says so, or the source is mixed).
	static readonly HashSet<string> McProfileByDesign = new HashSet<string>(StringComparer.Ordinal)
	{
		"_A2_45_SinglePrintShelf.Strategy.CS", "_SW_02_SwingPullback.Strategy.CS",
	};

	// Batch-1 defect classes: a feature is queried but Create never turns its source on, so the query returns null and the
	// study never trades. The default-off hostGate arms are excluded (see the batch-1 PR). The config may sit in a sandbox
	// parent class (A2-15 extends PS-01, MT-03 extends PS-08), so the parent's text is included.
	static void ConfigChecks(List<string> files)
	{
		var text = new Dictionary<string, string>(StringComparer.Ordinal);
		var parent = new Dictionary<string, string>(StringComparer.Ordinal);
		var byClass = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			text[name] = code;
			Match m = Regex.Match(code, @"\bpublic\s+class\s+(_\w+)\s*:\s*(_\w+)");
			if (m.Success) { byClass[m.Groups[1].Value] = name; parent[name] = m.Groups[2].Value; }
		}
		// The Own RTH source only reaches Composite / IsBalanced / BalanceRange through the migrationProfiles hook (the futures
		// base override). The base default is the unchanged MC read, so production studies are not affected.
		string vpBase = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(files[0])), "_VolumeProfileBase.Strategy.CS"));
		foreach (string api in new[] { "public VpExtra Composite(int stream, int n)", "public bool IsBalanced(int stream, int n", "public bool BalanceRange(int stream, int n" })
		{
			int at = vpBase.IndexOf(api, StringComparison.Ordinal);
			int next = at < 0 ? -1 : vpBase.IndexOf("public ", at + api.Length, StringComparison.Ordinal);
			string body = at < 0 ? "" : vpBase.Substring(at, (next < 0 ? vpBase.Length : next) - at);
			Check(body.Contains("migrationProfiles(stream, n)") && !body.Contains("RecentCompletedProfiles("), api + " reads completed profiles through migrationProfiles");
		}
		var ownRx = new Regex(@"DevelopingSource\s*=\s*EDevelopingSource\.Own");
		var rthRx = new Regex(@"OwnProfileWindow\s*=\s*EOwnProfileWindow\.Rth");
		var rangeOnRx = new Regex(@"(RangeProfiles|ProfileStats)\.enabled\s*=\s*true");
		var priorRx = new Regex(@"\b(PriorRthProfile|RthProfile)\s*\(\s*\)");
		var compRx = new Regex(@"\b(Composite|IsBalanced|BalanceRange|ValueMigrationScore|ValueMigrationState)\s*\(\s*1\b");
		var rangeRx = new Regex(@"\b(RangeProfile|RangeProfileAfter|RangeProfileBars|OpenRange|SessionBars)\s*\(");
		foreach (string name in text.Keys)
		{
			string own = WithoutMethod(text[name], "hostGate");
			string chain = text[name];
			string p;
			string cur = name;
			int guard = 0;
			while (parent.TryGetValue(cur, out p) && byClass.ContainsKey(p) && guard++ < 5) { cur = byClass[p]; chain += text[cur]; }
			bool ownRth = ownRx.IsMatch(chain) && rthRx.IsMatch(chain);
			if (priorRx.IsMatch(own))
				Check(ownRth, name + " reads PriorRthProfile/RthProfile and sets DevelopingSource = Own and OwnProfileWindow = Rth");
			if (compRx.IsMatch(own) && !McProfileByDesign.Contains(name))
				Check(ownRth, name + " reads Composite/IsBalanced/ValueMigrationScore on Data1 and sets the Own RTH profile source");
			if (rangeRx.IsMatch(own))
				Check(rangeOnRx.IsMatch(chain), name + " queries a range profile and enables RangeProfiles (or ProfileStats)");
		}
	}

	// Every study with a Gate input turns on what the gate reads at the top of StartCalc, and its hostGate reads that data
	// behind a try/null check that blocks with a once-per-day Warning instead of dereferencing it (PS-01's Trend arm did).
	static void GateSourceChecks(List<string> files)
	{
		int hosts = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			bool migrated = Regex.IsMatch(code, @"\[Input\]\s*public\s+EEntryGate\s+Gate\b");   // T-SR2 (#159 batches): the shared EEntryGate home
			if (!migrated && !Regex.IsMatch(code, @"\[Input\]\s*public\s+ESandboxGate\s+Gate\b")) continue;
			hosts++;
			string start = MethodBody(code, @"void\s+StartCalc\s*\(\s*\)");
			if (migrated && !code.Contains("private void applyGateNeeds()"))
			{
				// T-SR2: the base's entryGateNeeds / entryGateAllows carry the needs, the guarded reads, the once-per-day Warning and the skip log.
				int egn = start.IndexOf("entryGateNeeds(Gate, false);", StringComparison.Ordinal), eb = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
				Check(egn >= 0 && eb > egn, name + " (T-SR2) calls entryGateNeeds(Gate, false) in StartCalc before base.StartCalc");
				string hg = MethodBody(code, @"bool\s+hostGate\s*\(\s*bool\s+buy\s*\)");
				Check(hg.Contains("return entryGateAllows(Gate, buy);") && !code.Contains("_EntryGates.") && !code.Contains("void gateWarn("), name + " (T-SR2) hostGate returns entryGateAllows(Gate, buy); no private gate reads or gateWarn");
				continue;
			}
			int apply = start.IndexOf("applyGateNeeds();", StringComparison.Ordinal);
			int bse = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
			Check(apply >= 0 && bse > apply, name + " applies the gate's needs in StartCalc before base.StartCalc");
			string needs = MethodBody(code, @"void\s+applyGateNeeds\s*\(\s*\)");
			if (migrated) Check(needs.Contains("entryGateNeeds(Gate, true);"), name + " (T-SR2, own gate arms) applyGateNeeds calls entryGateNeeds(Gate, true)");
			else Check(needs.Contains("_EntryGates.GateNeeds((EEntryGate)(int)Gate,") && needs.Contains("NeedsDaily = true") && needs.Contains("DvpConfig.enabled = true")
				&& needs.Contains("OwnProfileWindow = EOwnProfileWindow.Rth") && needs.Contains("NeedsDaily = false"), name + " applyGateNeeds turns on (and restores) Own RTH, daily and DVP from GateNeeds");
			string gate = MethodBody(code, @"bool\s+hostGate\s*\(\s*bool\s+buy\s*\)");
			Check(gate.Length > 0 && gate.Contains("try") && gate.Contains("catch (Exception") && gate.Contains("gateWarn(") && !Regex.IsMatch(gate, @"\bDailyContext\s*\."),
				name + " hostGate guards its reads (try, no DailyContext dereference, Warning on not ready)");
			// ValueMigration readiness (Analyst PS-23 parity): the host reads the prior RTH profile only when it exists, asks GateNotReady first and
			// blocks on a non-null reason before it ever calls GateAllows, so a missing profile cannot reach an allow.
			int iPrior = gate.IndexOf("PriorRthProfile()", StringComparison.Ordinal), iNr = gate.IndexOf("_EntryGates.GateNotReady(", StringComparison.Ordinal), iBlock = gate.IndexOf("if (notReady != null)", StringComparison.Ordinal), iAllow = gate.IndexOf("_EntryGates.GateAllows(", StringComparison.Ordinal);
			bool inlineVm = Regex.IsMatch(gate, @"prior\s*==\s*null\s*\|\|\s*!\(prior\.poc\s*>\s*0\)\)\s*notReady\s*=");   // PS-01 keeps its own per-gate arms; its ValueMigration arm blocks the same way
			Check(inlineVm || iPrior >= 0 && Regex.IsMatch(gate, @"prior\s*!=\s*null\)\s*poc\s*=\s*prior\.poc") && iNr > iPrior && iBlock > iNr && iAllow > iBlock && Regex.IsMatch(gate.Substring(iBlock, iAllow - iBlock), @"gateWarn\(notReady\);\s*(logGateSkip\([^;]*\);\s*)?return false;"),
				name + " hostGate: ValueMigration poc from PriorRthProfile (null stays NaN), GateNotReady blocks before GateAllows");
			string warn = MethodBody(code, @"void\s+gateWarn\s*\(\s*string\s+why\s*\)");
			Check(warn.Contains("m_gateWarnDay") && warn.Contains("ETraceLevel.Warning"), name + " gateWarn is a Warning once per day");
		}
		Check(hosts >= 51, "gate hosts found: " + hosts);   // 51: PS-17 (spec 51 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 52. 52: SW-04 (spec 52 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 53. 53: DV-07 (spec 53 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 54. 54: PS-14 (spec 50 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 55. 55: DV-06 (spec 48 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 56. 56: AV-04 (spec 47 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 57. 57: AV-03 (spec 46 Rev 1.3 section 12) drops Gate / hostGate for entryOpen(), -1 on main 58. 58: VW-04 (spec 45 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 59. 59: AV-07 (spec 44 Rev 1.2 section 12) drops Gate / hostGate for entryOpen(), -1 on main 60. 60: PS-11 (spec 43 Rev 1.2) delta -1 on main 61. 61: SP-07 (spec 40 Rev 1.1 section 12) also drops Gate / hostGate for entryOpen(). 62: PS-23 (spec 39 Rev 1.1 section 12) also drops Gate / hostGate for entryOpen(). 63: A2-32. 64: A2-11. 65: SW-06. 66: VW-06. 67: SW-05. 68: PS-03. 69: PS-16. 70: PS-10. 71: PS-15. 72: A2-46. 73: A2-45. 74: SW-01. 75: VW-03. 76: PS-20. 77: PS-02..PS-09
	}

	// Owner (2026-11-16): every gate study calls its gate before every entry order, side-aware, so a blocked gate skips the
	// entry. Each Send on an order created with EOrderAction.Buy / SellShort must sit directly behind if (hostGate(true / false)).
	static void GateWiringChecks(List<string> files)
	{
		var entryRx = new Regex(@"(\w+)\s*=\s*OrderCreator\.\w+\(\s*new\s+SOrderParameters\([^;]*?EOrderAction\.(Buy|SellShort)\)");
		int hosts = 0, sends = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			if (!Regex.IsMatch(code, @"bool\s+hostGate\s*\(\s*bool\s+buy\s*\)")) continue;
			hosts++;
			var side = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (Match m in entryRx.Matches(code)) side[m.Groups[1].Value] = m.Groups[2].Value == "Buy" ? "true" : "false";
			Check(side.Count > 0, name + " has entry orders for the gate to guard");
			int bad = 0, n = 0;
			foreach (var kv in side)
				foreach (Match s in Regex.Matches(code, @"(?<![\w.])" + Regex.Escape(kv.Key) + @"\.Send\("))
				{
					n++;
					string before = code.Substring(0, s.Index).TrimEnd();
					if (!before.EndsWith("if (hostGate(" + kv.Value + "))", StringComparison.Ordinal)) { bad++; Console.WriteLine("  ungated entry " + name + ": " + kv.Key + ".Send"); }
				}
			sends += n;
			Check(n > 0 && bad == 0, name + " calls hostGate(" + string.Join("/", new List<string>(side.Values).ToArray()) + ") before each of its " + n + " entry order calls");
		}
		// 84: PS-19..PS-09; 83: PS-20; 82: VW-03; 81: SW-01; 80: A2-45; 79: A2-46; 78: PS-15; 77: PS-10; 76: PS-16; 75: PS-03; 74: SW-05; 73: VW-06; 72: SW-06; 71: A2-11; 70: A2-32; 69: PS-23; 68: SP-07 (spec 40 Rev 1.1 section 12) also sends through entryOpen(), no hostGate(bool)
		Check(hosts >= 58, "gate hosts wired: " + hosts + " (entry calls " + sends + ")");   // 58: PS-17 (spec 51 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 59. 59: SW-04 (spec 52 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 60. 60: DV-07 (spec 53 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 61. 61: PS-14 (spec 50 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 62. 62: DV-06 (spec 48 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 63. 63: AV-04 (spec 47 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 64. 64: AV-03 (spec 46 Rev 1.3) sends through entryOpen(), no hostGate(bool), -1 on main 65. 65: VW-04 (spec 45 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 66. 66: AV-07 (spec 44 Rev 1.2) sends through entryOpen(), no hostGate(bool), -1 on main 67. 67: PS-11 (spec 43 Rev 1.2) delta -1 on main 68; PS-11 sends through entryOpen(), no hostGate(bool)
	}

	// Coder 2026-11-22 (owner rule: one attempt per anchor per day). RestingEntry.Step only sees a fill if it runs on the
	// bar the position opens. A position early-return before sandboxBook() hid every fill, so after a same-day exit the book
	// resent the old entry. Every study with a resting book calls sandboxBook() in CalcBar before any position early-return.
	static readonly Regex PosGateRx = new Regex(@"if\s*\((?:[^;{()]|\([^;{()]*\))*(?:StrategyInfo\.MarketPosition|\bpos)\s*(?:!=|>|<)\s*0");
	static void BookOrderChecks(List<string> files)
	{
		int books = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			if (OriginalTen.Contains(name)) continue;
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			if (!code.Contains("m_resting.Step(") || !Regex.IsMatch(code, @"\bm_resting\.On\s*=\s*true")) continue;
			string calc = WithoutMethod(MethodBody(code, @"void\s+CalcBar\s*\(\s*\)"), "sendExits");   // a local exit function is not a return
			if (calc.Length == 0) continue;
			books++;
			int book = calc.IndexOf("sandboxBook()", StringComparison.Ordinal);
			Match gate = PosGateRx.Match(calc);
			Check(book >= 0 && (!gate.Success || book < gate.Index), name + " calls sandboxBook() in CalcBar before any position early-return");
		}
		Check(books >= 20, "resting-book studies checked for sandboxBook order: " + books);   // 20: PS-17 (spec 51 Rev 1.2) drops sandboxBook (m_resting.On = true) for a direct working-stop lifecycle, -1 on main 21. 21: DV-07 (spec 53 Rev 1.2) drops sandboxBook for a direct pending-limit lifecycle, -1 on main 22. 22: DV-06 (spec 48 Rev 1.2) drops sandboxBook for a direct resting-limit lifecycle, -1 on main 23. 23: VW-04 (spec 45 Rev 1.2) drops sandboxBook for a direct pending-stop lifecycle, -1 on main 24. 24: PS-11 (spec 43 Rev 1.2) delta -1 on main 25; PS-11 drops sandboxBook for a direct pending-stop lifecycle. 25: SP-07 (spec 40 Rev 1.1) drops sandboxBook. 26: PS-23. 27: VW-06 (spec 31 Rev 1.3 section 12) also re-sends its pending stop directly. 28: PS-03. 29: PS-10. 30: PS-20. 31: AV-02..PS-09
	}

	// Coder 2026-11-22 (bugfix batch on #147): pins for each fix so a later edit cannot quietly undo it.
	static void BugfixBatchChecks(List<string> files)
	{
		var src = new Dictionary<string, string>();
		var raw = new Dictionary<string, string>();
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			Match m = Regex.Match(name, @"^_([A-Z0-9]+_[0-9]+)_");
			if (!m.Success) continue;
			string text = File.ReadAllText(path);
			raw[m.Groups[1].Value] = text;
			src[m.Groups[1].Value] = Regex.Replace(text, @"//[^\n]*", "");
		}
		Func<string, string> code = k => src.ContainsKey(k) ? src[k] : "";
		// Data2 = native timeframe: these read closed Data2 bars.
		foreach (string k in new[] { "YV_12", "A2_76", "A2_79", "SP_08", "DV_11", "A2_04" })
			Check(code(k).Contains("HtfClosedBar(2,"), k + " reads closed Data2 bars (HtfClosedBar(2, ...))");
		Check(Regex.IsMatch(code("YV_12"), @"atr14\s*=\s*nativeAtr\(14\)") && Regex.IsMatch(code("YV_12"), @"span\s*>=\s*1\.0\s*\*\s*atr14"), "YV_12 signal bar range >= 1.0 x ATR14 of the Data2 5m bars");
		// Recalc reuse: StartCalc clears the per-pass history.
		var clears = new[] { new[] { "A2_09", "m_hist.Clear()" }, new[] { "A2_14", "m_closes.Clear()" }, new[] { "A2_30", "m_slopes.Clear()" },
			new[] { "A2_37", "m_spread.Clear()" }, new[] { "A2_61", "m_hist.Clear()" }, new[] { "A2_61", "m_fives.Clear()" }, new[] { "A2_11", "m_wasComplete = false" }, new[] { "A2_62", "m_hi.Clear()" }, new[] { "A2_62", "m_cl.Clear()" } };
		foreach (string[] c in clears)
			Check(MethodBody(code(c[0]), @"void\s+StartCalc\s*\(\s*\)").Contains(c[1]), c[0] + " StartCalc resets " + c[1]);
		Check(!MethodBody(code("A2_14"), @"void\s+dailyClose\s*\(\s*int\s+pos\s*\)").Contains("m_le.Send(") && MethodBody(code("A2_14"), @"void\s+openEntry\s*\(\s*DateTime\s+day\s*\)").Contains("et.TimeOfDay < m_rthStart"), "A2_14 buys at the next RTH open (catalogue), not the Globex reopen (Analyst MES 12563c11)");
		Check(raw.ContainsKey("A2_14") && raw["A2_14"].Contains("// Chart: Data1 = 1-minute (owner rule). The daily swing builds its daily bars"), "A2_14 header: Data1 1-minute, daily bars built from it");
		Check(code("A2_14").Contains("private void dailyClose(int pos)") && Regex.IsMatch(MethodBody(code("A2_14"), @"void\s+dailyClose\s*\(\s*int\s+pos\s*\)"), @"m_held\+\+") && !Regex.IsMatch(MethodBody(code("A2_14"), @"void\s+CalcBar\s*\(\s*\)"), @"m_held\+\+|m_closes\.Insert"), "A2_14 counts held days and daily closes once per trading day, not per 1m bar");
		// VW_04's resting-book check is replaced by the dedicated VW-04 block (spec 45 Rev 1.2 section 12): the rebuild has no resting book.
		// Daily checks run on the first RTH bar, not the first Globex bar.
		foreach (string k in new[] { "TS_07", "RG_01", "RG_02", "RG_04", "RG_05", "RG_06", "RG_08", "RG_09", "RG_10", "YV_02", "A2_43" })
		{
			string calc = MethodBody(code(k), @"void\s+CalcBar\s*\(\s*\)");
			int rth = calc.IndexOf("if (!IsRth()) return;", StringComparison.Ordinal), day = calc.IndexOf("GlobexDate(Bars.Time[0])", StringComparison.Ordinal);
			Check(rth >= 0 && day > rth, k + " latches its daily check on the first RTH bar");
		}
		// Resting-book side and resend fixes. PS-09 left this list with its full-spec rebuild (spec 19 Rev 1.2 section 12 / section 14 item 8): it has no resting book
		// (direct pending-stop lifecycle), so the sandboxBook() side fix no longer applies; its pending stop side is pinned in the PS-09 block below.
		// PS-23 full-spec rebuild (spec 39 Rev 1.1 section 12): the port's resting book (m_restBuy) is gone; the pending buy-stop PS23LE / sell-stop PS23SE side is pinned in the PS-23 block below.
		foreach (string k in new[] { "A2_62", "A2_54" })
		{
			string book = MethodBody(code(k), @"bool\s+sandboxBook\s*\(\s*\)");
			int rs = book.IndexOf("ERestStep.Resend", StringComparison.Ordinal);
			Check(rs >= 0 && book.IndexOf(".Send(", rs, StringComparison.Ordinal) > rs, k + " sandboxBook resend sends the entry");
		}
		Check(MethodBody(code("A2_54"), @"void\s+CalcBar\s*\(\s*\)").Contains("sandboxBook()"), "A2_54 CalcBar runs its resting book");
		// A2-35 (catalogue Rev 6): acceptance on 5m closes. T-SR2 batch 3: the 2-lot hosts (A2-28/32/35/45/46) send the sizer's q and plan q lots.
		string a235 = code("A2_35");
		Check(MethodBody(a235, @"void\s+accept\s*\(\s*DateTime\s+et\s*\)").Contains("et.Minute % 5 != 0"), "A2_35 acceptance counts 5-minute closes only");
		Check(a235.Contains("m_le.Send(m_q)") && a235.Contains("if (!sized(entry, stop))") && Regex.IsMatch(a235, @"exitPlan\([^;]*,\s*m_q,\s*mkt") && !Regex.IsMatch(a235, @"\.Send\(2\)"), "A2_35 (T-SR2) enters the sizer's q (was 2), sizes on its own stop and plans q lots (T1 50 percent)");
		string a232 = code("A2_32");
		// A2-32 full-spec rebuild (spec 37 Rev 1.2 section 12 pin, Rev 1.1 B2): own-entry sends through entryOpen(), the direct 4-argument proposeSize (no sized() helper),
		// GX SingleTarget (the port's T1 + runner scale-out dropped), 15-minute closes from Data1.
		Check(a232.Contains("(entryOpen() ? m_le : null)?.Send(m_q)") && a232.Contains("(entryOpen() ? m_se : null)?.Send(m_q)") && !Regex.IsMatch(a232, @"\.Send\([12]\)") && a232.Contains("proposeSize(") && !a232.Contains("sized(") && Regex.IsMatch(a232, @"exitPlan\([^;]*,\s*m_q,\s*mkt") && a232.Contains("ETargetMode.SingleTarget") && !a232.Contains("ETargetMode.ScaleOutThenRunner") && a232.Contains("Minute % 15 != 0"), "A2_32 (spec 37 Rev 1.2) enters the sizer's q through entryOpen(), sizes with proposeSize(side, entry, structuralStop, widenedStop), plans q lots on a single target, counts 15-minute closes");
		// A study that sends 2 contracts plans 2 lots in GX (it planned 1 and left a contract without exits).
		foreach (string k in src.Keys)
			if (Regex.IsMatch(src[k], @"\.Send\(2\)") && src[k].Contains("exitPlan("))
				Check(!Regex.IsMatch(src[k], @"exitPlan\([^;]*,\s*1,\s*mkt"), k + " plans as many GX lots as it sends");
		// A2-45 full-spec rebuild (spec 24 Rev 1.2 section 12 pin :314): T1ScalePct is an input (constructor default 0.60) and the runner still targets the far shelf edge.
		Check(code("A2_45").Contains("T1ScalePct = 0.60;") && code("A2_45").Contains("GxConfig.T1ScalePct = T1ScalePct;") && code("A2_45").Contains("runner = roundPx(EPriceRole.Target, side > 0, _A245Rules.Target(side, far, off, otick))")
			&& code("A2_45").Contains("double near = _A245Rules.Near(side, shelf.Lo, shelf.Hi), far = _A245Rules.Far(side, shelf.Lo, shelf.Hi);"), "A2_45 runs the second lot to the far shelf edge");
		Check(code("A2_69").Contains("m_q = atr20 > 0 && stopsOk(side > 0, planned, stop, stop) ? proposeSize(side, planned, stop, stop) : 0;") && Regex.IsMatch(code("A2_69"), @"\n\s*NeedsDaily = true;")
			&& code("A2_69").Contains("if (side > 0) m_le.Send(m_q); else m_se.Send(m_q);") && !code("A2_69").Contains("Cfg.contracts"),
			"A2_69 (T-SR2, Ettienne 2026-12-07) sizes against 1 x the daily ATR20 (always-on daily engine; GX spec rev 1.4 §4.14.4: the sizing stop rounded and StopOk-checked) and sends q");
		Check(code("A2_28").Contains("if (!sized(entry, widened))") && code("A2_28").Contains("m_le.Send(m_q)") && code("A2_28").Contains("double edge = m_muMinor + m_side * m_sdMinor;"), "A2_28 (T-SR2) sizes its q on the structural stop (was 2 contracts) and tests its own side's edge");
		foreach (string k in new[] { "YV_11", "A2_28", "A2_11", "A2_61", "A2_30", "A2_09", "A2_46", "PS_09" })
			Check(code(k).Contains("HtfClosedBar(2,"), k + " reads closed Data2 bars (HtfClosedBar(2, ...))");
		Check(raw.ContainsKey("A2_46") && raw["A2_46"].Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute"), "A2_46 declares Data2 = 5-minute");
		Check(raw.ContainsKey("PS_09") && raw["PS_09"].Contains("// Chart: Data1 = 1-minute. Data2 = 30-minute"), "PS_09 declares Data2 = 30-minute");
		string yv11 = MethodBody(code("YV_11"), @"void\s+CalcBar\s*\(\s*\)");
		Check(!Regex.IsMatch(yv11, @"if\s*\(\s*!IsExist\(2\)\s*\)\s*\{[^}]*return;"), "YV_11 runs its exits when Data2 is missing");
		// Analyst #169: the missing-Data2 Error goes through logMissingData (once per day, SKIP + summaries). Exits still run.
		Check(yv11.Contains("if (!hasData2) logMissingData(\"Data2\")") && !yv11.Contains("m_data2MissingLogged")
			&& !Regex.IsMatch(yv11, @"if\s*\(\s*!IsExist\(2\)\s*\)\s*\{[^}]*return;"), "YV_11 logs missing Data2 through logMissingData and still runs its exits");
		// Analyst PS-23 parity question: PS-23's entry path cannot reach arm() or hostGate() without a prior RTH profile with a positive POC
		// (ValueMigration needs it, and the early return is the host's own), and the budget() skip (m_done) is what a small initial capital hits (skip log: it now logs 'risk budget' with the values).
		// PS-23 full-spec rebuild (spec 39 Rev 1.1 section 12): the port's warm-up guard before arm() / hostGate() is gone; the rebuilt prior-profile check
		// (warmup / prior-crosses-roll marks the day as no prior, and setup work needs m_day.HasPrior) is pinned in the PS-23 block below.
		Check(code("PS_23").Contains("if (key != null)") && code("PS_23").Contains("m_day.NoPrior();") && code("PS_23").Contains("if (new30 && m_day.HasPrior)") && code("PS_23").Contains("if (new5 && m_day.HasPrior)"),
			"PS_23 (full-spec rebuild) does no acceptance / HL work on a day whose prior RTH profile is missing, partial, without a positive POC, without ATR20d or across a roll splice");

		Check(code("DV_01").Contains("mins >= -5 && mins < 10") && code("DV_01").Contains("GxConfig.NewsExitMinutes = 5") && code("DV_01").Contains("GxMinutesToNews = minutesToNews(day)"), "DV_01 news blackout [-5, +10] and GX NEWS flatten");
		Check(!code("TS_04").Contains("new TimeSpan(9, 0, 0)") && !code("TS_04").Contains("configureSessions"), "TS_04 takes its pit clock from the M-INSTR RthRows row (SR-7), not a hard-coded CL clock");
		// OF-01 full-spec rebuild (spec 06 rev 1.7): no sandboxBook; the armed zone's limit is re-sent each closed bar through hostGate, long and short.
		Check(!code("OF_01").Contains("sandboxBook()") && Regex.IsMatch(code("OF_01"), @"if \(hostGate\(false\)\) m_seLmt\.Send\(z\.Entry, q\);") && Regex.IsMatch(code("OF_01"), @"if \(hostGate\(true\)\) m_leLmt\.Send\(z\.Entry, q\);"), "OF_01 re-sends the armed zone's long and short limits through hostGate (no sandboxBook)");
		Check(Regex.Matches(MethodBody(code("A2_37"), @"void\s+CalcBar\s*\(\s*\)"), @"IsExist\(2\)").Count == 1, "A2_37 has one reachable Data2 guard");
		// AV-11 full-spec rebuild (spec 16 Rev 1.2, B4): no sandboxBook; the direct pending-stop lifecycle re-sends both stops through entryOpen(), runs the
		// armed && !GxArmed fill check, disarms GX on a cancel and no longer uses m_resting.
		Check(!code("AV_11").Contains("sandboxBook(") && !code("AV_11").Contains("m_resting") && code("AV_11").Contains("(entryOpen() ? m_leStp : null)?.Send(") && code("AV_11").Contains("(entryOpen() ? m_seStp : null)?.Send(")
			&& code("AV_11").Contains("if (GxArmed) exitDisarm();") && code("AV_11").Contains("if (m_armed && !GxArmed) {"), "AV_11 direct pending-stop lifecycle: both stops re-sent through entryOpen(), armed && !GxArmed fill check, exitDisarm on cancel, no m_resting");
		// Analyst native retest of #152, item 1: no entry on or after the flat-by cutoff bar.
		var holdHosts = new HashSet<string> { "AV_09", "DV_09", "DV_11", "LE_01", "LE_02", "LE_03", "LE_06", "LE_07", "PF_08", "YV_03", "YV_09" };   // SW_04 removed (spec 52 Rev 1.2 section 12): the rebuild has no hostGate and is checked as an own-entry study with entryOpen()
		var overnightOwn = new HashSet<string> { "A2_14", "SW_02", "A2_69", "GX_00" };   // overnight by design, or the GX test harness
		int cutHosts = 0, cutOwn = 0;
		// Owner 2026-11-22 22:50 CT (catalogue 2.1 "no new entries after 15:30"): exempt from NoEntryMinutesBeforeFlat, derived from code.
		var holdWindowExempt = new HashSet<string> { "A2_46", "AV_01", "AV_05", "AV_12", "MT_04", "MT_05", "SW_03", "YV_10" };   // every arm holds overnight (SW_01 spec 22, SW_05 spec 30 Rev 1.2, and SW_06 spec 33 Rev 1.3 left with own-entry entryOpen() passing NoEntryMinutesBeforeFlat)
		var ownWindowExempt = new HashSet<string> { "A2_62", "TS_03", "VW_05", "VW_08" };   // next-session exit; catalogue entries at 15:50 / 15:30 ET; VW-08 canary trades until the flat-by (spec 34 section 14 item 6, B3)
		Action<string, string> checkWindowInput = (k, c) =>
		{
			Check(Regex.IsMatch(c, @"\[Input\] public int NoEntryMinutesBeforeFlat \{ get; set; \}") && Regex.IsMatch(c, @"\(object _ctx\)\s*:\s*base\(_ctx\)\s*\{[^}]*NoEntryMinutesBeforeFlat = 25;"), k + " declares NoEntryMinutesBeforeFlat with the constructor default 25");
			Check(raw[k].Contains("// Input: NoEntryMinutesBeforeFlat") && raw[k].Contains("// Default: 25 minutes"), k + " header section 17 documents NoEntryMinutesBeforeFlat");
		};
		foreach (var kv in src)
		{
			string c = kv.Value;
			if (!c.Contains("OrderCreator.")) continue;
			if (Regex.IsMatch(c, @"bool\s+hostGate\s*\(\s*bool\s+buy\s*\)"))
			{
				if (holdHosts.Contains(kv.Key)) { Check(Regex.IsMatch(c, @"SessionExit\s*=\s*ESessionExit\.HoldOvernight"), kv.Key + " is exempt from the cutoff guard only because GX holds it overnight"); continue; }
				string hg = MethodBody(c, @"bool\s+hostGate\s*\(\s*bool\s+buy\s*\)");
				string ecb = MethodBody(c, @"bool\s+entryCutoff\s*\(\s*\)");
				bool hostWindow = ecb.Contains("!gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)");
				Check((hostWindow || ecb.Contains("!gxPastFlatCutoff(-1)")) && !ecb.Contains("_SandboxRules.PastFlat("), kv.Key + " entryCutoff uses the GX date-aware cutoff (#146), not a duplicate");
				// Owner 2026-11-22 22:50 CT: every intraday GX host has the NoEntryMinutesBeforeFlat input (default 25); the all-hold hosts are exempt.
				Check(hostWindow == !holdWindowExempt.Contains(kv.Key), kv.Key + (hostWindow ? " passes NoEntryMinutesBeforeFlat to the cutoff" : " is exempt from NoEntryMinutesBeforeFlat (every entry held overnight)"));
				if (hostWindow) checkWindowInput(kv.Key, c);
				Check(Regex.IsMatch(hg, @"\)\s*\{\s*if\s*\(\s*entryCutoff\(\)\s*\)\s*return\s+false;"), kv.Key + " hostGate refuses entries on or after the flat-by cutoff bar");
				cutHosts++;
				continue;
			}
			var entries = new HashSet<string>();
			foreach (Match em in Regex.Matches(c, @"(m_\w+)\s*=\s*OrderCreator\.\w+\(new SOrderParameters\([^;]*EOrderAction\.(?:Buy|SellShort)\)")) entries.Add(em.Groups[1].Value);
			if (entries.Count == 0 || overnightOwn.Contains(kv.Key)) continue;
			bool ownWindow = Regex.IsMatch(c, @"bool entryOpen\(\) \{ return !gxPastFlatCutoff\(-1, (Hold == ESessionHold\.Overnight \? 0 : )?NoEntryMinutesBeforeFlat\); \}");
			Check(ownWindow || Regex.IsMatch(c, @"bool entryOpen\(\) \{ return !gxPastFlatCutoff\(-1\); \}"), kv.Key + " has the flat-by entry cutoff (GX date-aware cutoff, #146)");
			Check(ownWindow == !ownWindowExempt.Contains(kv.Key), kv.Key + (ownWindow ? " passes NoEntryMinutesBeforeFlat to the cutoff" : " is exempt from NoEntryMinutesBeforeFlat (overnight hold or a catalogue entry after 15:30)"));
			if (ownWindow) checkWindowInput(kv.Key, c);
			foreach (string e in entries)
				Check(!Regex.IsMatch(c, @"(?<![\w.?])" + e + @"\.Send\("), kv.Key + " " + e + " is sent only through entryOpen()");
			cutOwn++;
		}
		Check(cutHosts >= 47 && cutOwn >= 49, "flat-by entry cutoff covers the hosts (" + cutHosts + ") and the own-entry studies (" + cutOwn + ")");   // 47: PS-17 (spec 51 Rev 1.2) drops entryCutoff for entryOpen() with NoEntryMinutesBeforeFlat, -1 on main 48; cutOwn +1 (69 -> 70), floor 49 kept. SW-04 (spec 52 Rev 1.2) drops hostGate (a hold host, never counted in cutHosts) for own-entry entryOpen() with NoEntryMinutesBeforeFlat: cutHosts unchanged 48, cutOwn +1 (68 -> 69), floor 49 kept. 48: DV-07 (spec 53 Rev 1.2) drops entryCutoff for entryOpen() with NoEntryMinutesBeforeFlat, -1 on main 49; cutOwn +1 (67 -> 68), floor 49 kept. 49: PS-14 (spec 50 Rev 1.2) drops entryCutoff for entryOpen() with NoEntryMinutesBeforeFlat, -1 on main 50; cutOwn +1 (66 -> 67), floor 49 kept. 50: DV-06 (spec 48 Rev 1.2) drops entryCutoff for entryOpen() with NoEntryMinutesBeforeFlat, -1 on main 51; cutOwn +1 (65 -> 66), floor 49 kept. 51: AV-03 (spec 46 Rev 1.3) drops entryCutoff for entryOpen() with NoEntryMinutesBeforeFlat, -1 on main 52; cutOwn floor 49 kept (AV_03 leaves holdWindowExempt). 52: VW-04 (spec 45 Rev 1.2) drops entryCutoff for entryOpen(), -1 on main 53; cutOwn floor 49 unchanged (VW-04 adds one own-entry study). 53: AV-07 (spec 44 Rev 1.2) drops entryCutoff for entryOpen(), -1 on main 54; cutOwn 49 unchanged by AV-07. 54: PS-11 (spec 43 Rev 1.2) delta -1 on main 55; cutOwn 49 unchanged by PS-11
		// Item 7 (log volume): the per-bar DVP FIT / DVP RAIL journals are Verbose in the sandbox, and no CalcBar journals at Journal
		// level on every bar. A top-level Journal statement in CalcBar must follow a once-per-day / on-change return guard.
		foreach (var kv in src)
		{
			string c = kv.Value;
			if (kv.Key == "KD_08") continue;   // the forward-cone measurement: its DVP FIT journal is the deliverable
			Check(!Regex.IsMatch(c, @"DvpConfig\.journal(Fits|Rails)\s*=\s*true"), kv.Key + " does not force the DVP journals on");
			if (Regex.Matches(c, @"base\.StartCalc\(\);").Count == 1)
				Check(Regex.IsMatch(c, @"DvpConfig\.journalFits\s*=\s*DvpConfig\.journalRails\s*=\s*traceOn\(ETraceLevel\.Verbose\);[^;]*?base\.StartCalc\(\);"), kv.Key + " DVP FIT / RAIL journals are Verbose");
			string cb = MethodBody(c, @"void\s+CalcBar\s*\(\s*\)");
			if (cb.Length == 0) continue;
			cb = cb.Substring(cb.IndexOf('{') + 1, cb.Length - cb.IndexOf('{') - 2);
			var guard = new Regex(@"if\s*\([^;{]*(==|!=)\s*m_\w+[^;{]*\)\s*return\s*;|if\s*\(\s*!?\w+\s*\)\s*return\s*;|tod\s*!=|m_done\s*=\s*true|m_logged");
			int depth = 0, start = 0;
			for (int j = 0; j < cb.Length; j++)
			{
				char ch = cb[j];
				if (ch == '{') depth++;
				else if (ch == '}') { if (--depth == 0) start = j + 1; }
				else if (ch == ';' && depth == 0)
				{
					string st = cb.Substring(start, j + 1 - start);
					if (st.Contains("ETraceLevel.Journal") && !Regex.IsMatch(st, @"\breturn\b") && !Regex.IsMatch(st, @"if\s*\(\s*\w+\s*&&\s*journalOn") && !Regex.IsMatch(st, @"!=\s*m_\w*[Ll]og\w*\)"))
						Check(guard.IsMatch(cb.Substring(0, start)), kv.Key + " CalcBar journals at Journal level only once per day or on change");
					start = j + 1;
				}
			}
		}
		Check(code("A2_04").Contains("m_lxLmt.Send(m_target, Math.Abs(StrategyInfo.MarketPosition) / 2)") && code("A2_04").Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && code("A2_04").Contains("Contracts.UserSpecified, \"A204LT\"") && !Regex.IsMatch(raw["A2_04"], @"Size(:| stays) 1 contract"), "A2_04 (T-SR2) q lots: T1 half of them at 1 R (was 1 of 2), the runner on the stop / sVWAP / 11:30 flat, header agrees");
		Check(code("MT_07").Contains("private const int HtfDs = 3;") && code("MT_07").Contains("dvpRailPrice(HtfDs, ELevelKind.DvpVah, 0)") && code("MT_07").Contains("HtfClosedBar(HtfDs, 0,") && Regex.IsMatch(code("MT_07"), @"DvpConfig\.streams\s*=\s*new\[\]\s*\{\s*2\s*,\s*3\s*\}") && code("PS_25").Contains("htfStep();"), "MT_07 tests the 60m (Data3) close against the 60m DVP stream's VAH after the engines step");
		// Analyst MT-07 retest (22 of 36 on the +2 sigma target, 13 on the bar after entry): PS-25 runs on the 15m Data2 stream in MT-07.
		Check(Regex.IsMatch(code("MT_07"), @"override\s+int\s+signalDs\(\)\s*\{\s*return\s+2;\s*\}") && code("PS_25").Contains("protected virtual int signalDs() { return 1; }")
			&& code("PS_25").Contains("IReadOnlyList<LevelRef> rails = dvpRails(ds);") && code("PS_25").Contains("dvpAccepted(ds, rl, side, AcceptN, true, 0.0)") && code("PS_25").Contains("dvpRailPrice(ds, ELevelKind.DvpSigma, 2 * side)") && code("PS_25").Contains("HtfClosedBar(ds, ago,")
			&& code("PS_25").Contains("if (ds > 1 && !newSignalBar(ds)) return;") && code("PS_25").Contains("DvpSnapshot s = dvpSnapshot(ds);") && code("PS_25").Contains("double atr = s.atr;") && code("PS_25").Contains("PriceActionConfig.dataStream = ds;")
			&& code("PS_25").Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);") && code("PS_25").Contains("double rail = dvpRailPrice(ds, m_tradeKind, 0);"), "MT_07 PS-25 rails, ATR (dvpSnapshot(ds).atr), acceptance, PRICEACTION and the +2 sigma target come from the signal stream ds (15m Data2 in MT-07); the target is the rail price, in points from the entry (spec 07 rev 1.2 B1)");
		Check(code("PS_25").Contains("GxConfig.TimeStopBars = ds == 1 ? tsb : 0; m_timeStop = ds == 1 ? 0 : tsb * sigMin;") && code("PS_25").Contains("int sigMin = ds == 1 ? 1 : barMinutes(ds);") && code("PS_25").Contains("TimeStopBarsLong = 41; TimeStopBarsShort = 41;"), "PS_25 41-bar time stop counts signal-stream bars (MT-07: 41 x 15 minutes)");
		Check(Regex.IsMatch(MethodBody(code("MT_07"), @"override\s+string\s+targetBlock\s*\(\s*int\s+dir\s*,\s*double\s+target\s*\)"), @"if \(dir < 0\) return[\s\S]*dvpHtfNextRailDistAtr\(HtfDs, 1\)[\s\S]*target <= htfRail \? null"), "MT_07 the 15m target rail lies inside the 60m next-rail distance (catalogue MT-07); shorts are blocked");
		// Spec 07 rev 1.2 section 3a: MT-07 stays long-only in code (a virtual, not an input default) and pins the Sigma2Rail exit in code; the base hooks carry the direction.
		Check(code("PS_25").Contains("protected virtual bool htfAccepted(int dir) { return true; }") && code("PS_25").Contains("protected virtual string targetBlock(int dir, double target) { return null; }")
			&& code("PS_25").Contains("protected virtual bool allowShort() { return true; }") && code("PS_25").Contains("protected virtual EPs25Exit exitMode() { return ExitMode; }") && code("PS_25").Contains("protected virtual void htfStep() { }")
			&& code("MT_07").Contains("protected override bool htfAccepted(int dir) { return dir > 0 && m_htf >= 2; }") && code("MT_07").Contains("protected override bool allowShort() { return false; }")
			&& code("MT_07").Contains("protected override EPs25Exit exitMode() { return EPs25Exit.Sigma2Rail; }") && !Regex.IsMatch(code("MT_07"), @"\[Input\]"), "MT_07 overrides the directional hooks, is long-only through allowShort() and pins Sigma2Rail in code (no inputs of its own)");
		Check(raw["MT_07"].Contains("// Chart: Data1 = 1-minute. Data2 = 15-minute (the PS-25 signal stream). Data3 = 60-minute (the HTF stream)."), "MT_07 header: Data2 15m, Data3 60m");
		// KD-05 is MT-07 (it inherits the code): same 1m / 15m / 60m chart, no override of the streams it reads.
		Check(Regex.IsMatch(code("KD_05"), @"class\s+_KD_05_HTFDetrendedRail\s*:\s*_MT_07_HtfDetrendedRail") && raw["KD_05"].Contains("// Chart: Data1 = 1-minute. Data2 = 15-minute (the PS-25 signal stream). Data3 = 60-minute (the HTF stream).")
			&& raw["KD_05"].Contains("// Data2: the same instrument on 15-minute bars") && raw["KD_05"].Contains("// Further series: Data3 = the same instrument on 60-minute bars") && !raw["KD_05"].Contains("Data2 = 60-minute"), "KD_05 header: the MT-07 chart, Data2 15m, Data3 60m");
		Check(!Regex.IsMatch(code("KD_05"), @"signalDs|targetBlock|htfStep|htfAccepted|DvpConfig\.streams|HtfClosedBar|dvpRailPrice") && code("KD_05").Contains("if (!IsExist(2) || !IsExist(3))"), "KD_05 reads Data2 / Data3 exactly as MT-07 (no override), and requires both");
		Check(code("PS_25").Contains("ID + \" ARM side(\" + side + \") entry(\"") && code("PS_25").Contains("\") widenedStop(\"") && code("PS_25").Contains("\") R$(\""), "PS_25 ARM line shows the entry, the structural and widened stop, the target, q and R$ (spec 07 section 9)");
		// Analyst LE-01 recheck: 'days' is ring occupancy (cap 253); the journal prints the uncapped count and the ring.
		Check(code("LE_01").Contains("DailyContext.DaysSeen + \" (ring \" + DailyContext.Days + \"/\" + DailyContext.Capacity"), "LE_01 journals the uncapped day count and the ring occupancy");
		// Resting-order windows use the GX date-aware cutoff (#146), not a duplicate clock.
		{
			int books = 0;
			foreach (var kv in src)
			{
				string sb = MethodBody(kv.Value, @"bool\s+sandboxBook\s*\(\s*\)");
				if (sb.Length == 0 || !sb.Contains("m_resting.Step(")) continue;
				Check(!sb.Contains("_SandboxRules.PastFlat(") && !sb.Contains("flatByDue("), kv.Key + " sandboxBook window uses the GX entry cutoff (next-bar), not the own-exit flatByDue");
				if (sb.Contains("gxPastFlatCutoff(-1")) books++;
			}
			Check(Regex.Matches(code("A2_49"), @"if \(entryOpen\(\) && m_q < 1\) \{ budgetSkip\(").Count == 2 && Regex.IsMatch(code("A2_49"), @"logSignal\(""A2-49"", side, entry, entry - side \* r, ctx, false\)"), "A2_49 sizer q 0 skips are taken=false signal events (Analyst run 4ca93ff2; T-SR2)");
			foreach (string k in new[] { "A2_49", "DV_15" })
				Check(Regex.IsMatch(code(k), @"bool window = [^;]*!gxPastFlatCutoff\(-1\);") && !Regex.IsMatch(code(k), @"bool window = [^;]*PastFlat\("), k + " resting window uses the GX date-aware cutoff");
			Check(books >= 54, "sandboxBook windows on the GX cutoff: " + books);   // 54: PS-17 (spec 51 Rev 1.2 section 12) drops sandboxBook for a direct working-stop lifecycle, -1 on main 55. 55: DV-07 (spec 53 Rev 1.2 section 12) drops sandboxBook for a direct pending-limit lifecycle, -1 on main 56. 56: PS-13 (spec 49 Rev 1.2 section 12) drops sandboxBook for a direct pending-limit lifecycle, -1 on main 57. 57: PS-14 (spec 50 Rev 1.2 section 12) drops sandboxBook for a direct market entry, -1 on main 58. 58: DV-06 (spec 48 Rev 1.2 section 12) drops sandboxBook for a direct resting-limit lifecycle, -1 on main 59. 59: AV-03 (spec 46 Rev 1.3 section 12) drops sandboxBook for a direct market entry, -1 on main 60. 60: VW-04 (spec 45 Rev 1.2 section 12) drops sandboxBook for a direct pending-stop lifecycle, -1 on main 61. 61: AV-07 (spec 44 Rev 1.2 section 12) drops sandboxBook for a direct pending-stop lifecycle, -1 on main 62. 62: PS-11 (spec 43 Rev 1.2) delta -1 on main 63; PS-11 drops sandboxBook for a direct pending-stop lifecycle. 63: SP-07 (spec 40 Rev 1.1) drops sandboxBook too. 64: PS-23 (spec 39 Rev 1.1) drops sandboxBook too. 65: PS-12. 66: A2-32. 67: SW-06. 68: VW-06. 69: SW-05. 70: PS-03. 71: PS-16. 72: PS-10. 73: PS-15. 74: A2-46. 75: A2-45. 76: SW-01. 77: VW-03. 78: PS-20. 79: AV-02..PS-09
		}
		Check(code("A2_28").Contains("mix.voidPrice[0]") && !Regex.IsMatch(code("A2_28"), @"v\[k\]\s*<\s*minV"), "A2_28 T1 is the mixture void, not the raw histogram's thinnest row");
		Check(Regex.IsMatch(code("A2_28"), @"GxConfig\.BreakEven\s*=\s*scale\s*\?\s*EBreakEven\.AfterT1") && !code("A2_28").Contains("GxConfig.BreakEven = EBreakEven.Off;") && raw["A2_28"].Contains("move A2-28's runner stop to entry after T1"), "A2_28 runner stop to entry after T1 (owner 2026-11-22), noted in the header");
		Check(code("A2_28").Contains("_ExitEngine.MidT1Points(longSide, entry, target, orderTick())") && code("A2_28").Contains("t1Src = \"mid\"") && code("A2_28").Contains("\" source \" + t1Src")
			&& raw["A2_28"].Contains("A2-28: use T1 halfway between entry and mu_major when the void is behind entry"), "A2_28 T1 falls back to the entry / mu_major midpoint (owner 2026-11-22 16:39 CT), journals its source, header quotes the decision");
		Check(code("A2_04").Contains("tod.Minutes % 5 == 0 && m_rthDen > 0 && Bars.Close[0] < m_rthNum / m_rthDen"), "A2_04 sVWAP trail tests 5-minute closes");
		// Analyst #152 recheck: GX re-resolves a host's per-trade modes while flat; A2-28 journals its plan once per trade; the DVP
		// lattice pivot/BOS facts are Verbose; DVP RUN fits counts the windows fitted; LE-01 journals its daily state.
		{
			string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(files[0]), ".."));
			string cs = File.ReadAllText(Path.Combine(root, "_CustomSignal.Strategy.CS"));
			string gx = File.ReadAllText(Path.Combine(root, "_GenericExit.Strategy.CS"));
			string dvp = File.ReadAllText(Path.Combine(root, "_DvpEngine.Function.CS"));
			string plan = MethodBody(cs, @"protected\s+double\s+exitPlan\s*\([^)]*\)");
			Check(gx.Contains("public bool Reconfigure()") && Regex.IsMatch(plan, @"MarketPosition\s*==\s*0\s*&&\s*m_gx\.Reconfigure\(\)") && plan.IndexOf("m_gx.Reconfigure()") < plan.IndexOf("m_gx.InitialStop("), "GX exitPlan re-resolves the host's modes while flat (A2-28 T1 / BreakEven)");
			string pf = MethodBody(cs, @"protected\s+bool\s+gxPastFlatCutoff\s*\(\s*int\s+flatByHHMM\s*\)");
			Check(pf.Contains("ExitSession.CutoffFor(ex.Date, flatByHHMM, f)") && pf.Contains("gxFlatDay(ex.Date)") && pf.Contains("gxTradingDate(ex) != ex.Date") && pf.Contains("f.Closed"), "the entry cutoff is GX's date-aware CutoffFor (#146) with the trading-date rollover");
			Check(cs.Contains("label = \"PA\" + ds + \"-DVP-S\" + str, journal = engineSink(ETraceLevel.Verbose)"), "DVP lattice PA pivot / BOS journal is Verbose");
			Check(dvp.Contains("\") fits(\" + (Config.journalFits ? I(FitLines) : \"off\")"), "DVP RUN fits reads off, not 0, when the FIT journal is off");
			Check(raw["A2_28"].Contains("\"A2-28 plan \"") && raw["A2_28"].Contains("\" muMajor \"") && raw["A2_28"].Contains("\" void \""), "A2_28 journals entry / stop / void / T1 / mu_major once per trade");
			Check(raw["LE_01"].Contains("m_stateDay") && raw["LE_01"].Contains("\" sma200 \""), "LE_01 journals its daily rule state once per day");
		}
		// Item 2: a stop on the fill bar still counts as a fill. Every Rest() call passes today's entry count.
		foreach (var kv in src)
			foreach (Match rm in Regex.Matches(kv.Value, @"_SandboxRules\.Rest\(([^;]*)\);"))
				Check(Regex.IsMatch(rm.Groups[1].Value, @"^\s*[^,]+,\s*TradesToday\s*,\s*ref\s+m_bookEntries\s*,"), kv.Key + " Rest() sees fills through TradesToday");
	}

	// #159 / T-SR2 batch 1 (COD-18): the strategies that size through the shared sizer. A later batch appends its files here.
	static readonly string[] SizerBatch1 = {
		"_AV_01_SwingHighAVWAP", "_AV_02_ImpulseOriginAVWAP", "_AV_03_AVWAPPinchBreakout", "_AV_04_AVWAPHandoffContinuation", "_AV_05_GapAnchoredAVWAP",
		"_AV_06_EventBarAVWAP", "_AV_07_ClimaxVolumeBar", "_AV_08_PeriodAvwapLayer", "_AV_09_RollAnchoredAVWAP", "_AV_11_BreakAvwapPullback",
		"_AV_12_FailedAVWAPReclaim", "_VW_01_TrendDayFirst", "_VW_02_BalanceDay2", "_VW_03_BandExpansionContinuation", "_VW_04_FailedVWAPDefence",
		"_VW_05_LateDayVwap", "_VW_06_POCVWAPSkew", "_VW_08_VwapCrossCanary", "_MT_04_X60mSwingAVWAP", "_SW_03_QuarterlyMonthlyAVWAP", "_DV_09_WeeklyVWAP1",
		"_DV_11_VWAPTrendFailure", "_DV_15_EmaVwapPullback", "_A2_11_PriorDayVwap", "_A2_12_VwapTwapDivergence", "_A2_13_GapAvwapOpen",
		"_A2_14_WeeklyAvwapReclaim", "_PS_01_BalanceBreakPullback", "_PS_02_BalanceBreakClose", "_OF_01_StackedImbalanceRetest" };

	// #159 / T-SR2 batch 2 (COD-18, stacked on batch 1): profile structure, order flow, key levels and the three VWAP/AVWAP stragglers.
	static readonly string[] SizerBatch2 = {
		"_KD_02_BandStretchFade", "_KD_06_BandAcceptanceBreakout", "_KD_10_FarOutsideBand", "_OF_04_AbsorptionAtAn", "_OF_05_CVDDivergenceAt",
		"_OF_07_BurstExtremeBreak", "_OF_09_WeeklyBias30m", "_PS_03_ConfirmedFailedBreak", "_PS_04_PriorValueMagnet", "_PS_05_RejectedRepricingOpen",
		"_PS_06_DefeatedAdjustmentContinuation", "_PS_07_OpenDrive", "_PS_08_NarrowIbBreak", "_PS_09_IBCPeriod", "_PS_10_DevelopingPOCMigration",
		"_PS_11_UnratifiedNewExtreme", "_PS_12_TrendClusterPullback", "_PS_13_RotationVolumeLevel", "_PS_14_RejectionLedgeRevisit", "_PS_15_LVNTraverseAfter",
		"_PS_16_LVNSlowApproach", "_PS_17_DoubleDistributionWaist", "_PS_18_PBProfile", "_PS_19_PoorHighRun", "_PS_20_SinglePrintInitiative",
		"_PS_21_NakedLevelReaction", "_PS_22_LvnEdgeRejection", "_PS_23_ProfileShapeAt", "_PS_24_OvernightBreak", "_PS_25_AcceptBeyondRail" };

	// T-SR2 batch 2: modules that send no order (journal / veto layers). They carry no sizer Inputs; their dead 1 percent budget()
	// template is gone and their unused arm() template takes q from the caller.
	static readonly string[] NoOrderLayers2 = {
		"_OF_02_DeltaZRatification", "_OF_03_AnchoredCVDFlip", "_OF_06_UnfinishedAuctionVeto", "_OF_08_LargeTradePrint", "_OF_10_ESVsNQ",
		"_KD_01_AcceptBeyondRail", "_KD_03_ThreeFamilyConfluence", "_KD_04_DetrendedFitRegime", "_KD_07_NoFadeVeto", "_KD_09_FamilyCountConfluence",
		"_KD_11_BeyondValueNode", "_AV_10_AVWAPProfileConfluence", "_AV_13_AVWAPStretchExit", "_VW_07_PriorDayVWAP" };

	// #159 / T-SR2 batch 3 (COD-18, stacked on batch 2): auction / day-type / session (A2), time-of-session (TS). A2_69 has no stop in
	// its core; it sizes against 1 x the daily ATR20 (Confirmed by Ettienne 2026-12-07).
	static readonly string[] SizerBatch3 = {
		"_A2_04_OvernightInventory", "_A2_27_BimodalVoidTraverse", "_A2_28_MinorExcess", "_A2_30_RisingEntropy", "_A2_32_SigmaMixture",
		"_A2_35_EventReformation", "_A2_45_SinglePrintShelf", "_A2_46_VolumeGapCommitment", "_A2_49_MiddayBreakout", "_A2_51_ShockBarFade",
		"_A2_52_TimeConfirmedOpening", "_A2_53_RTHGapFade", "_A2_56_FirstHourBreak", "_A2_57_TwoTimeframeTurn", "_A2_58_FastInSlowFade",
		"_A2_60_MeyersNormalisedRange", "_A2_62_Taylor3Day", "_A2_65_Raschke1stCross", "_A2_66_RaschkeKaufman2nd", "_A2_67_IntradayRSIOf",
		"_A2_68_X5BarRun", "_A2_70_OpenFadeHvGate", "_TS_01_EuropeanOpenDrift", "_A2_69_KaufmanThreeDay", "_TS_02_LondonOpenBreak", "_TS_03_CloseDrift",
		"_TS_05_ZNPostRelease", "_TS_06_OvernightInventoryCorrection" };

	// T-SR2 batch 3: the no-order layers (A2 overlays, TS-07 and the L2 order-book vetoes). The same treatment as batch 2: no sizer
	// Inputs (Ettienne 2026-12-07, t623u), the dead budget() template removed, the unused arm() template takes q.
	static readonly string[] NoOrderLayers3 = {
		"_A2_73_BreakevenStopAt", "_A2_74_FreeRollSell", "_A2_75_RollingHitRate", "_A2_76_SellIntoThe", "_A2_77_FailedFollowThrough",
		"_A2_79_IntradayVolatilityContraction", "_TS_07_OpeningNoiseObservation", "_L2_01_CancellationVetoBefore", "_L2_02_BookShapeRegime", "_L2_03_ResilienceHalfLife",
		"_L2_04_IcebergVsGenuine", "_L2_05_PreEventDepth", "_L2_06_QueueDepthRule", "_L2_07_TwoSidedCancellation" };
	// #159 / T-SR2 batch 4 (COD-18, stacked on batch 3): developing value (DV), multi-timeframe (MT), swing (SW), swing patterns (SP), YV.
	static readonly string[] SizerBatch4 = {
		"_DV_01_DailyPOCFirst", "_DV_02_FailedLevelFlip", "_DV_06_EndOfTrend", "_DV_07_RotationDoubleDistribution", "_DV_08_FvgHvnAlignment",
		"_DV_22_ABCDABCD", "_DV_23_InitialBalanceDraw", "_MT_01_MultiTfStack", "_MT_02_WeeklyValueAcceptance", "_MT_05_X240mMultiSession",
		"_MT_06_DailyFailedAuction", "_SW_01_WeeklyBalanceBreak", "_SW_02_SwingPullback", "_SW_04_MultiDayP", "_SW_05_CompositeGapAnd",
		"_SW_06_WeeklyIBMon", "_SP_01_FailedDoubleTop", "_SP_02_DoubleTopAt", "_SP_03_WyckoffSpringAt", "_SP_04_LowerHighAfter",
		"_SP_05_FourPartReversal", "_SP_06_FirstHigherLow", "_SP_07_FailedFailureRe", "_SP_08_PointOfOrigin", "_SP_09_ClockWindowEqual",
		"_YV_01_X30mBalanceVA", "_YV_03_MomentumBurstPradeep", "_YV_04_EnvironmentLocationConfirmation", "_YV_07_ICTMacroWindow", "_YV_08_DailySweepStrategy",
		"_YV_09_TurtleDonchianBreakout", "_YV_10_LabelledMarkovRegime", "_YV_11_X9EMA20", "_YV_12_PriorDayHigh" };

	// T-SR2 batch 4: the no-order layers (same treatment as batches 2-3; no sizer Inputs).
	static readonly string[] NoOrderLayers4 = {
		"_DV_16_OrderFlowConfirmation", "_DV_20_StopLossCluster", "_YV_02_CrossIndexFlow", "_YV_05_AbsoluteParticipationGate", "_YV_06_SessionStopAfter" };
	// T-SR2 batch 5 (RG / VX / PF / LE / EX): the last sandbox strategies on the #159 sizer, then the sandbox enums and ScaleQty are removed.
	static readonly string[] SizerBatch5 = {
		"_LE_01_X200DayTrend", "_LE_02_VolatilityTargetedLeverage", "_LE_03_QQQTQQQRegime", "_LE_04_LETFRebalancingPressure", "_LE_06_ShortTermRSI",
		"_LE_07_InverseLETFBear", "_PF_08_DonchianTurtleDaily" };
	static readonly string[] NoOrderLayers5 = {
		"_EX_01_HvnTarget", "_EX_02_NakedPocTarget", "_EX_03_BalanceWidthTarget", "_EX_04_AvwapTrail", "_EX_05_HigherLowTrail",
		"_EX_06_StagnationTimeStop", "_EX_07_HalfOffAt1R", "_EX_08_FixedRTarget", "_EX_09_StagnationExit", "_EX_10_AcceptanceFailure",
		"_EX_11_StopBeyondLvn", "_EX_12_CvdDivergenceExit", "_EX_13_X15RPartial", "_LE_05_DecayPairShort", "_PF_01_TrendCarryCore",
		"_PF_02_RegimeComplementaryIntraday", "_PF_04_RiskBudgetingDeflated", "_PF_05_DrawdownThrottlesTwo", "_PF_06_PortfolioVolatilityTargeting", "_PF_07_MetaLabellingThe",
		"_RG_01_ValueMigrationGate", "_RG_02_BalanceImbalanceClassifier", "_RG_04_LiveDayType", "_RG_05_NoiseBandFilter", "_RG_06_HTFTrendState",
		"_RG_08_CompressionStateRange", "_RG_09_ThreeFamilyFilter", "_RG_10_FitRegimeGate", "_VX_01_HedgedVXTerm", "_VX_02_VRPFilteredShort",
		"_VX_03_LongVolatilityIn", "_VX_04_PostSpikeNormalisation", "_VX_05_LongVolatilityTail", "_VX_06_VIXTermStructure", "_VX_07_VVIXGateModule",
		"_VX_08_VIXStretchES" };
	static string[] NoOrderLayers() { var l = new List<string>(NoOrderLayers2); l.AddRange(NoOrderLayers3); l.AddRange(NoOrderLayers4); l.AddRange(NoOrderLayers5); return l.ToArray(); }

	// T-SR2 batches 2-3: studies that derive from a batch-2 strategy and inherit its sizer (no sizing code of their own).
	static readonly Dictionary<string, string> SizerInheritors2 = new Dictionary<string, string>(StringComparer.Ordinal) {
		{ "_MT_03_CompositeValueGate", "_PS_08_NarrowIbBreak" }, { "_A2_78_DailyKillSwitch", "_OF_07_BurstExtremeBreak" }, { "_MT_07_HtfDetrendedRail", "_PS_25_AcceptBeyondRail" },
		{ "_A2_15_LegSkew", "_PS_01_BalanceBreakPullback" }, { "_TS_04_CLGCPit", "_PS_01_BalanceBreakPullback" },
		{ "_A2_25_PocStabilityGate", "_DV_02_FailedLevelFlip" } };   // batch 4: A2-25 is DV-02's POC gate module   // batch 3: header-only (their base is batch 1)

	// pr191-sizing-followup rev 2.1 §4.7 (Ettienne 2026-12-08 Q2): the two sandbox fixed-1 hosts move to the #159 sizer. Unlike batches 1-5
	// they default AdvDataStream to their daily series (§3.3: A2-09 Data3, A2-54 Data2), not the shared unset 0.
	static readonly Dictionary<string, int> SizerFollowup = new Dictionary<string, int>(StringComparer.Ordinal) { { "_A2_09_NoiseBandLong", 3 }, { "_A2_54_UpGapPullback", 2 } };

	static string[] SizerBatches() { var l = new List<string>(SizerBatch1); l.AddRange(SizerBatch2); l.AddRange(SizerBatch3); l.AddRange(SizerBatch4); l.AddRange(SizerBatch5); l.AddRange(SizerFollowup.Keys); return l.ToArray(); }

	// T-SR2 batch 1 (COD-18): every batch-1 strategy sizes through the shared sizer and carries no sandbox-era sizing.
	// sizerNeeds(SizerInputs.Of(...)) is the first StartCalc statement (before base.StartCalc), the six Inputs exist with the
	// _PortSize defaults, the entry path calls proposeSize, every entry order is Contracts.UserSpecified (Send(n) on a Default
	// order is ignored by MultiCharts) and every entry Send carries the quantity.
	static void SizerMigrationChecks(List<string> files)
	{
		var batch = new HashSet<string>(SizerBatches(), StringComparer.Ordinal);
		var layers = new HashSet<string>(NoOrderLayers(), StringComparer.Ordinal);
		int layerSeen = 0, inheritSeen = 0;
		var entryRx = new Regex(@"(\w+)\s*=\s*OrderCreator\.(\w+)\(\s*new\s+SOrderParameters\((?<p>[^;]*?)EOrderAction\.(Buy|SellShort)\s*\)\s*\)");
		var outside = new List<string>();
		int seen = 0, sends = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path).Replace(".Strategy.CS", "");
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			bool calls = code.Contains("sizerNeeds(") || code.Contains("proposeSize(");
			if (SizerInheritors2.ContainsKey(name))
			{
				inheritSeen++;
				Check(Regex.IsMatch(code, @"class\s+" + name + @"\s*:\s*" + SizerInheritors2[name] + @"\b") && batch.Contains(SizerInheritors2[name]) && !calls
					&& !Regex.IsMatch(code, @"\bScaleQty\b|\bESandbox\w*|\bequityAvailable\(|\briskOverBudget\(|\briskBudgetOk\(|Cfg\.contracts\b|\bbudget\(|OrderCreator\.")
					&& File.ReadAllText(path).Contains("// Size: inherited from " + SizerInheritors2[name] + ": the #159 shared sizer"),
					name + " (T-SR2) inherits the sizer from " + SizerInheritors2[name] + " and has no sizing or orders of its own");
				continue;
			}
			if (layers.Contains(name))
			{
				layerSeen++;
				Check(!calls && !Regex.IsMatch(code, @"OrderCreator\.|\bbudget\(|riskBudgetOk\(|riskOverBudget\(|equityAvailable\(|\bESandbox\w*|Cfg\.contracts\b")
					&& (!code.Contains("exitPlan(") || code.Contains("exitPlan(buy, entry, stop, qty, mkt, name);")) && File.ReadAllText(path).Contains("// Size: none: this module sends no order"),
					name + " (T-SR2 no-order layer) has no orders, no sizer, no budget template; its arm() template takes q; the header says it sends no order");
				continue;
			}
			if (!batch.Contains(name)) { if (calls && name != "_CustomSignal") outside.Add(name); continue; }
			seen++;
			string risk = name == "_PS_02_BalanceBreakClose" ? "RiskFractionPct" : "RiskPct";   // S7: PS-02's RiskFractionPct reads as RiskPct
			string start = MethodBody(code, @"protected\s+override\s+void\s+StartCalc\s*\(\s*\)");
			string needs = "sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, " + risk + ", MaxAdvPct, FixedContracts, AdvDataStream));";
			string first = start.IndexOf('{') >= 0 ? start.Substring(start.IndexOf('{') + 1).TrimStart() : "";
			Check(first.StartsWith(needs, StringComparison.Ordinal) && start.IndexOf("base.StartCalc();", StringComparison.Ordinal) > start.IndexOf(needs, StringComparison.Ordinal),
				name + " (T-SR2) calls " + needs + " first in StartCalc, before base.StartCalc");
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+ESizingMode\s+SizingMode\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+AllocationPct\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+" + risk + @"\b")
				&& Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+MaxAdvPct\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+int\s+FixedContracts\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+int\s+AdvDataStream\b"),
				name + " (T-SR2) declares the six sizer Inputs (§7.8.1 item 9)");
			Check(code.Contains("SizingMode = ESizingMode.ThreeCap;") && code.Contains("AllocationPct = _PortSize.AllocationPctClassDefault;") && code.Contains("MaxAdvPct = _PortSize.MaxAdvPctDefault;")
				&& code.Contains("FixedContracts = _PortSize.FixedContractsDefault;") && (risk != "RiskPct" || code.Contains("RiskPct = _PortSize.RiskPctDefault;"))
				&& (SizerFollowup.ContainsKey(name)
					? code.Contains("AdvDataStream = DEFAULT_ADV_DATA_STREAM;") && code.Contains("public const int DEFAULT_ADV_DATA_STREAM = " + SizerFollowup[name] + ";") && !code.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;")
					: code.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;")),
				name + " (T-SR2) sizer Input defaults are the #177 _PortSize defaults (ThreeCap, class allocation; AdvDataStream unset so it fails loudly, or the pr191-sizing-followup §3.3 daily Data index)");
			bool helper = code.Contains("private bool sized(double entry, double stop) { m_q = proposeSize(");
			Check(Regex.IsMatch(code, @"\bproposeSize\(") && (!helper || Regex.Matches(code, @"\bsized\(").Count >= 2), name + " (T-SR2) sizes its entries through proposeSize" + (helper ? " (its sized() helper is called on the entry path)" : ""));
			Check(!Regex.IsMatch(code, @"\bScaleQty\b|\bESandbox\w*|_SandboxRules\.|\bequityAvailable\(|\briskOverBudget\(|\briskBudgetOk\(|Cfg\.contracts\b|riskBudgetFraction|\[Obsolete"),
				name + " (T-SR2) has no ScaleQty, ESandbox enums, equityAvailable / risk-budget checks or [Obsolete] members left");
			foreach (Match m in entryRx.Matches(code))
			{
				string v = m.Groups[1].Value, creator = m.Groups[2].Value;
				if (m.Groups["p"].Value.Contains("OrderExit")) continue;
				Check(m.Groups["p"].Value.Contains("Contracts.UserSpecified"), name + " (T-SR2) entry order " + v + " is Contracts.UserSpecified (MC ignores Send(n) on a Default order)");
				int want = creator.StartsWith("Market", StringComparison.Ordinal) ? 1 : 2;
				foreach (Match s in new Regex(@"\b" + Regex.Escape(v) + @"\b[^;\n]{0,16}?\.Send\s*\(").Matches(code))
				{
					sends++;
					List<string> al = CallArgs(code, s.Index + s.Length - 1);
					int n = al.Count == 1 && al[0].Length == 0 ? 0 : al.Count;
					string args = string.Join(", ", al);
					Check(n == want, name + " (T-SR2) " + v + ".Send(" + args + ") carries the sized quantity (" + want + " argument" + (want == 1 ? "" : "s") + ")");
				}
			}
		}
		Check(seen == SizerBatches().Length, "T-SR2 batches 1-5: all " + SizerBatches().Length + " strategies found (" + seen + ")");
		Check(inheritSeen == SizerInheritors2.Count, "T-SR2 batches 2-5: all " + SizerInheritors2.Count + " inheritors found (" + inheritSeen + ")");
		Check(layerSeen == NoOrderLayers().Length, "T-SR2 batches 2-5: all " + NoOrderLayers().Length + " no-order layers found (" + layerSeen + ")");
		Check(outside.Count == 0, "T-SR2: only batch strategies call sizerNeeds / proposeSize (" + string.Join(", ", outside) + ")");
		Check(sends >= 200, "T-SR2 batches 1-5: entry Sends checked for the quantity: " + sends);
	}

	static FieldInfo FieldUp(Type t, string name)
	{
		for (Type b = t; b != null; b = b.BaseType) { FieldInfo f = b.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly); if (f != null) return f; }
		return null;
	}

	static MethodInfo MethodUp(Type t, string name, int args)
	{
		for (Type b = t; b != null; b = b.BaseType)
			foreach (MethodInfo m in b.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
				if (m.Name == name && m.GetParameters().Length == args) return m;
		return null;
	}

	/// <summary>A batch-1 strategy on the stub chart, Data1 an ES future with the M-INSTR fields set (Day 1, so BarsOfData(2), the same
	/// stub, passes as the daily ADV series).</summary>
	static object NewStubStrategy(Type t)
	{
		object o = Activator.CreateInstance(t, new object[] { null });
		object bars = FieldUp(t, "Bars").GetValue(o);
		object info = bars.GetType().GetProperty("Info").GetValue(bars);
		Type it = info.GetType();
		it.GetProperty("Category").SetValue(info, Enum.Parse(it.GetProperty("Category").PropertyType, "Future"));
		it.GetProperty("Name").SetValue(info, "ESH24"); it.GetProperty("Exchange").SetValue(info, "CME"); it.GetProperty("SessionName").SetValue(info, "CME US Index Futures ETH");
		it.GetProperty("BigPointValue").SetValue(info, 50.0); it.GetProperty("PointValue").SetValue(info, 0.5); it.GetProperty("MinMove").SetValue(info, 25.0); it.GetProperty("PriceScale").SetValue(info, 100.0);
		Type rt = it.GetProperty("Resolution").PropertyType;
		it.GetProperty("Resolution").SetValue(info, Activator.CreateInstance(rt, Enum.Parse(rt.GetField("Type").FieldType, "Day"), 1));
		object a2 = it.GetProperty("ASymbolInfo2").GetValue(info);
		Type at = a2.GetType();
		at.GetField("PriceScale").SetValue(a2, 0.01); at.GetField("BigPointValue").SetValue(a2, 50.0); at.GetField("SymbolRoot").SetValue(a2, "ES");
		at.GetField("SymbolCurrency").SetValue(a2, Enum.Parse(at.GetField("SymbolCurrency").FieldType, "eMTPA_MCSC_USD"));
		FieldUp(t, "InitialCapital").SetValue(o, 100000.0);
		return o;
	}

	// T-SR2 batch 1 runtime probes on the built SandboxLib: each strategy's own StartCalc, with its default Inputs, fails loudly with
	// "AdvDataStream is not set (0)" (sizerNeeds runs before base.StartCalc, so the sizer starts); with AdvDataStream 2 the sizer starts
	// and a proposal in ADV warm-up returns 0 and is counted in the skip log as "size 0 (AdvWarmup)".
	static void SizerMigrationProbes(string dll)
	{
		Assembly a = null;
		try { a = Assembly.LoadFrom(Path.GetFullPath(dll)); } catch (Exception) { }
		Check(a != null, "SandboxLib loads for the T-SR2 sizer probes");
		if (a == null) return;
		var probe = new List<string>(SizerBatches()); probe.AddRange(SizerInheritors2.Keys);
		foreach (string name in probe)
		{
			Type t = a.GetType("PowerLanguage.Strategy." + name);
			Check(t != null, name + " type found in SandboxLib");
			if (t == null) continue;
			MethodInfo start = MethodUp(t, "StartCalc", 0);
			object o = NewStubStrategy(t);
			if (SizerFollowup.ContainsKey(name))
			{   // pr191-sizing-followup §3.3: the default is the daily Data index; unset it to probe the loud failure
				Check((int)t.GetProperty("AdvDataStream").GetValue(o) == SizerFollowup[name], name + " AdvDataStream defaults to Data" + SizerFollowup[name] + " (pr191-sizing-followup §3.3)");
				t.GetProperty("AdvDataStream").SetValue(o, 0);
			}
			string thrown = null;
			try { start.Invoke(o, null); } catch (TargetInvocationException e) { thrown = e.InnerException is ArgumentException ? e.InnerException.Message : e.InnerException.GetType().Name + ": " + e.InnerException.Message; }
			Check(thrown != null && thrown.StartsWith("SIZE Error: ", StringComparison.Ordinal) && thrown.Contains("@ESH24: AdvDataStream is not set (0)"),
				name + " with AdvDataStream unset throws from StartCalc: " + (thrown == null ? "nothing" : thrown.Split('\n')[0]));
			o = NewStubStrategy(t);
			t.GetProperty("AdvDataStream").SetValue(o, 2);
			PropertyInfo tl = t.GetProperty("TraceLevel");
			tl.SetValue(o, Enum.Parse(tl.PropertyType, "Info"));
			try { start.Invoke(o, null); }
			catch (TargetInvocationException e) { if (e.InnerException.Message.Contains("SIZE ")) Check(false, name + " sizer refused a daily Data2: " + e.InnerException.Message); }   // later stub-chart refusals (host inputs) are not the sizer's
			Check(FieldUp(t, "m_adv").GetValue(o) != null, name + " with AdvDataStream 2 starts the sizer (ADV20 feed built)");
			if (FieldUp(t, "m_adv").GetValue(o) == null) continue;
			object q = MethodUp(t, "proposeSize", 4).Invoke(o, new object[] { 1, 5000.0, 4990.0, double.NaN });
			FieldInfo tf = null;   // the base's SkipTally m_skip (a host may declare its own m_skip, e.g. A2-56's bool)
			for (Type b = t; b != null && tf == null; b = b.BaseType) { FieldInfo f = b.GetField("m_skip", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly); if (f != null && f.FieldType.GetMethod("RunLine") != null) tf = f; }
			object tally = tf.GetValue(o);
			string run = (string)tally.GetType().GetMethod("RunLine").Invoke(tally, null);
			Check((int)q == 0 && run == "skip summary (run): size 0 (AdvWarmup)=1, total=1", name + " ADV warm-up proposal is q 0 and logged as a skip: " + run);
			if (name == "_A2_69_KaufmanThreeDay")
			{   // no daily ATR20 yet: arm() skips (q 0) before any state change or Send (m_le is null on the stub, so a Send would throw)
				FieldUp(t, "m_longSetup").SetValue(o, true);
				string err = null;
				try { MethodUp(t, "arm", 3).Invoke(o, new object[] { 1, 5000.0, "close" }); } catch (TargetInvocationException e) { err = e.InnerException.GetType().Name; }
				Check(err == null && (int)FieldUp(t, "m_q").GetValue(o) == 0 && !(bool)FieldUp(t, "m_longSetup").GetValue(o) && (DateTime)FieldUp(t, "m_entryDay").GetValue(o) == DateTime.MinValue,
					"A2_69 with no daily ATR20 skips the entry (q 0, setup cleared, no entry day, no Send): " + (err ?? "ok"));
			}
		}
	}

	static string MethodBody(string code, string signature)
	{
		Match m = new Regex(signature + @"\s*\{").Match(code);
		if (!m.Success) return "";
		int depth = 0;
		for (int j = m.Index + m.Length - 1; j < code.Length; j++)
		{
			if (code[j] == '{') depth++;
			else if (code[j] == '}' && --depth == 0) return code.Substring(m.Index, j + 1 - m.Index);
		}
		return "";
	}

	// Unit probes of the shared gate rule (the built SandboxLib): a gate needs exactly the inputs its GateAllows arm reads,
	// a missing input is reported as not ready, and no gate throws on missing (NaN / 0) inputs.
	static void GateRuleProbes(string dll)
	{
		Type rules = null, gateT = null;
		try { Assembly a = Assembly.LoadFrom(Path.GetFullPath(dll)); rules = a.GetType("PowerLanguage.Function._EntryGates"); gateT = a.GetType("PowerLanguage.Function.EEntryGate"); }
		catch (Exception ex) { Console.WriteLine("  gate probe load: " + ex.Message); }
		Check(rules != null && gateT != null, "SandboxLib _EntryGates loads for the gate probes");
		if (rules == null || gateT == null) return;
		MethodInfo allows = rules.GetMethod("GateAllows"), needs = rules.GetMethod("GateNeeds"), notReady = rules.GetMethod("GateNotReady");
		Func<object, bool, double, double, double, double, double, double, double, int, bool> A = (g, buy, c, poc, hi, lo, atr, sma, prev, fam) =>
			(bool)allows.Invoke(null, new object[] { g, buy, c, poc, hi, lo, atr, sma, prev, fam });
		foreach (object g in Enum.GetValues(gateT))
		{
			string n = g.ToString();
			// A setup every gate allows for a buy: close above the prior POC and the SMA, a narrow session, three families.
			double c = 100, poc = 99, hi = 100.5, lo = 100.2, atr = 2, sma = 95, prev = 98; int fam = 3;
			bool readsPoc = false, readsSma = false, readsFam = false, threw = false;
			try
			{
				bool baseOk = A(g, true, c, poc, hi, lo, atr, sma, prev, fam);
				readsPoc = baseOk != A(g, true, c, double.NaN, hi, lo, atr, sma, prev, fam);
				readsSma = baseOk != A(g, true, c, poc, hi, lo, atr, double.NaN, prev, fam);
				readsFam = baseOk != A(g, true, c, poc, hi, lo, atr, sma, prev, 0);
				foreach (bool buy in new[] { true, false })
				{
					A(g, buy, c, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, 0);
					A(g, buy, c, 0, 0, 0, 0, 0, 0, 0);
				}
			}
			catch (Exception) { threw = true; }
			Check(!threw, n + ": GateAllows does not throw on missing inputs");
			object[] args = { g, false, false, false, false };
			needs.Invoke(null, args);
			bool own = (bool)args[2], daily = (bool)args[3], dvp = (bool)args[4];
			Check(own == readsPoc && daily == readsSma && dvp == readsFam,
				n + ": GateNeeds(ownRth " + own + ", daily " + daily + ", dvp " + dvp + ") matches what GateAllows reads (poc " + readsPoc + ", sma " + readsSma + ", families " + readsFam + ")");
			Func<double, double, double, double, bool, string> R = (p, s, pr, at, d) => (string)notReady.Invoke(null, new object[] { g, p, s, pr, at, d });
			bool atrGate = n == "Balance" || n == "DayType" || n == "Noise" || n == "Compression";
			Check(R(poc, sma, prev, atr, true) == null, n + ": ready with every input present");
			if (readsPoc) Check(R(double.NaN, sma, prev, atr, true) != null, n + ": not ready without the prior RTH profile");
			if (readsSma) Check(R(poc, double.NaN, prev, atr, true) != null, n + ": not ready without the daily SMA200");
			if (readsFam) Check(R(poc, sma, prev, atr, false) != null, n + ": not ready with the DVP engine off");
			if (atrGate) Check(R(poc, sma, prev, double.NaN, true) != null, n + ": not ready without ATR(14)");
			if (n == "Off") Check(!own && !daily && !dvp && R(double.NaN, double.NaN, double.NaN, double.NaN, false) == null, "Off: needs nothing and is always ready");
		}
		// T-SR1 follow-up pin (Analyst PS-23 parity question): ValueMigration with no usable prior RTH profile is NOT ready and never allows,
		// on either side, whatever the close; the migration to _EntryGates must not turn a missing profile into an allow.
		object vm = Enum.Parse(gateT, "ValueMigration");
		foreach (double missing in new[] { double.NaN, 0.0, -1.0 })
		{
			Check((string)notReady.Invoke(null, new object[] { vm, missing, 95.0, 98.0, 2.0, true }) != null, "ValueMigration: not ready with prior POC " + missing);
			bool nanPoc = double.IsNaN(missing);
			if (nanPoc) foreach (bool buy in new[] { true, false })
				Check(!A(vm, buy, 100, missing, 100.5, 100.2, 2, 95, 98, 3), "ValueMigration: no prior POC never allows a " + (buy ? "buy" : "sell"));
		}
		object comp = Enum.Parse(gateT, "Compression");
		object[] ca = { comp, true, false, false, false }; needs.Invoke(null, ca);
		Check((bool)ca[3], "Compression with compressionUsesDaily (PS-01) needs the daily context");
	}

	// Analyst MC17 run (A2-15 aborted): the sandbox workspaces use MaxBarsBack 49, so a Data1 series read Bars.X[i] with a
	// computed index (or a literal past 49) aborts the study. Deep Data1 history comes from the engine ring through lbBar().
	// Computed-index reads that stay within 49 are listed with their bound. Owner 2026-11-16: the original ten are checked too.
	const int SandboxMaxBarsBack = 49;
	static readonly Dictionary<string, string> BoundedLookback = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "_A2_58_FastInSlowFade.Strategy.CS", @"\bslow\s*=\s*(\d+)" },        // sma(Cfg.slow) on Data2; Cfg.fast is smaller
		{ "_AV_08_PeriodAvwapLayer.Strategy.CS", @"\bhostLookback\s*=\s*(\d+)" }, // Bars.High/Low[1..Cfg.hostLookback] on Data1
		{ "_PS_25_AcceptBeyondRail.Strategy.CS", @"\bMaxAcceptN\s*=\s*(\d+)" },  // Bars.High/Low/Close/Time[0..AcceptN] on Data1; AcceptN is validated 1..MaxAcceptN in StartCalc (spec 07 rev 1.2)
	};
	static void LookbackChecks(List<string> files)
	{
		var d1 = new Regex(@"\bBars\.(Time|Close|Open|High|Low|Volume|Ticks|UpTicks|DownTicks)\[\s*([^\]]+?)\s*\]");
		var dn = new Regex(@"\bBarsOfData\(\s*\d+\s*\)\.(Time|Close|Open|High|Low|Volume|Ticks|UpTicks|DownTicks)\[\s*([^\]]+?)\s*\]");
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			var bad = new List<string>();
			bool d2computed = false;
			bool computed = false;
			foreach (Match m in d1.Matches(code))
			{
				int lit;
				if (int.TryParse(m.Groups[2].Value, out lit)) { if (lit > SandboxMaxBarsBack) bad.Add(m.Value); continue; }
				if (BoundedLookback.ContainsKey(name)) computed = true; else bad.Add(m.Value);
			}
			foreach (Match m in dn.Matches(code))
			{
				int lit;
				if (!int.TryParse(m.Groups[2].Value, out lit)) { d2computed = true; computed = true; }
				else if (lit > SandboxMaxBarsBack) bad.Add(m.Value);
			}
			Check(bad.Count == 0, name + " reads Data1 history only within MaxBarsBack " + SandboxMaxBarsBack + " (deeper reads go through lbBar): " + string.Join(", ", bad.ToArray()));
			if (code.Contains("lbBar("))
				Check(Regex.IsMatch(code, @"requireRing\(\s*1\s*,"), name + " uses lbBar and asks for a Data1 ring in StartCalc");
			if (code.Contains("d2Bar("))
				Check(Regex.IsMatch(code, @"requireRing\(\s*2\s*,"), name + " uses d2Bar and asks for a Data2 ring in StartCalc");
			if (computed)
			{
				string rx;
				Match b = BoundedLookback.TryGetValue(name, out rx) ? Regex.Match(code, rx) : Match.Empty;
				int bound;
				Check(b.Success && int.TryParse(b.Groups[1].Value, out bound) && bound <= SandboxMaxBarsBack, name + " reads history by a computed index with a known bound within MaxBarsBack");
			}
		}
	}

	// Analyst MC17 run (A2-13): DevelopingSource is an [Input], so a value assigned in Create() is replaced by the value saved
	// with the chart's study instance. A sandbox study that needs the Own RTH engine re-applies it in StartCalc.
	static void OwnSourceChecks(List<string> files)
	{
		var ownRx = new Regex(@"DevelopingSource\s*=\s*EDevelopingSource\.Own");
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			if (OriginalTen.Contains(name)) continue;
			string code = WithoutMethod(Regex.Replace(File.ReadAllText(path), @"//[^\n]*", ""), "applyGateNeeds");
			if (!ownRx.IsMatch(MethodBody(code, @"void\s+Create\s*\(\s*\)"))) continue;
			string start = MethodBody(code, @"void\s+StartCalc\s*\(\s*\)");
			Match own = ownRx.Match(start);
			int b = start.IndexOf("base.StartCalc()", StringComparison.Ordinal);
			Check(own.Success && b > own.Index, name + " sets DevelopingSource = Own in Create and re-applies it in StartCalc before base.StartCalc()");
		}
	}

	// Analyst MC17 run (A2-32 / A2-35 traded once, then never again): sandboxBook ran before the day reset, so after the first
	// fill Step returned Done on every later bar. Every sandboxBook re-arms m_resting.Filled at the trading-day change before Step.
	static void BookChecks(List<string> files)
	{
		var rearm = new Regex(@"if\s*\(\s*bookDay\s*!=\s*m_bookDay\s*\)\s*\{\s*m_bookDay\s*=\s*bookDay;\s*m_resting\.Filled\s*=\s*false;");
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			if (OriginalTen.Contains(name)) continue;
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			if (!code.Contains("m_resting.Step(")) continue;
			string book = MethodBody(code, @"bool\s+sandboxBook\s*\(\s*\)");
			Match m = rearm.Match(book);
			int rest = book.IndexOf("m_resting.Step(", StringComparison.Ordinal);
			Check(m.Success && rest > m.Index, name + " sandboxBook re-arms the one-trade-per-day state at the trading-day change before Step");
		}
	}

	// Owner 2026-11-16: every sandbox study that reads DailyContext.Atr20d carries the 20-day ATR over the roll
	// (DailyConfig.atrRestartOnRoll = false, PR #46); the default reseed left Atr20d NaN ~20 sessions after each roll.
	// Reads inside the default-off hostGate arms are excluded (PS-01's Compression arm).
	static void AtrRollChecks(List<string> files)
	{
		int readers = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string code = WithoutMethod(Regex.Replace(File.ReadAllText(path), @"//[^\n]*", ""), "hostGate");
			if (!Regex.IsMatch(code, @"\bAtr20d\b")) continue;
			readers++;
			Check(Regex.IsMatch(code, @"DailyConfig\.atrRestartOnRoll\s*=\s*false\s*;"), name + " reads Atr20d and sets DailyConfig.atrRestartOnRoll = false");
		}
		Check(readers >= 32, "Atr20d readers found: " + readers);
	}

	static string Src(List<string> files, string stem)
	{
		foreach (string p in files) if (Path.GetFileName(p).StartsWith(stem, StringComparison.Ordinal)) return Regex.Replace(File.ReadAllText(p), @"//[^\n]*", "");
		return "";
	}

	// Analyst MC17 (A2-30 balance lines dated on exchange holidays): a no-RTH Globex date (holiday halt, abbreviated Good Friday)
	// is not a trading day for prior-RTH bookkeeping, held-day counts or the A2-14 daily close; AV-05 reads its gap on the first RTH bar.
	static void CalendarKeyChecks(List<string> files)
	{
		Check(Regex.IsMatch(Src(files, "_A2_30_"), @"if \(IsNoRthDay\(day\)\) m_hi = m_lo = double\.NaN; else remember\(\);"), "A2-30 skips remember() on a no-RTH Globex date");
		Check(Src(files, "_LE_06_").Contains("Session.priorRthClose > 0 && !IsNoRthDay(day)"), "LE-06 does not add the carried prior close on a no-RTH date");
		string sw04Hold = Regex.Replace(Src(files, "_SW_04_"), @"//[^\n]*", "");   // spec 52 Rev 1.2 section 12 (a): replaces "SW-04 counts RTH days held"; GX MaxHoldDays counts open trading dates (weekends and calendar-closed dates skipped)
		Check(sw04Hold.Contains("GxConfig.MaxHoldDays = HoldSessions - 1;") && sw04Hold.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && !sw04Hold.Contains("m_held"), "SW-04 hold: GX MaxHoldDays = HoldSessions - 1 under HoldOvernight (no m_held day count)");
		string av5 = Src(files, "_AV_05_");
		Check(av5.Contains("if (m_alive && !IsNoRthDay(day)) m_held++;"), "AV-05 counts RTH days held");
		Check(Regex.IsMatch(av5, @"if \(!m_gapChecked && IsRth\(\) && Session != null && Session\.rthOpen > 0\)"), "AV-05 reads the gap on the first RTH bar, not at the rollover");
		string a14 = Src(files, "_A2_14_");
		// Coder 2026-11-22: A2-14 now builds daily bars from Data1 and keys the holiday test on the Globex trading date (m_day).
		Check(a14.IndexOf("IsNoRthDay(m_day)", StringComparison.Ordinal) >= 0 && a14.IndexOf("IsNoRthDay(m_day)", StringComparison.Ordinal) < a14.IndexOf("m_closes.Insert(0", StringComparison.Ordinal), "A2-14 does not treat a holiday session bar as a daily close");
		string a15 = Src(files, "_A2_15_");
		Check(a15.Contains("averageTrueRange(BarsOfData(2), 14)") && !a15.Contains("averageTrueRange(Bars, 14)"), "A2-15 ATR5 is ATR(14) of the 5-minute Data2 stream");
		Check(Regex.Matches(a15, @"skewLine\(").Count >= 5, "A2-15 writes a skew journal line for every evaluated setup");
		Check(a15.Contains("legWindow(side, out t0, out t1)") && a15.Contains("RangeProfile(1, t0, t1)"), "A2-15 leg is origin to extreme, not acceptance to now");
		Check(Src(files, "_A2_35_").Contains("if (flatByDue(-1, out _)) return;"), "A2-35 sends no entry after that day's flat-by cutoff");
	}

	static readonly HashSet<string> NoEtClock = new HashSet<string>(StringComparer.Ordinal) { "_A2_49_MiddayBreakout.Strategy.CS", "_A2_57_TwoTimeframeTurn.Strategy.CS" };

	// Owner 2026-11-22 11:03 CT ("Switch all 19 to hold overnight"): studies whose idea is multi-day or overnight by its catalogue
	// entry. Their arm() template selects HoldOvernight, and no mustFlatten / flatByEarlyCloseDue / sandbox flat-by path closes them intraday.
	static readonly HashSet<string> HoldOvernightByOwner = new HashSet<string>(StringComparer.Ordinal)
	{
		"AV-04", "AV-09", "LE-01", "LE-02", "LE-03", "LE-05", "LE-06", "LE-07", "PF-01", "PF-08",
		"SW-04", "VX-01", "VX-02", "VX-03", "VX-04", "VX-05", "VX-08", "YV-03", "YV-09",
	};

	static string StudyId(string name) { string[] p = name.Split('_'); return p.Length > 2 ? p[1] + "-" + p[2] : name; }

	// Analyst MC17 (A2-35 held over Good Friday 2023): the flat-by cutoff is that day's session end minus 5 minutes.
	// Owner 2026-11-22: every futures study that selects GX FlatBy reaches GX's flat-by from CalcBar through exitBar(), and the owner's
	// multi-day studies (HoldOvernightByOwner) hold overnight. GX itself handles early closes and holiday halts (PR #146), so no study runs a second early-flat path.
	static void EarlyFlatChecks(List<string> files)
	{
		int gx = 0, mf = 0, hold = 0, flatBy = 0, own = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			bool futures = Regex.IsMatch(code, @"class _\w+ : (?!_CustomSignal\b|_VolumeProfileBase\b)\w+");
			if (!NoEtClock.Contains(name))
				Check(!Regex.IsMatch(code, @"_SandboxRules\.PastFlat\((sessionClock|tod\b|todNow\b)"), name + " uses the date-aware PastFlat");
			if (!futures) continue;
			string id = StudyId(name);
			if (HoldOvernightByOwner.Contains(id))
			{
				hold++;
				Check(!code.Contains("ESessionExit.FlatBy") && Regex.IsMatch(code, @"GxConfig\.SessionExit = ESessionExit\.HoldOvernight;"), name + " is multi-day by the owner's ruling and its arm() selects HoldOvernight only");
				Check(!code.Contains("mustFlatten()") && !code.Contains("flatByEarlyCloseDue") && !code.Contains("flatWhy") && !Regex.IsMatch(code, @"bool flat = flatByDue\("), name + " has no intraday flat-by path that contradicts the overnight hold");
			}
			if (code.Contains("ESessionExit.FlatBy"))
			{
				flatBy++;
				string calc = MethodBody(code, @"void\s+CalcBar\s*\(\s*\)");
				int at = calc.IndexOf("exitBar();", StringComparison.Ordinal);
				Check(at >= 0, name + " selects GX FlatBy and CalcBar calls exitBar()");
				Match entry = Regex.Match(calc, @"hostGate\(|(?<![\w.])arm\(");
				Check(at >= 0 && (!entry.Success || at < entry.Index), name + " runs the flat-by path before any entry or GX arm in CalcBar");
			}
			if (code.Contains("ESessionExit.FlatBy") && code.Contains("exitBar();"))
			{
				gx++;
			}
			Check(!code.Contains("sandboxEarlyFlat"), name + " has no sandboxEarlyFlat: GX's own early-close flat-by is the one path (no double FLATBY)");
			// A study that flattens with its own orders at the cutoff never arms GX, so the two paths cannot both send an exit.
			if (code.Contains("ESessionExit.FlatBy") && Regex.IsMatch(code, @"bool flat = flatByDue\("))
			{
				own++;
				int arms = Regex.Matches(code, @"(?<![\w.])arm\(").Count - Regex.Matches(code, @"void arm\(").Count;
				Check(arms == 0, name + " flattens with its own orders and never arms GX (" + arms + " arm calls)");
				Check(code.Contains("flat-by: \" + flatWhy"), name + " journals its own flat-by exit with the flatByDue reason (GX EXIT CLOSE wording)");
			}
			int bare = Regex.Matches(code, @"mustFlatten\(\)").Count, paired = Regex.Matches(code, @"\(mustFlatten\(\) \|\| flatByEarlyCloseDue\(").Count;
			if (bare > 0)
			{
				mf++;
				Check(bare == paired, name + " pairs every mustFlatten() with flatByEarlyCloseDue");
			}
		}
		Check(flatBy == 141, "futures studies that select GX FlatBy: " + flatBy);   // 141: +1 PS-13 (spec 49 Rev 1.2 section 12: host exits moved to GX FlatBy). 140: -1 AV-03 (spec 46 Rev 1.2 section 12) drops the conditional ESessionExit.FlatBy literal for an unconditional HoldOvernight. 141: +1 A2-27 (spec 42 Rev 1.2 GX FlatBy). 140: +1 PS-12 (spec 38 Rev 1.2 GX FlatBy). 139: +1 A2-30 (spec 36 Rev 1.2). 138: +1 A2-13, -1 SW-01, -1 SW-05, +1 PS-21
		Check(gx == 141, "GX FlatBy studies with exitBar: " + gx + " (+1 PS-13 full-spec, -1 AV-03 swing hold, +1 A2-27 full-spec, +1 PS-12 full-spec, +1 A2-30, +1 A2-13, -1 SW-01, -1 SW-05 swing hold, +1 PS-21 full-spec)");
		Check(hold == HoldOvernightByOwner.Count && hold == 19 && gx == flatBy, "owner's multi-day studies set to HoldOvernight: " + hold + "; every FlatBy study calls exitBar()");
		Check(own == 1, "own-order flat-by studies that select GX FlatBy (YV-11): " + own);
		Check(mf >= 8, "mustFlatten studies found: " + mf);   // 8: A2-27 (spec 42 Rev 1.2) drops the host sendExits mustFlatten path and flattens through GX FlatBy only. 9: A2-30 (spec 36 Rev 1.2, B1) drops the host sendExits mustFlatten path and flattens through GX FlatBy only. 10: OF-01, A2-12, AV-11 and A2-13 (spec 23 Rev 1.2) full-spec rebuilds flatten through GX FlatBy only
	}

	// Owner 2026-11-22 11:48 CT ("Keep all 5 holding overnight"): holds approved although the catalogue entry window is intraday.
	// A2-46, SW-05 and YV-10 hold overnight with MaxHoldDays 1; DV-16 and VW-07 are journal-only layers whose unused arm()
	// template holds with MaxHoldDays 5. Code unchanged; their headers describe the hold and cite the ruling.
	static readonly HashSet<string> HoldApprovedByOwner = new HashSet<string>(StringComparer.Ordinal) { "A2-46", "SW-05", "YV-10", "DV-16", "VW-07" };

	// Top-level arguments of the call whose '(' is at open.
	static List<string> CallArgs(string code, int open)
	{
		var args = new List<string>(); int depth = 0; var cur = new System.Text.StringBuilder();
		for (int j = open; j < code.Length; j++)
		{
			char ch = code[j];
			if (ch == '(' || ch == '[' || ch == '{') { if (++depth == 1) continue; }
			else if (ch == ')' || ch == ']' || ch == '}') { if (--depth == 0) { args.Add(cur.ToString().Trim()); return args; } }
			else if (ch == ',' && depth == 1) { args.Add(cur.ToString().Trim()); cur.Clear(); continue; }
			cur.Append(ch);
		}
		return args;
	}

	// Owner 2026-11-22 ("fix the flat-by gaps", AV-02 held intraday trades for 10 sessions): only approved studies may select a GX
	// hold. A study selects a hold when its arm() sets HoldOvernight unconditionally, or sets it on a hold/holdDays argument and some
	// arm(...) call passes true or a positive count. Approved: the owner's 19 multi-day studies, a header whose exit line says
	// "Hold up to N sessions" / "MaxHoldDays is N" with N >= 2, or the owner's five approved holds above.
	static void HoldChecks(List<string> files)
	{
		int holds = 0, byHeader = 0, approved = 0; int maxHold1 = 0;
		var headerHold = new Regex(@"^// Exit orders:[^\n]*?(?:Hold up to (\d+) sessions|MaxHoldDays is (\d+))", RegexOptions.Multiline);
		foreach (string path in files)
		{
			string name = Path.GetFileName(path), text = File.ReadAllText(path);
			string code = Regex.Replace(Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//[^\n]*", "");
			string id = StudyId(name);
			var sets = Regex.Matches(code, @"GxConfig\.SessionExit = ([^;]*);");
			bool always = false, maybe = false;
			foreach (Match s in sets)
			{
				string v = s.Groups[1].Value.Trim();
				if (v == "ESessionExit.HoldOvernight") always = true;
				else if (v.Contains("ESessionExit.HoldOvernight")) maybe = true;
			}
			bool holdCall = false;
			foreach (Match m in Regex.Matches(code, @"(?<![\w.])arm\("))
			{
				if (Regex.IsMatch(code.Substring(Math.Max(0, m.Index - 6), Math.Min(6, m.Index)), @"void\s+$")) continue;
				List<string> a = CallArgs(code, m.Index + m.Length - 1);
				string last = a.Count > 0 ? a[a.Count - 1] : "";
				if (last != "false" && last != "0" && !last.StartsWith("\"") && !last.Contains("?")) holdCall = true;
			}
			if (!(always || (maybe && holdCall))) continue;
			holds++;
			bool owner = HoldOvernightByOwner.Contains(id), approved5 = HoldApprovedByOwner.Contains(id), header = false;
			Match h = headerHold.Match(text);
			if (h.Success) { int n; header = int.TryParse(h.Groups[1].Success ? h.Groups[1].Value : h.Groups[2].Value, out n) && n >= 2; }
			if (!owner && header) byHeader++;
			if (approved5) approved++;
			Check(owner || header || approved5, name + " selects a GX hold (HoldOvernight) but is not an approved multi-day study");
			if (approved5) Check(text.Contains("owner decision 2026-11-22: keep holding overnight") && !text.Contains("Flat at the session value end") && !text.Contains("flat at the next session's value end"), name + " header describes the overnight hold and cites the owner's ruling");
			// GX PR #151: MaxHoldDays counts trading sessions, so the 1-day hold ends at the next trading session's flat-by cutoff.
			if (approved5 && text.Contains("MaxHoldDays 1 closes it"))
			{
				maxHold1++;
				Check(text.Contains("MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date)")
					&& !text.Contains("first bar dated the next calendar day"), name + " header describes MaxHoldDays 1 in trading sessions (GX #151)");
			}
		}
		Check(maxHold1 == 3, "MaxHoldDays 1 hold headers (A2-46, SW-05, YV-10): " + maxHold1);
		string av2 = Src(files, "_AV_02_");
		Check(av2.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && !av2.Contains("ESessionExit.HoldOvernight;") && av2.Contains("GxConfig.MaxHoldDays = 0;"), "AV-02 is intraday: GX FlatBy, no overnight hold");
		Check(holds == 36 && byHeader == 12 && approved == HoldApprovedByOwner.Count, "hold studies: " + holds + " (19 owner multi-day, " + byHeader + " multi-day by header, " + approved + " intraday-window holds approved by the owner)");
	}

	// Runtime probes on the semantic-compile assembly SandboxLib (reflection, so this project keeps no reference to it).
	static void RuntimeFlatChecks(string root)
	{
		string bin = Path.Combine(root, "tests", "SandboxCompile", "Generated", "bin");
		string dll = null; DateTime best = DateTime.MinValue;
		if (Directory.Exists(bin)) foreach (string p in Directory.GetFiles(bin, "SandboxLib.dll", SearchOption.AllDirectories)) { DateTime w = File.GetLastWriteTimeUtc(p); if (w > best) { best = w; dll = p; } }
		Check(dll != null, "SandboxLib.dll found for the runtime flat-by checks");
		if (dll == null) return;
		Assembly lib = Assembly.LoadFrom(dll);
		// T-SR3: the file sandbox/_SandboxRules.Function.CS is deleted; its type and the old sandbox enums must not come back (lint §B.4).
		Check(lib.GetType("PowerLanguage.Strategy._SandboxRules") == null, "T-SR3: _SandboxRules is deleted from SandboxLib");
		foreach (string gone in new[] { "ESandboxSide", "ESandboxGate", "ESandboxExit", "ERest" })
			Check(lib.GetType("PowerLanguage.Strategy." + gone) == null, gone + " is removed (T-SR2)");
		WiredStudyFlatProbes(lib);
		// Owner 2026-11-22 16:39 CT (A2-28): T1 halfway between entry and mu_major when the void is behind the entry.
		Type eng = lib.GetType("PowerLanguage.Function._ExitEngine");
		MethodInfo mid = eng == null ? null : eng.GetMethod("MidT1Points");
		Check(mid != null, "_ExitEngine.MidT1Points exists");
		if (mid != null)
		{
			Func<bool, double, double, double> M = (lg, en, tg) => (double)mid.Invoke(null, new object[] { lg, en, tg, 0.25 });
			Check(Math.Abs(M(true, 5000, 5010) - 5.0) < 1e-9 && Math.Abs(M(false, 5000, 4990) - 5.0) < 1e-9, "A2-28 mid T1: long and short midpoints, on the target side");
			Check(Math.Abs(M(true, 5000, 5010.25) - 5.25) < 1e-9 && Math.Abs(M(false, 5000, 4989.75) - 5.25) < 1e-9, "A2-28 mid T1: an odd tick count rounds the midpoint to the tick");
			Check(Math.Abs(M(true, 5000, 5000.5) - 0.25) < 1e-9, "A2-28 mid T1: a 2-tick target gives T1 one tick beyond the entry, one tick short of mu_major");
			Check(double.IsNaN(M(true, 5000, 5000.25)) && double.IsNaN(M(true, 5000, 4995)) && double.IsNaN(M(false, 5000, 5005)), "A2-28 mid T1: none when mu_major is under 2 ticks away or behind the entry");
		}
	}

	// Behaviour of the flat-by path a wired study runs (owner 2026-11-22; SR-8). Every wired study's arm() sets SessionExit = FlatBy and
	// FlatByHHMM = -1 (or flatByExchangeHhmm(its ET override)); GX resolves -1 from the regular-session row in the exchange zone
	// (ExitSession.ChooseFlatBy over the row's value end) and exitBar() lets GX close at the first FlatByHHMM after the fill. Early closes
	// and holiday halts are GX's (PR #146, tested in ExitEngineTests there).
	// Representative: OF-08 and RG-04 on @ES 1-minute (CME, Central exchange clock), a regular day and a fill after the cutoff.
	static void WiredStudyFlatProbes(Assembly rules)
	{
		Type es = rules.GetType("PowerLanguage.Function.ExitSession");
		MethodInfo choose = es == null ? null : es.GetMethod("ChooseFlatBy", new[] { typeof(int), typeof(bool), typeof(string), typeof(int) });
		MethodInfo deadline = es == null ? null : es.GetMethod("FlatByDeadline", new[] { typeof(DateTime), typeof(int) });
		Check(es != null && choose != null && deadline != null, "GX ExitSession.ChooseFlatBy and FlatByDeadline load from SandboxLib");
		if (es == null || choose == null || deadline == null) return;
		foreach (string study in new[] { "OF-08", "RG-04" })
		{
			object ch = choose.Invoke(null, new object[] { -1, true, "rth", 1500 });   // the ES row's value end, 15:00 CT
			int hhmm = (int)ch.GetType().GetField("Hhmm").GetValue(ch);
			Check(hhmm == 1455 && (string)ch.GetType().GetField("Source").GetValue(ch) == "rth", study + " on @ES (CME): FlatByHHMM -1 resolves to 14:55 exchange time, source rth (" + hhmm + ")");
			Func<DateTime, DateTime> Flat = fillCt => (DateTime)deadline.Invoke(null, new object[] { fillCt, hhmm });
			Check(Flat(new DateTime(2024, 6, 3, 10, 0, 0)) == new DateTime(2024, 6, 3, 14, 55, 0), study + " regular day 2024-06-03: a 10:00 CT fill flattens at 14:55 CT (15:55 ET)");
			Check(Flat(new DateTime(2024, 6, 3, 15, 10, 0)) == new DateTime(2024, 6, 4, 14, 55, 0), study + " a fill after the cutoff (15:10 CT) is held to the next session's 14:55 CT");
		}
	}

	// Removes the body of every method with this name (brace-matched), so default-off gate arms do not count as reads.
	static string WithoutMethod(string code, string method)
	{
		var rx = new Regex(@"\b" + method + @"\s*\([^)]*\)\s*\{");
		Match m;
		while ((m = rx.Match(code)).Success)
		{
			int depth = 0, end = code.Length - 1;
			for (int j = m.Index + m.Length - 1; j < code.Length; j++)
			{
				if (code[j] == '{') depth++;
				else if (code[j] == '}' && --depth == 0) { end = j; break; }
			}
			code = code.Substring(0, m.Index) + code.Substring(end + 1);
		}
		return code;
	}


	// Coder 2026-11-23: a fill-and-stop on the same bar leaves MarketPosition == 0, so a resting entry that only checks
	// position will resend unarmed. DV-11 had its own 8-bar loop. Every other GX priced entry resends only through
	// Rest(TradesToday), which already treats that same-bar fill as Done.
	static void FillBarUnarmedChecks(List<string> files, string root)
	{
		string dv11Path = Path.Combine(root, "sandbox", "_DV_11_VWAPTrendFailure.Strategy.CS");
		string dv11 = File.ReadAllText(dv11Path);
		string calc = MethodBody(dv11, @"void\s+CalcBar\s*\(\s*\)");
		Check(calc.IndexOf("if (m_arm > 0 && !GxArmed)", StringComparison.Ordinal) >= 0, "DV-11 refuses to resend a resting limit when GX is disarmed");
		Check(calc.IndexOf("if (GxFillBarStopped) m_done = true;", StringComparison.Ordinal) >= 0, "DV-11 ends the session after a fill-bar stop (header §6)");
		Check(calc.IndexOf("exitDisarm();", StringComparison.Ordinal) >= 0, "DV-11 calls exitDisarm when the resting limit expires unfilled");
		int unarmedAt = calc.IndexOf("if (m_arm > 0 && !GxArmed)", StringComparison.Ordinal);
		int sendLoop = unarmedAt >= 0 ? calc.IndexOf("sendLimit();", unarmedAt, StringComparison.Ordinal) : -1;
		int guardEnd = unarmedAt >= 0 ? calc.IndexOf("if (rollOn(1)", unarmedAt, StringComparison.Ordinal) : -1;
		Check(unarmedAt >= 0 && guardEnd > unarmedAt && (sendLoop < 0 || sendLoop > guardEnd), "DV-11 does not call sendLimit in the unarmed-arm clear");

		var ownLoop = new List<string>();
		int restToday = 0, restOld = 0, exitPlan = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileName(path);
			string text = File.ReadAllText(path);
			if (text.IndexOf("exitPlan(", StringComparison.Ordinal) < 0) continue;
			exitPlan++;
			string body = MethodBody(text, @"void\s+CalcBar\s*\(\s*\)");
			if (body.IndexOf("if (m_arm > 0)", StringComparison.Ordinal) >= 0 && body.IndexOf(".Send(", StringComparison.Ordinal) >= 0
				&& body.IndexOf("sandboxBook()", StringComparison.Ordinal) >= 0)
			{
				// A private countdown that resends after exitPlan, besides the book.
				if (body.IndexOf("if (m_arm > 0 && !GxArmed)", StringComparison.Ordinal) < 0
					&& body.IndexOf("if (!GxArmed)", StringComparison.Ordinal) < 0)
					ownLoop.Add(name);
			}
			if (text.IndexOf("m_resting.Step(", StringComparison.Ordinal) >= 0)
			{
				restToday++;
			}
		}
		Check(ownLoop.Count == 0, "every GX study with its own resting resend loop guards !GxArmed: " + string.Join(", ", ownLoop.ToArray()));
		Check(restOld == 0 && restToday > 0, "every GX resting-book caller uses RestingEntry.Step (TradesToday is read inside) (" + restToday + " studies)");
		Check(exitPlan > 50, "audited exitPlan sandbox studies: " + exitPlan);
		Check(File.ReadAllText(Path.Combine(root, "_EntryGates.Function.CS")).IndexOf("public ERestStep Step(int position, int entriesToday, int anchor, bool windowOpen)", StringComparison.Ordinal) >= 0, "RestingEntryState.Step(TradesToday) still detects a same-bar fill-and-stop");
	}

	// Comments and quoted names are removed so two placeholders that differ only by an order name still match.
	static string CalcBarKey(string text)
	{
		int i = text.IndexOf("void CalcBar(", StringComparison.Ordinal);
		if (i < 0) return "";
		int brace = text.IndexOf('{', i);
		if (brace < 0) return "";
		int depth = 0;
		int end = brace;
		for (int j = brace; j < text.Length; j++)
		{
			if (text[j] == '{') depth++;
			else if (text[j] == '}')
			{
				depth--;
				if (depth == 0) { end = j; break; }
			}
		}
		string body = text.Substring(brace, end - brace + 1);
		body = Regex.Replace(body, @"//[^\n]*", "");
		body = Regex.Replace(body, "\"[^\"]*\"", "\"\"");
		body = Regex.Replace(body, @"\d+(?:\.\d+)?", "");
		body = Regex.Replace(body, @"\s+", "");
		return body;
	}

	// T-R2 (m-instr §7.1 items 1 and 10, Confirmed by Ettienne 2026-11-22): the CME roll-date table is the roll rule. No sandbox
	// file uses Series / SeriesOrTable; every file that sets Table fills it from the profile (RollTableFromProfile = true in the
	// same statement line), keeps the non-futures Off line, and says Table on its header's Engine settings line.
	static void RollTableChecks(List<string> files)
	{
		int table = 0; var bad = new List<string>();
		foreach (string path in files)
		{
			string name = Path.GetFileName(path), text = File.ReadAllText(path);
			string code = Regex.Replace(text, @"//[^\n]*", "");
			if (Regex.IsMatch(code, @"ERollDetection\.(Series|SeriesOrTable)\b")) bad.Add(name + " uses Series / SeriesOrTable");
			if (!Regex.IsMatch(code, @"RollDetection\s*=\s*ERollDetection\.Table\s*;")) continue;
			table++;
			if (!Regex.IsMatch(code, @"RollDetection\s*=\s*ERollDetection\.Table\s*;\s*RollTableFromProfile\s*=\s*true\s*;")) bad.Add(name + " sets Table without RollTableFromProfile = true (T-R1b would throw on an empty table)");
			if (!Regex.IsMatch(code, @"if\s*\(!isFuturesCategory\(Bars\.Info\.Category\)\)\s*RollDetection\s*=\s*ERollDetection\.Off\s*;")) bad.Add(name + " lost the non-futures Off line");
			Match h = Regex.Match(text, @"^// Engine settings enabled:[^\n]*$", RegexOptions.Multiline);
			if (!h.Success || !h.Value.Contains("RollDetection = Table (the CME roll-date table")) bad.Add(name + " header Engine settings line does not say RollDetection = Table");
			if (Regex.IsMatch(text, @"^// Rolls:[^\n]*\bSeries\b", RegexOptions.Multiline)) bad.Add(name + " header Rolls line still says Series");
		}
		// Owner ruling 2026-11-23: the futures studies that had rolls off move to the table too; TS-01 stays off by design.
		string[] moved = { "_A2_31_", "_A2_34_", "_A2_36_", "_A2_37_", "_A2_38_", "_A2_40_", "_A2_43_", "_A2_72_", "_A2_73_", "_A2_74_", "_A2_75_", "_A2_76_", "_A2_77_",
			"_L2_01_", "_L2_02_", "_L2_03_", "_L2_04_", "_L2_05_", "_L2_06_", "_L2_07_", "_KD_08_", "_YV_03_" };
		foreach (string m in moved)
		{
			string f = files.Find(x => Path.GetFileName(x).StartsWith(m, StringComparison.Ordinal));
			string c = f == null ? "" : Regex.Replace(File.ReadAllText(f), @"//[^\n]*", "");
			if (!Regex.IsMatch(c, @"RollDetection\s*=\s*ERollDetection\.Table\s*;\s*RollTableFromProfile\s*=\s*true\s*;")) bad.Add(m + " (rolls-off study, owner ruling 2026-11-23) is not on Table");
		}
		string ts01 = files.Find(x => Path.GetFileName(x).StartsWith("_TS_01_", StringComparison.Ordinal));
		if (ts01 == null || Regex.IsMatch(Regex.Replace(File.ReadAllText(ts01), @"//[^\n]*", ""), @"ERollDetection\.(Table|Series|SeriesOrTable)\b")) bad.Add("_TS_01_ must stay with roll detection off (by design)");
		foreach (string f in files) if (File.ReadAllText(f).Contains("Not migrated to Table (T-R2 review list)")) bad.Add(Path.GetFileName(f) + " header still says Not migrated to Table");
		foreach (string b in bad) Console.WriteLine("FAIL " + b);
		Check(bad.Count == 0 && table >= 213, "T-R2 sandbox roll mode: " + table + " Table studies filled from the profile, none on Series / SeriesOrTable (" + bad.Count + " problems)");
	}

	// ---- Skip log (Ettienne 2026-12-02: "add log lines when trades are skipped due to some condition not being met") ----
	// Source pins: the skip sites route through the shared _CustomSignal helpers, so no host can quietly go back to a silent skip.
	/// <summary>T-C2 / T-C3 (sandbox-roll-floor-migration §2): no hard-coded ES floor (costFloorTicks = 14, 14 * tick) and no silent
	/// 1-tick (int ticks = 1;) or return-1 floor fallback in the sandbox. The floor comes from optionalCostFloor (Ettienne 2026-12-20, all
	/// signals: a symbol with no cost row logs one Warning and no floor applies; any other unknown floor logs an Error and throws
	/// unknown-field:cost through requireCostFloor). No exclusions (#216, Ettienne 2026-12-15: the five batch-1 files are migrated too).</summary>
	static void CostFloorChecks(List<string> files, string root)
	{
		var rx = new Regex(@"costFloorTicks\s*=\s*14\b|\b14\s*\*\s*tick\b|\bint\s+ticks\s*=\s*1\s*;|costFloorTicks;[^\n]*(\n[^\n]*)?\breturn\s+1\s*;", RegexOptions.CultureInvariant);
		var bad = new List<string>(); int uses = 0;
		foreach (string path in files)
		{
			string n = Path.GetFileName(path);
			string code = Regex.Replace(File.ReadAllText(path), @"//[^\n]*", "");
			if (rx.IsMatch(code)) bad.Add(n);
			if (code.Contains("optionalCostFloor(1)")) uses++;
			if (code.Contains("requireCostFloor(")) bad.Add(n + " (still calls requireCostFloor)");
		}
		foreach (string b in bad) Console.WriteLine("FAIL " + b + " still has a hard-coded 14-tick floor or a silent 1-tick floor fallback (T-C3)");
		Check(bad.Count == 0 && uses >= 193, "T-C3: no sandbox file (no exclusions) has costFloorTicks = 14, 14 * tick, int ticks = 1; or a return-1 floor fallback; " + uses + " sandbox files read the floor through optionalCostFloor(1), none through requireCostFloor (Ettienne 2026-12-20, all signals)");
		string gx00 = Regex.Replace(File.ReadAllText(Path.Combine(root, "sandbox", "_GX_00_TestHost.Strategy.CS")), @"//[^\n]*", "");
		string a240 = Regex.Replace(File.ReadAllText(Path.Combine(root, "sandbox", "_A2_40_CostModel.Strategy.CS")), @"//[^\n]*", "");
		string gxw = Regex.Replace(File.ReadAllText(Path.Combine(root, "_GenericExit.Strategy.CS")), @"//[^\n]*", "");
		string ps02f = Regex.Replace(File.ReadAllText(Path.Combine(root, "sandbox", "_PS_02_BalanceBreakClose.Strategy.CS")), @"//[^\n]*", "");
		Check(gx00.Contains("mkt.FloorTicks = optionalCostFloor(1);") && a240.Contains("optionalCostFloor(1) * tickSize()") && gxw.Contains("return optionalCostFloor(1);")
			&& ps02f.Contains("m_floorTicks = optionalCostFloor(1);") && !ps02f.Contains("skip(\"no-cost-floor\")"),
			"T-C2: _GX_00_TestHost, _A2_40_CostModel, _GenericExit.FloorTicks and PS-02 read the floor through optionalCostFloor(1) (Ettienne 2026-12-20, all signals)");
		string host = Regex.Replace(File.ReadAllText(Path.Combine(root, "_CustomSignal.Strategy.CS")), @"//[^\n]*", "");
		Check(host.Contains("protected virtual int gxFloorTicks() { return optionalCostFloor(1); }") && host.Contains("protected int requireCostFloor(int ds)")
			&& host.Contains("p.RequireCostFloor(\"COST\", err)") && host.Contains("InstrumentReason.UnknownField(\"cost\")") && host.Contains("throw new InvalidOperationException(text);"),
			"T-C2: gxFloorTicks goes through optionalCostFloor (Ettienne 2026-12-20, all signals); any unknown floor other than no cost row still reaches requireCostFloor (Error + throw unknown-field:cost)");
	}

	static void SkipLogChecks(List<string> files, string root)
	{
		string cs = File.ReadAllText(Path.Combine(root, "_CustomSignal.Strategy.CS"));
		Check(Regex.IsMatch(cs, @"protected bool riskBudgetOk\([^)]*\)\s*\{[^}]*_EntryGates\.RiskBudgetOk\([^}]*logSkip\(reason, detail\);\s*return false;"), "riskBudgetOk logs the reason and detail through logSkip before it returns false");
		Check(Regex.IsMatch(cs, @"protected bool riskOverBudget\([^)]*\)\s*\{[^}]*_EntryGates\.RiskOver\([^}]*logSkip\(""risk budget"", detail\);\s*return true;"), "riskOverBudget logs 'risk budget' with the values before it returns true");
		Check(Regex.IsMatch(cs, @"protected bool sideAllows\([^)]*\)\s*\{[^}]*logSkip\(""side not allowed"), "sideAllows logs 'side not allowed' when it blocks");
		string ega = cs.Substring(cs.IndexOf("protected bool entryGateAllows(", StringComparison.Ordinal));
		ega = ega.Substring(0, ega.IndexOf("protected virtual void entryGateLevels", StringComparison.Ordinal));
		Check(Regex.Matches(ega, @"logGateSkip\(").Count == 2, "entryGateAllows logs both the not-ready and the blocked outcome");
		int runEnd = cs.IndexOf("flushSkipLog();   // skip log: the last day and the run total, before RUN-END", StringComparison.Ordinal);
		Check(runEnd > 0 && cs.IndexOf("RUN-END id(", runEnd, StringComparison.Ordinal) > runEnd, "the skip summaries are flushed at RUN-END, before the RUN-END line");
		Check(cs.Contains("flushSkipDay();") && cs.Contains("m_skip.OnDay(skipDay())"), "the previous day's skip summary is flushed on the first bar of a new trading day");
		string stop = cs.Substring(cs.IndexOf("protected override void StopCalc()", StringComparison.Ordinal)); stop = stop.Substring(0, stop.IndexOf("base.StopCalc();", StringComparison.Ordinal));
		Check(stop.IndexOf("flushSkipLog();", StringComparison.Ordinal) > 0, "StopCalc flushes the skip summaries (written only when something was counted since RUN-END)");
		Check(Regex.IsMatch(cs, @"m_entryBlockedLog\.Reset\(\);\s*m_skip\.Reset\(\);"), "StartCalc resets the skip tally (a new pass starts its counts at 0)");
		Check(Regex.IsMatch(cs, @"if \(reason != null\) noteSkip\(""entry blocked: "), "entryAllowed counts every blocked entry in the skip summaries");
		Check(Regex.Matches(cs, @"noteSkip\(""size 0 \(sizeForRisk\)""\)").Count >= 5 && cs.Contains("logSizeZero(\"riskBasedPositionSize\"") && cs.Contains("logSizeZero(\"equityBasedPositionSize\"") && cs.Contains("logSizeZero(\"volumeBasedPositionSize\""), "every sizing function that returns 0 counts or logs a 'size 0' skip");
		Check(cs.Contains("logSkip(\"lookback unreadable\""), "ringAgo logs 'lookback unreadable' when the ring cannot serve the bar");
		int budgetHosts = 0, gateHosts = 0, cutHosts = 0, d2Hosts = 0, ovHosts = 0, sizerHosts = 0, layerHosts = 0;
		var bad = new List<string>();
		foreach (string f in files)
		{
			string name = Path.GetFileName(f), t = File.ReadAllText(f), c = Regex.Replace(t, @"//[^\n]*", "");
			if (c.Contains("sizerNeeds(SizerInputs.Of(")) sizerHosts++;
			if (t.Contains("// Size: none: this module sends no order")) layerHosts++;   // T-SR2: a no-order layer's budget() template is retired   // T-SR2: the sizer replaces budget() / overRiskBudget (its size 0 skip is checked below)
			if (Regex.IsMatch(c, @"private bool budget\(double (a|entry), double (b|stop)\)"))
			{
				budgetHosts++;
				Match m = Regex.Match(c, @"private bool budget\(double (a|entry), double (b|stop)\)\s*\{(?<body>[^}]*(\{[^}]*\}[^}]*)*)\}");
				if (!m.Success || !m.Groups["body"].Value.Contains("riskBudgetOk(")) bad.Add(name + " budget() does not use riskBudgetOk");
			}
			if (Regex.IsMatch(c, @"<=\s*equityAvailable\(0\.01\)")) bad.Add(name + " keeps a private '<= equityAvailable(0.01)' budget test");
			if (c.Contains("private bool hostGate(bool buy)"))
			{
				gateHosts++;
				bool hasGate = Regex.IsMatch(c, @"\[Input\]\s*public\s+ESandboxGate\s+Gate\b");   // a full-spec rebuild (PS-02) has no Gate input: its hostGate is the flat-by cutoff only
				bool sr2 = Regex.IsMatch(c, @"\[Input\]\s*public\s+EEntryGate\s+Gate\b");   // T-SR2: entryGateAllows logs both outcomes (checked on the base); PS-01 keeps its own arms
				if (hasGate && (!c.Contains("logGateSkip((EEntryGate)(int)Gate, buy, notReady") || !c.Contains("if (!ok) logGateSkip("))) bad.Add(name + " hostGate does not log a not-ready / blocked gate");
				if (sr2 && !c.Contains("return entryGateAllows(Gate, buy);") && (!c.Contains("logGateSkip(Gate, buy, notReady") || !c.Contains("if (!ok) logGateSkip("))) bad.Add(name + " hostGate does not log a not-ready / blocked gate");
			}
			if (c.Contains("private bool entryCutoff()")) { cutHosts++; if (!c.Contains("noteSkip(\"entry window (flat-by)\")")) bad.Add(name + " entryCutoff does not count its skips"); }
			if (Regex.IsMatch(c, @"private bool overRiskBudget\(")) { ovHosts++; if (!c.Contains("riskOverBudget(Cfg.contracts, stopDist, Cfg.riskBudgetFraction)")) bad.Add(name + " overRiskBudget does not use riskOverBudget"); }
			if (Regex.IsMatch(c, @"trace\(ETraceLevel\.Error, ""(?:[A-Z0-9]+-[0-9]+ )?Data2 missing""\)") && !c.Contains("m_data2MissingLogged")) bad.Add(name + " still writes 'Data2 missing' on every bar");
			if (c.Contains("logMissingData(")) d2Hosts++;
		}
		foreach (string b in bad) Console.WriteLine("FAIL " + b);
		Check(bad.Count == 0, "skip log: every host routes budget, gate, entry window and missing-data skips through the shared helpers (" + bad.Count + " problems)");
		// gate 87 / entry window 74: PS-19, DV-23 and PS-22 full-spec rebuilds (no Gate input, own-entry entryOpen(), no hostGate / entryCutoff); missing data 102: A2-12 and DV-23 need no Data2 (spec 14 N8)
		// gate 84/71: PS-09; 83/70: PS-20; 82/69: VW-03; 81/68: SW-01; 80/67: A2-45; 79/66: A2-46; 78/65: PS-15; 77/64: PS-10; 76/63: PS-16; 75/62: PS-03; 74/61: SW-05; 73/60: VW-06; 72/59: SW-06; 71/58: A2-11; 70/57: A2-32; 69/56: PS-23; 68/55: SP-07 (spec 40 Rev 1.1 section 12) also drops Gate / hostGate / entryCutoff; missing data 98: A2-27 (spec 42 Rev 1.2) builds 5-minute / 30-minute bars from Data1 and drops logMissingData, -1 on main 99
		Check(budgetHosts + sizerHosts + layerHosts >= 150 && sizerHosts >= 59 && layerHosts >= 14 && gateHosts >= 58 && cutHosts >= 47 && ovHosts + sizerHosts >= 19 && d2Hosts >= 93, "skip log hosts covered: budget " + budgetHosts + " + sizer " + sizerHosts + " + no-order layers " + layerHosts + ", gate " + gateHosts + ", entry window " + cutHosts + ", overRiskBudget " + ovHosts + ", missing data " + d2Hosts);   // gate 58 / entry window 47 / missing data 93: PS-17 (spec 51 Rev 1.2) drops hostGate / entryCutoff and the unread Data2 guard (logMissingData), -1 on main 59 / 48 / 94; each floor lowered by 1, naming PS-17. gate 59: SW-04 (spec 52 Rev 1.2) drops hostGate for entryOpen(), -1 on main 60; entry window 48 and missing data 94 unchanged. gate 60 / entry window 48: DV-07 (spec 53 Rev 1.2) drops hostGate / entryCutoff (it has no Data2 guard: missing data 94 unchanged), -1 on main 61 / 49. gate 61 / entry window 49 / missing data 94: PS-14 (spec 50 Rev 1.2) drops hostGate / entryCutoff and the unread Data2 guard (logMissingData), -1 on main 62 / 50 / 95; the missing-data floor is lowered to 94, naming PS-14   // gate 62 / entry window 50: DV-06 (spec 48 Rev 1.2) drops hostGate / entryCutoff for entryOpen(), -1 each on main 63 / 51; missing data 95 unchanged (no Data2 guard in the port or the rebuild). gate 63: AV-04 (spec 47 Rev 1.2) drops hostGate for entryOpen(), -1 on main 64; entry window 51 and missing data 95 unchanged by AV-04 (no entryCutoff to drop; the Data2 guard stays)   // gate 64 / entry window 51: AV-03 (spec 46 Rev 1.3) drops hostGate / entryCutoff, -1 on main 65 / 52; missing data 95 unchanged (AV-03 keeps the Data2 guard)   // gate 67 / entry window 54: PS-11 (spec 43 Rev 1.2) delta -1 on main 68 / 55   // missing data 97: PS-11 (spec 43 Rev 1.2) builds 5-minute bars from Data1 and drops logMissingData, -1 on main 98   // gate 66 / entry window 53: AV-07 (spec 44 Rev 1.2) drops hostGate / entryCutoff, -1 on main 67 / 54; missing data 96: AV-07 (spec 44 Rev 1.2) drops the Data2 guard logMissingData("Data2"), -1 on main 97   // gate 65 / entry window 52: VW-04 (spec 45 Rev 1.2) drops hostGate / entryCutoff, -1 on main 66 / 53; missing data 95: VW-04 (spec 45 Rev 1.2 section 14 item 11) drops the unused Data2 guard logMissingData("Data2"), -1 on main 96
		// T-SR2 complete: no sandbox source uses the retired enums or ScaleQty (comments aside); the enum homes are ETradeSide / EEntryGate / EGxPreset / ERestStep.
		var oldRefs = new List<string>();
		foreach (string f in files)
			if (Regex.IsMatch(Regex.Replace(File.ReadAllText(f), @"//[^\n]*", ""), @"\bScaleQty\b|\bESandbox(Side|Gate|Exit)\b|\bERest\b|_SandboxRules\.")) oldRefs.Add(Path.GetFileName(f));
		Check(oldRefs.Count == 0, "T-SR2: no sandbox source references ScaleQty, ESandboxSide / Gate / Exit, ERest or _SandboxRules members (" + string.Join(", ", oldRefs) + ")");
		Func<string, string> src = n => File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith(n, StringComparison.Ordinal)));
		string pf08 = src("_PF_08_");
		Check(pf08.Contains("double s = roundPx(EPriceRole.Stop, side > 0, stop);") && pf08.Contains("return proposeSize(side, entry, s, s);") && pf08.Contains("int longQty = size(1, buy, exitLong);")
			&& pf08.Contains("int shortQty = size(-1, sell, exitShort);") && pf08.Contains("m_leM.Send(qty);") && !pf08.Contains("equityAvailable("),
			"PF_08 (T-SR2): the Turtle 1 percent formula is the sizer's qR on the 20-day exit stop, not widened to the cost floor");
		foreach (string le in new[] { "_LE_01_", "_LE_02_", "_LE_03_", "_LE_07_" })
		{
			string c = src(le);
			Check(c.Contains("double stop = roundPx(EPriceRole.Stop, side > 0, e - side * a);") && c.Contains("m_q = proposeSize(side, e, stop, stop);") && c.Contains("logSkip(\"size 0 (no ATR20)\"") && Regex.IsMatch(c, @"if \(!sizedAtr\(-?1\)\) return;\s*(m_entryHv = hv; )?\{ if \(hostGate\((true|false)\)\) m_(le|se)\.Send\(m_q\); \}"),
				le + " (T-SR2): a stopless entry sizes against 1 x the daily ATR20 (the A2-69 rule) and sends the sizer's q");
		}
		Check(src("_PF_04_").Contains("double budget = equityBase() * _PortSize.RiskPctDefault;"), "PF_04 (T-SR2): the journalled budget is the sizer's default RiskPct of the equity base");
		string ps23sized = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_23_", StringComparison.Ordinal)));
		Check(ps23sized.Contains("int q = proposeSize(side, trigger, structural, widened);") && ps23sized.Contains("if (q < 1) { m_day.Spend(); logSkip(\"size-0\"") && !ps23sized.Contains("sized(") && !ps23sized.Contains("riskBudgetOk("), "PS_23 (IC 25,000 case, full-spec rebuild): a sizer q of 0 skips the arm with size-0 and uses the day's attempt (proposeSize logs the skip)");
		// Side input: every host that declares Side and sends an entry must call sideAllows (Analyst #169: A2-13 sent A213SE with Side=Long).
		var sideBad = new List<string>();
		int sideHosts = 0, sideWired = 0;
		foreach (string f in files)
		{
			string name = Path.GetFileName(f), t = File.ReadAllText(f);
			bool sr2Side = Regex.IsMatch(t, @"\[Input\]\s*public\s+ETradeSide\s+Side\s*\{");   // T-SR2: the shared ETradeSide home, no cast
			if (!sr2Side && !Regex.IsMatch(t, @"\[Input\]\s*public\s+ESandboxSide\s+Side\s*\{")) continue;
			sideHosts++;
			bool sends = Regex.IsMatch(t, @"\b(m_le|m_se|m_leStp|m_seStp|m_leLmt|m_seLmt).{0,40}Send\s*\(");
			if (!sends) continue;   // LE-05 / VX-02 declare Side but send no entry (stubs)
			if (t.Contains(sr2Side ? "sideAllows(Side," : "sideAllows((ETradeSide)(int)Side,")) sideWired++;
			else sideBad.Add(name);
		}
		foreach (string b in sideBad) Console.WriteLine("FAIL " + b + " declares Side and sends an entry but never calls sideAllows");
		Check(sideBad.Count == 0 && sideWired >= 7 && sideHosts >= 9,   /* 7 / 9: A2-27 delta -1 on main after PS-23 (8 / 10). 8 / 10: A2-27 (spec 42 Rev 1.2) replaces [Input] ETradeSide Side with the nested ESide. PS-02, PS-01, OF-01, PS-22 (spec 15 Rev 1.1 B1), AV-11 (spec 16 Rev 1.1 B1) & A2-13 (spec 23 Rev 1.2) full spec: nested ESide inputs, checked below */ "Side input honoured via sideAllows: " + sideWired + " entry hosts, " + sideHosts + " declarations (" + sideBad.Count + " omissions)");
		// A2-13 full-spec rebuild (spec 23 Rev 1.2, Batch 7 PR 3 of 3): rebuilt in place (file and class kept), nested ESide (replaces ETradeSide + sideAllows: a blocked
		// signal logs side-off and uses the day), PortfolioFamily = AV, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), A213LE / A213SE market
		// entries through entryOpen(), GX exits only (A213LS / LT / LX; no host sendExits / mustFlatten / flatByEarlyCloseDue / FlatBy), Data2 5-minute closes through
		// HtfClosedBar with the Data2 guard after exitBar (B2), the closed-bar atr5() (B1), DailyConfig.dataStream = 3 re-applied before base.StartCalc, the roll gate,
		// GxMinutesToNews = minutesToNews() before exitBar, the AvwapTrail GxInvalidate, the HHMM ArgumentException (N4), _A213Rules / _A213Day outside #if !A213_OFFMC.
		string a213 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_13_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(Regex.IsMatch(a213, @"public class _A2_13_GapAvwapOpen : _VolumeProfileFuturesBase\b") && a213.Contains("public _A2_13_GapAvwapOpen(object _ctx) : base(_ctx)") && a213.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_13 rebuilt in place: class _A2_13_GapAvwapOpen on _VolumeProfileFuturesBase, IOG disabled (spec 23 section 14 item 9)");
		Check(a213.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "A2_13 sets PortfolioFamily = AV (m-port pm.family, spec 23 section 14 item 8)");
		Check(Regex.IsMatch(a213, @"\[Input\]\s*public\s+ESide\s+Side\b") && a213.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(a213, @"\bETradeSide\b") && !a213.Contains("sideAllows(")
			&& a213.Contains("logSkip(\"side-off\"") && a213.Contains("_A213Rules.SideAllows(sideRule(), side)"), "A2_13 nested ESide (no ETradeSide / sideAllows): a blocked signal logs side-off and uses the day (spec 23 section 4 steps 6, 8)");
		Check(a213.Contains("public enum EBranch { Hold, Fail }") && a213.Contains("public enum EA213HoldExit { OneR, AvwapTrail }") && a213.Contains("Branch = EBranch.Hold; Side = ESide.Both; HoldExit = EA213HoldExit.OneR;")
			&& a213.Contains("GapMinAtrLong = 0.50; GapMinAtrShort = 0.50;") && a213.Contains("PullbackAtrLong = 0.10; PullbackAtrShort = 0.10;") && a213.Contains("StopAtrLong = 0.30; StopAtrShort = 0.30;") && a213.Contains("HoldCheckHHMM = 1015; FailDeadlineHHMM = 1030;"),
			"A2_13 typed nested inputs with the locked defaults: Hold, Both, OneR, gap 0.50 x ATR20d, pullback 0.10 x ATR5, stop 0.30 x ATR5, 10:15 / 10:30");
		foreach (string pair in new[] { "GapMinAtr", "PullbackAtr", "StopAtr" })
			Check(Regex.IsMatch(a213, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(a213, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "A2_13 " + pair + " is a Long / Short input pair keyed by gap direction (spec 23 section 8.2, I7)");
		Check(a213.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a213, @"\boptionalCostFloor\(").Count == 1 && !a213.Contains("requireCostFloor(")
			&& a213.Contains("m_floorResolved = false;") && Regex.IsMatch(a213, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_13 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw; N6)");
		Check(a213.Contains("\"A213LE\", EOrderAction.Buy") && a213.Contains("\"A213SE\", EOrderAction.SellShort") && Regex.Matches(a213, @"OrderCreator\.").Count == 2 && a213.Contains("GxOrderPrefix = \"A213\"; createGxOrders();")
			&& !Regex.IsMatch(a213, @"EOrderAction\.(Sell|BuyToCover)\b") && a213.Contains("(entryOpen() ? m_le : null)?.Send(q);") && a213.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& a213.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !a213.Contains("sendExits") && !a213.Contains("mustFlatten()") && !a213.Contains("flatByEarlyCloseDue") && !Regex.IsMatch(a213, @"\bFlatBy\s*="),
			"A2_13 orders: A213LE / A213SE market through entryOpen(); exits are GX's (A213LS / LT / LX), no host exit orders, sendExits, mustFlatten, flatByEarlyCloseDue or FlatBy");
		Check(a213.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && a213.Contains("GxConfig.TargetMode = ETargetMode.None;") && a213.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && a213.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);")
			&& a213.Contains("GxConfig.FinalTargetValue = 1.0;") && a213.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a213.Contains("GxConfig.TrailMode = ETrailMode.None;") && a213.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && a213.Contains("GxConfig.FlatByHHMM = -1;")
			&& a213.Contains("GxConfig.TimeStopMinutes = 0;") && a213.Contains("GxConfig.MaxHoldDays = 0;") && a213.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && a213.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && a213.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"A2_13 GX: OneR SingleTarget 1 R / AvwapTrail TargetMode None / Fail Points target, no BE / trail, FlatByHHMM -1 (15:55 ET), time stops 0, ExitAtT1, Data1 bar minutes (spec 23 section 5)");
		string a213calc = a213.Substring(Math.Max(0, a213.IndexOf("protected override void CalcBar()", StringComparison.Ordinal)));
		int a213Av = a213calc.IndexOf("m_day.AddBar(", StringComparison.Ordinal), a213News = a213calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), a213Exit = a213calc.IndexOf("exitBar();", StringComparison.Ordinal),
			a213Guard = a213calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), a213New5 = a213calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal),
			a213Trail = a213calc.IndexOf("trailCheck();", StringComparison.Ordinal), a213Setup = a213calc.IndexOf("setupBar(day, et, closeEt, new5);", StringComparison.Ordinal);
		Check(a213Av > 0 && a213News > a213Av && a213Exit > a213News && a213Guard > a213Exit && a213New5 > a213Guard && a213Trail > a213New5 && a213Setup > a213Trail,
			"A2_13 intra-bar order (B2): AVWAP_open, GxMinutesToNews, exitBar, the Data2 guard, the 5-minute flag, the AvwapTrail check, then the setup");
		Check(a213.Contains("HtfClosedBar(2, k, out t, out o, out h, out l, out c, out v);") && a213.Contains("if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;") && !a213.Contains("averageTrueRange("), "A2_13 ATR5 = the closed-bar atr5() loop over HtfClosedBar(2, k) / (2, k + 1), NaN in warm-up (B1)");
		Check(Regex.IsMatch(a213, @"NeedsDaily = true; DailyConfig\.dataStream = 3;[\s\S]*?DvpConfig\.journalFits[^;]*;\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);") && a213.Contains("HtfStreams = new[] { 2 };")
			&& a213.Contains("throw new ArgumentException(\"_A2_13_GapAvwapOpen: \" + hhmm);"), "A2_13 StartCalc: NeedsDaily / DailyConfig.dataStream = 3 and Own RTH re-applied before base.StartCalc, HtfStreams Data2, the HHMM ArgumentException (N4)");
		Check(a213.Contains("IsRollWindow(day) || rollOn(1)") && a213.Contains("if (rollOn(1)) m_day.MarkRoll();") && a213.Contains("prior.crossesRoll || profileCrossesRoll(prior)") && !a213.Contains("sandboxBook(") && !Regex.IsMatch(a213, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"A2_13 roll gate IsRollWindow(day) || rollOn(1) (latched per day), prior splice test also asks profileCrossesRoll; no sandboxBook, no position-size cap");
		Check(Regex.IsMatch(a213, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && a213.Contains("GxInvalidate = true; m_trailFired = true;") && a213.Contains("_A213Rules.OneRReached(m_side, m_fill, m_frozenStop, m_best)"), "A2_13 GxMinutesToNews before exitBar; AvwapTrail sets GxInvalidate after +1 R from the fill (I8)");
		int a213If = a213.IndexOf("#if !A213_OFFMC", StringComparison.Ordinal), a213RulesAt = a213.IndexOf("internal static class _A213Rules", StringComparison.Ordinal), a213DayAt = a213.IndexOf("internal sealed class _A213Day", StringComparison.Ordinal), a213ClassAt = a213.IndexOf("public class _A2_13_GapAvwapOpen", StringComparison.Ordinal);
		Check(a213If > 0 && a213RulesAt > 0 && a213RulesAt < a213If && a213DayAt > 0 && a213DayAt < a213If && a213ClassAt > a213If && a213.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "A2_13 the internal _A213Rules / _A213Day sit outside #if !A213_OFFMC and the strategy class inside it (tests/A213Tests)");
		Check(Regex.IsMatch(a213, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a213, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(a213, @"\$"""), "A2_13 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		// PS-02 full-spec rebuild (spec 01 Rev 1.6, batch-1 plan): typed nested inputs instead of the sandbox enums, Side honoured
		// with a SKIP side-off line, GX failed-break / EX-05 hooks, the cost floor that fails loudly, and no position-size cap.
		string ps02 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_02_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(!Regex.IsMatch(ps02, @"\[Input\]\s*public\s+ESandbox(Gate|Exit|Side)\b") && Regex.IsMatch(ps02, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(ps02, @"\[Input\]\s*public\s+EVariant\s+Variant\b")
			&& Regex.IsMatch(ps02, @"\[Input\]\s*public\s+ESingleLotMode\s+SingleLotMode\b") && ps02.Contains("public enum ESide { Both, LongOnly, ShortOnly }"), "PS_02 uses the spec's typed nested inputs (no ESandbox* inputs)");
		Check(ps02.Contains("if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { skip(\"side-off\""), "PS_02 honours Side with a SKIP side-off line");
		// PS-25 full-spec rebuild (spec 07 Rev 1.2 + spec 08 Rev 1.2, Batch 2): typed nested inputs (no Gate / EGxPreset), the nested ESide honoured with a
		// side-off skip, the internal _Kd09Gate / _Ps25Rules outside #if !PS25_OFFMC, EX-05 through GxTrailLow / GxTrailHigh (PS-02 wiring), optionalCostFloor(1) once per run.
		string ps25 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_25_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(!Regex.IsMatch(ps25, @"\[Input\]\s*public\s+(EEntryGate|EGxPreset|ESandbox\w*)\s") && Regex.IsMatch(ps25, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(ps25, @"\[Input\]\s*public\s+EPs25EventRail\s+EventRail\b")
			&& Regex.IsMatch(ps25, @"\[Input\]\s*public\s+EPs25Exit\s+ExitMode\b") && Regex.IsMatch(ps25, @"\[Input\]\s*public\s+EAttemptScope\s+AttemptScope\b") && Regex.IsMatch(ps25, @"\[Input\]\s*public\s+EKd09Arm\s+Kd09Arm\b")
			&& Regex.IsMatch(ps25, @"\[Input\]\s*public\s+ESingleLotMode\s+SingleLotMode\b") && ps25.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && ps25.Contains("public enum EAttemptScope { PerSetup, PerSession }")
			&& ps25.Contains("public enum EKd09Arm { Off, FamGe3, FamLe1, VetoOnly }") && ps25.Contains("AttemptScope = EAttemptScope.PerSetup;") && ps25.Contains("Kd09Arm = EKd09Arm.Off;") && ps25.Contains("ExitMode = EPs25Exit.TrailEx05;") && ps25.Contains("AcceptN = 2;"),
			"PS_25 uses the spec's typed nested inputs (no Gate / EGxPreset inputs); defaults AcceptN 2, TrailEx05, PerSetup, Kd09Arm Off");
		foreach (string pair in new[] { "DeltaAtr", "StopRailAtr", "TimeStopBars" })
			Check(Regex.IsMatch(ps25, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps25, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_25 " + pair + " is a Long / Short input pair (spec 07 section 8.2)");
		Check(ps25.Contains("if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0 || side < 0 && !allowShort()) { logSkip(\"side-off\""), "PS_25 honours its nested ESide Side (and MT-07's allowShort) with a SKIP side-off line");
		int ps25If = ps25.IndexOf("#if !PS25_OFFMC", StringComparison.Ordinal), kd09At = ps25.IndexOf("internal static class _Kd09Gate", StringComparison.Ordinal), ps25RulesAt = ps25.IndexOf("internal static class _Ps25Rules", StringComparison.Ordinal), ps25ClassAt = ps25.IndexOf("public class _PS_25_AcceptBeyondRail", StringComparison.Ordinal);
		Check(ps25If > 0 && kd09At > 0 && kd09At < ps25If && ps25RulesAt > 0 && ps25RulesAt < ps25If && ps25ClassAt > ps25If && ps25.TrimEnd().EndsWith("#endif", StringComparison.Ordinal) && !Regex.IsMatch(ps25, @"public\s+(static\s+)?class\s+_Kd09Gate"),
			"PS_25 the internal _Kd09Gate / _Ps25Rules sit outside #if !PS25_OFFMC and the strategy class inside it (spec 08 B4)");
		Check(ps25.Contains("internal const double Kd09TolAtr = 0.3;") && ps25.Contains("internal const int Kd09MinRanges = 2;") && ps25.Contains("internal const double Kd09DisagreeMaxAtr = 1.0;") && ps25.Contains("dvpFamiliesAt(ds, rail, _Kd09Gate.Kd09TolAtr, out famEngine, out nRanges);")
			&& ps25.Contains("m_fibRanges.Add(_Kd09Gate.RangeFromTag(r.tag));"), "PS_25 KD-09: the constants, the event-rail family query on ds and the range id parsed from the DvpFib tag");
		Check(ps25.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;") && ps25.Contains("_Ps25Rules.Ex05Level(m_side, pv.price, out lo, out hi);") && !Regex.IsMatch(ps25, @"GxTrail(Low|High)\s*=\s*[^;]*[-+]\s*tick") && !ps25.Contains("GxTrailLow = double.NaN; }")
			&& ps25.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme;") && ps25.Contains("GxInvalidate = true;"), "PS_25 EX-05 follows the PS-02 wiring: -inf / +inf on the arm and fill, the raw pivot price (GX adds the tick), invalidation through GxInvalidate");
		Check(ps25.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !ps25.Contains("requireCostFloor(") && ps25.Contains("m_floorResolved = false;"), "PS_25 resolves the cost floor once per run through optionalCostFloor(1), reset in resetRun");
		Check(!Regex.IsMatch(ps25, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min") && ps25.Contains("int q = proposeSize(side, entry, structural, widened);") && !ps25.Contains("portfolioArm("), "PS_25 sizes through the 4-argument proposeSize, no separate portfolioArm, no position-size cap");
		Check(!ps25.Contains("sandboxBook(") && !ps25.Contains("RestingEntry") && !ps25.Contains("rollSkip()") && ps25.Contains("if (IsRollWindow(day))") && ps25.Contains("_Ps25Rules.InOpeningBlock(et)") && ps25.Contains("gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)")
			&& ps25.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps25.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);"), "PS_25 session: roll window, RTH, 09:30-09:45 ET block, 15:30 cut-off, flat by 15:55 ET; no sandboxBook / rollSkip");
		Check(Regex.IsMatch(ps25, @"base\.StartCalc\(\);[\s\S]*string an = _Ps25Rules\.AcceptNProblem\(AcceptN, ds\);") && ps25.Contains("m_attempts.Blocked(perSession, side, (int)kind, trig, day)") && ps25.Contains("m_attempts.Spend(side, (int)kind, trig, day);"), "PS_25 validates AcceptN in StartCalc and applies the AttemptScope record");
		Check(Regex.Matches(ps25, @"IReadOnlyList<LevelRef> rails = dvpRails\(ds\);").Count == 2 && Regex.Matches(ps25, @"\bdvpRails\(").Count == 2, "PS_25 calls dvpRails(ds) once per closed signal bar (the setup or the in-position path) and copies the pooled values");
		Check(Regex.IsMatch(ps25, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps25, @"\.ToString\(\s*""[hH]{2}:mm"), "PS_25 escapes the colon in TimeSpan formats");
		Check(ps25.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }") && ps02.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }")
			&& Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_01_", StringComparison.Ordinal))), @"//[^\n]*", "").Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_25, PS_02 and PS_01 set PortfolioFamily = PS (Batch 1 Portfolio Trader run published an empty family)");
		// PS-21 full-spec rebuild (spec 32 Rev 1.3, Batch 10 PR 3 of 3): rebuilt in place (file and class kept), typed nested ESide / EPs21LevelSet and Long / Short
		// pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS21LE / PS21SE market entries through entryOpen()
		// (no Ps21Config, no HtfStreams, no host exit orders), GX exits only with SingleTarget in Points = TargetR x R and FlatByHHMM -1, completed Own RTH profiles
		// (OwnCompletedProfiles) with host-side incremental naked tracking (no IsLevelNaked / IsNakedPoc / IsNakedVah / IsNakedVal), the post-RTH buffer, the
		// profileCrossesRoll exclusion, the IsExist(2) guard after exitBar(), ATR5 from the closed Data2 loop, the m_sent next-bar exitDisarm guard,
		// _Ps21Rules / _Ps21Tracker outside #if !PS21_OFFMC.
		string ps21raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_21_", StringComparison.Ordinal)));
		string ps21 = Regex.Replace(ps21raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps21, @"public class _PS_21_NakedLevelReaction : _VolumeProfileFuturesBase\b") && ps21.Contains("public _PS_21_NakedLevelReaction(object _ctx) : base(_ctx)") && ps21.Contains("[IOGMode(IOGMode.Disabled)]") && !ps21.Contains("Ps21Config"),
			"PS_21 rebuilt in place: class _PS_21_NakedLevelReaction on _VolumeProfileFuturesBase, IOG disabled, Ps21Config replaced by native inputs (spec 32 section 14 item 9)");
		Check(ps21.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_21 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps21.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps21, @"\boptionalCostFloor\(").Count == 1 && !ps21.Contains("requireCostFloor(")
			&& ps21.Contains("m_floorResolved = false;") && Regex.IsMatch(ps21, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_21 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps21, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(ps21, @"\[Input\]\s*public\s+EPs21LevelSet\s+LevelSet\b") && ps21.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && ps21.Contains("public enum EPs21LevelSet { Poc, ValueEdges }"),
			"PS_21 uses the nested ESide and EPs21LevelSet inputs (spec 32 section 8.1)");
		Check(ps21.Contains("Side = ESide.Both; LevelSet = EPs21LevelSet.Poc; MaxAgeSessions = 20; TouchStartHHMM = 945;") && ps21.Contains("DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;") && ps21.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;")
			&& ps21.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ps21.Contains("TargetRLong = 1.0; TargetRShort = 1.0;") && ps21.Contains("NewsExitMinutes = 0;") && ps21.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_21 typed inputs with the locked defaults: Both, Poc, 20 sessions, 09:45, delta max(2 ticks, 0.10 x ATR5), stop buffer 1 tick, 1 R, news off, cut-off 25");
		foreach (string pair in new[] { "DeltaAtr", "DeltaMinTicks", "StopBufferTicks", "TargetR" })
			Check(Regex.IsMatch(ps21, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps21, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_21 " + pair + " is a Long / Short input pair (spec 32 section 8.2)");
		Check(ps21.Contains("if (_Ps21Rules.SideBlocked(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)) { logSkip(\"side-off\""), "PS_21 honours Side with a side-off skip (the touch already used the level)");
		Check(!Regex.IsMatch(ps21, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\bRestingEntry\b|\bHtfStreams\b|\bRecentCompletedProfiles\(|\bIsLevelNaked\(|\bIsNakedPoc\(|\bIsNakedVah\(|\bIsNakedVal\(|\bsendExits\(") && !Regex.IsMatch(ps21, @"\[Obsolete"),
			"PS_21 drops the port's MC session profiles, IsNaked* reads, HtfStreams and host exits; no Gate / hostGate / entryCutoff / sandboxBook (spec 32 sections 2, 3, 12)");
		Check(ps21.Contains("\"PS21LE\", EOrderAction.Buy") && ps21.Contains("\"PS21SE\", EOrderAction.SellShort") && Regex.Matches(ps21, @"OrderCreator\.").Count == 2 && ps21.Contains("GxOrderPrefix = \"PS21\"; createGxOrders();")
			&& !Regex.IsMatch(ps21, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ps21, @"""PS21(LX|SX|LS|SS|LT|ST)""") && ps21.Contains("(entryOpen() ? m_le : null)?.Send(q);") && ps21.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& ps21.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_21 orders: PS21LE / PS21SE market through entryOpen(); exits are GX's (PS21LS / PS21LT / PS21LX), the host creates no exit order");
		Check(ps21.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps21.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps21.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps21.Contains("GxConfig.FinalTargetValue = _Ps21Rules.TargetDistance(entry, widened, targetR);")
			&& ps21.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps21.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps21.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps21.Contains("GxConfig.FlatByHHMM = -1;")
			&& ps21.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && ps21.Contains("GxConfig.MaxHoldDays = 0;") && ps21.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && ps21.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& ps21.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && !ps21.Contains("GxInvalidate"),
			"PS_21 GX: EntryProvided, SingleTarget, FinalTargetUnit Points = TargetR x R, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStop / MaxHoldDays 0, ExitAtT1, Data1 bar minutes, GxInvalidate unused");
		string ps21entry = Regex.Match(ps21, @"private void marketEntry\([\s\S]*?private void configureGx\(").Value;
		int ps21Prop = ps21entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), ps21Open = ps21entry.IndexOf("!entryOpen()", StringComparison.Ordinal), ps21Plan = ps21entry.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), ps21Send = ps21entry.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(ps21Prop > 0 && ps21Open > ps21Prop && ps21Plan > ps21Open && ps21Send > ps21Plan && Regex.Matches(ps21entry, @"exitDisarm\(\);").Count >= 2 && ps21entry.Contains("m_sent = true;") && ps21.Contains("double entry = Bars.Close[0];"),
			"PS_21 checks the sizer (q > 0) and entryOpen() before exitPlan, plans from the rejection bar's close, then sends in the same CalcBar; an entry not sent drops the GX arm; m_sent on send");
		string ps21sig = Regex.Match(ps21, @"private void signalBar\([\s\S]*?private void marketEntry\(").Value;
		int ps21Side = ps21sig.IndexOf("\"side-off\"", StringComparison.Ordinal), ps21Gate = ps21sig.IndexOf("gateKey(day)", StringComparison.Ordinal), ps21Stop = ps21sig.IndexOf("\"stop-beyond-entry\"", StringComparison.Ordinal), ps21Mkt = ps21sig.IndexOf("marketEntry(", StringComparison.Ordinal);
		Check(ps21Side > 0 && ps21Gate > ps21Side && ps21Stop > ps21Gate && ps21Mkt > ps21Stop && ps21sig.Contains("_Ps21Rules.Widen(side, entry, structural, m_floorTicks * tick)"),
			"PS_21 side-off, the gates and stop-beyond-entry (cost-floored stop) all run before marketEntry / exitPlan (spec 32 section 4 steps 6-7)");
		Check(ps21.Contains("if (!m_sent) return;") && ps21.Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "PS_21 m_sent next-bar guard: an unfilled market entry drops the GX arm while flat (PS-19:514)");
		string ps21calc = Regex.Match(ps21, @"protected override void CalcBar\(\)[\s\S]*?\n\t\t\}").Value;
		int ps21Day = ps21calc.IndexOf("newDay();", StringComparison.Ordinal), ps21Ex = ps21calc.IndexOf("exitBar();", StringComparison.Ordinal), ps21Unf = ps21calc.IndexOf("dropUnfilled();", StringComparison.Ordinal), ps21Guard = ps21calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal),
			ps21Lv = ps21calc.IndexOf("stepLevels();", StringComparison.Ordinal), ps21New = ps21calc.IndexOf("newSignalBar()", StringComparison.Ordinal), ps21Rej = ps21calc.IndexOf("rejection(day);", StringComparison.Ordinal), ps21Tch = ps21calc.IndexOf("touch(day);", StringComparison.Ordinal);
		Check(Regex.IsMatch(ps21calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && ps21Day > 0 && ps21Ex > ps21Day && ps21Unf > ps21Ex && ps21Guard > ps21Unf && ps21Lv > ps21Guard && ps21New > ps21Lv && ps21Rej > ps21New && ps21Tch > ps21Rej,
			"PS_21 intra-bar order: day reset, GxMinutesToNews and exitBar, the unfilled check, the IsExist(2) guard, the level step, the new 5-minute bar, the rejection check, then touch detection (spec 32 section 4)");
		string ps21lv = Regex.Match(ps21, @"private void stepLevels\(\)[\s\S]*?\n\t\t\}").Value;
		Check(ps21lv.Contains("int barNo = Bars.FullSymbolData.Current;") && ps21lv.Contains("m_tr.PushBar(barNo, Bars.High[0], Bars.Low[0]);") && ps21lv.Contains("OwnCompletedProfiles(") && ps21lv.Contains("!e.isPartial && m_tr.Register(e.endBar, e.startBar, e.poc, e.vah, e.val, eps)")
			&& ps21lv.Contains("m_tr.Prune(MaxAgeSessions)") && ps21lv.Contains("(e.crossesRoll || profileCrossesRoll(e))") && ps21lv.Contains("m_tr.UpdateNaked(Bars.High[0], Bars.Low[0], eps);")
			&& ps21lv.IndexOf("PushBar", StringComparison.Ordinal) < ps21lv.IndexOf("Register(", StringComparison.Ordinal) && ps21lv.IndexOf("Register(", StringComparison.Ordinal) < ps21lv.IndexOf("UpdateNaked(", StringComparison.Ordinal),
			"PS_21 levels: buffer the bar, register completed non-partial Own RTH profiles keyed by e.endBar (buffer replay), prune, profileCrossesRoll exclusion, then the naked update on every closed Data1 bar (spec 32 section 3)");
		Check(ps21.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && Regex.IsMatch(ps21, @"protected override void StartCalc\(\)[\s\S]*?DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;[\s\S]*?base\.StartCalc\(\);"),
			"PS_21 sets DevelopingSource Own / OwnProfileWindow Rth in Create and re-applies both before base.StartCalc()");
		Check(ps21.Contains("if (busy && window) passiveUse();") && ps21.Contains("bool busy = pos != 0 || m_sent || m_pending != null;") && ps21.Contains("\"touch-while-busy\""), "PS_21 passive touch use while in a position, a market entry pending or a touch pending (spec 32 G10a)");
		Check(!ps21.Contains("averageTrueRange(") && Regex.IsMatch(ps21, @"HtfClosedBar\(2, k, out t") && ps21.Contains("_Ps21Rules.Contiguous(t, t1)"), "PS_21 ATR5 from the closed Data2 loop with the gap / halt rule (no averageTrueRange)");
		Check(!Regex.IsMatch(ps21, @"\bIsRth\(") && ps21.Contains("closeEt > RthOpen && closeEt >= touchStart && closeEt <= RthClose"), "PS_21 tests the touch window by ET close time, never IsRth()");
		Check(ps21.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& ps21.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && ps21.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "PS_21 enables the event calendar in Create (tier-1 -2/+10, no flatten) and tests the NewsExitMinutes window with newsWindow()");
		Check(ps21.Contains("return IsRollWindow(day) || rollOn(1);") && ps21.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !ps21.Contains("portfolioArm(") && !Regex.IsMatch(ps21, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"PS_21 roll gate IsRollWindow(day) || rollOn(1); no portfolioArm, no position-size cap");
		foreach (string key in new[] { "warmup", "no-level", "no-rejection", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "unfilled", "entry-cutoff" })
			Check(ps21.Contains("\"" + key + "\""), "PS_21 logs the " + key + " skip key (spec 32 section 9)");
		Check(ps21.Contains("ID + \" CFG v(\"") && ps21.Contains("floorTicks(\" + m_floorTicks") && ps21.Contains("roll(\" + RollDetection") && ps21.Contains("levelSet(\" + LevelSet") && ps21.Contains("maxAgeSessions(\" + MaxAgeSessions") && ps21.Contains("side(\" + Side")
			&& ps21.Contains("ID + \" TOUCH time(\"") && ps21.Contains("ID + \" SIGNAL side(\"") && ps21.Contains("ID + \" EXIT side(\"") && ps21.Contains("logSignal(ID, side,"),
			"PS_21 logging: CFG (floorTicks, roll, LevelSet, MaxAgeSessions, Side), TOUCH, SIGNAL, EXIT and logSignal lines");
		int ps21If = ps21.IndexOf("#if !PS21_OFFMC", StringComparison.Ordinal), ps21RulesAt = ps21.IndexOf("internal static class _Ps21Rules", StringComparison.Ordinal), ps21TrAt = ps21.IndexOf("internal sealed class _Ps21Tracker", StringComparison.Ordinal), ps21ClassAt = ps21.IndexOf("public class _PS_21_NakedLevelReaction", StringComparison.Ordinal);
		Check(ps21If > 0 && ps21RulesAt > 0 && ps21RulesAt < ps21If && ps21TrAt > 0 && ps21TrAt < ps21If && ps21ClassAt > ps21If && ps21.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_21 the internal _Ps21Rules / _Ps21Tracker sit outside #if !PS21_OFFMC and the strategy class inside it (tests/Ps21Tests)");
		Check(Regex.IsMatch(ps21, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps21, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps21, @"\$"""), "PS_21 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps21raw.Contains("// Rules version: specs/strategies/32-ps-21-naked-level-first-touch.md Rev 1.3") && ps21.Contains("private const string RulesVersion = \"spec32-rev1.3\";") && !ps21raw.Contains("GX is not built"), "PS_21 header and CFG name spec 32 Rev 1.3 (no stale 'GX is not built' lines)");
		foreach (string inp in new[] { "Side", "LevelSet", "MaxAgeSessions", "TouchStartHHMM", "DeltaAtrLong / DeltaAtrShort", "DeltaMinTicksLong / DeltaMinTicksShort", "StopBufferTicksLong / StopBufferTicksShort", "TargetRLong / TargetRShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps21raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps21raw.Substring(hi, Math.Min(1600, ps21raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_21 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-12 full-spec rebuild (spec 38 Rev 1.2, Batch 12 PR 3 of 3): rebuilt in place (file and class kept), typed nested ESide / EEntryMode / EClusterMult and Long / Short
		// pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS12LE / PS12SE limits and the HL-variant PS12HLE / PS12HSE
		// market entries (Contracts.UserSpecified) through entryOpen(), GX exits only with SingleTarget in Points and FlatByHHMM -1, the cluster on total row volume (no
		// HasBidAsk), the 60-minute trend60 engine on Data3 (no primary Data2 PRICEACTION), the direct pending-limit lifecycle before exitBar(), GxInvalidate cleared when
		// flat, the event calendar enabled, no Ps12Config / sandboxBook / RestingEntry / host exit orders, _PS12Rules / _PS12Book outside #if !PS12_OFFMC.
		string ps12raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_12_", StringComparison.Ordinal)));
		string ps12 = Regex.Replace(ps12raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps12, @"public class _PS_12_TrendClusterPullback : _VolumeProfileFuturesBase\b") && ps12.Contains("[IOGMode(IOGMode.Disabled)]") && !ps12.Contains("Ps12Config"),
			"PS_12 rebuilt in place: class _PS_12_TrendClusterPullback on _VolumeProfileFuturesBase, IOG disabled, Ps12Config replaced by native inputs (spec 38 section 14 item 10)");
		Check(ps12.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_12 sets PortfolioFamily = PS");
		Check(ps12.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps12, @"\boptionalCostFloor\(").Count == 1 && !ps12.Contains("requireCostFloor(")
			&& ps12.Contains("m_floorResolved = false;") && Regex.IsMatch(ps12, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_12 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(ps12.Contains("\"PS12LE\", EOrderAction.Buy") && ps12.Contains("\"PS12SE\", EOrderAction.SellShort") && ps12.Contains("\"PS12HLE\", EOrderAction.Buy") && ps12.Contains("\"PS12HSE\", EOrderAction.SellShort")
			&& Regex.Matches(ps12, @"OrderCreator\.").Count == 4 && ps12.Contains("GxOrderPrefix = \"PS12\"; createGxOrders();") && !Regex.IsMatch(ps12, @"""PS12(LS|SS|LT|ST|LX|SX|LT1|ST1)""")
			&& !ps12.Contains("m_lxStp") && !ps12.Contains("m_lxLmt") && !ps12.Contains("sendExits"), "PS_12 orders: PS12LE / PS12SE limits and PS12HLE / PS12HSE market entries; exits are GX's; no host exit orders");
		Check(Regex.Matches(ps12, @"Contracts\.UserSpecified").Count == 4 && ps12.Contains("(entryOpen() ? m_leLmt : null)?.Send(m_bk.Cluster, m_bk.Q);") && ps12.Contains("(entryOpen() ? m_seLmt : null)?.Send(m_bk.Cluster, m_bk.Q);")
			&& ps12.Contains("(entryOpen() ? m_hle : null)?.Send(m_bk.Q);") && ps12.Contains("(entryOpen() ? m_hse : null)?.Send(m_bk.Q);")
			&& ps12.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_12 entries: all four entry orders Contracts.UserSpecified and sent only through entryOpen()");
		Check(!ps12.Contains("HasBidAsk") && ps12.Contains("HtfLadder(Ds30, 0)") && ps12.Contains("b.Total = lb.total;"), "PS_12 cluster test uses total row volume without HasBidAsk (Trade Volume or Tick Count)");
		Check(ps12.Contains("role = \"trend60\"") && !Regex.IsMatch(ps12, @"PriceActionConfig\.enabled\s*=\s*true") && ps12.Contains("pa.LastHigh(0)") && ps12.Contains("pa.LastLow(0)"), "PS_12 trend and swing target from the 60-minute trend60 engine on Data3; no primary Data2 PRICEACTION engine (Rev 1.1 G6)");
		Check(!Regex.IsMatch(ps12, @"\bsandboxBook\(|\bRestingEntry\b") && !ps12.Contains("[Obsolete") && !ps12.Contains("Enum.Parse") && !ps12.Contains("IsRth()"),
			"PS_12 direct pending-limit lifecycle: no sandboxBook / RestingEntry, no Obsolete members, no Enum.Parse, no IsRth()");
		{
			string cb = MethodBody(ps12, @"void\s+CalcBar\s*\(\s*\)");
			int life = cb.IndexOf("m_bk.Step(b, sizeFor, planFor);", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), guard = cb.IndexOf("logMissingData(\"Data2 or Data3\")", StringComparison.Ordinal);
			Check(life >= 0 && xb > life && guard > xb, "PS_12 pending-limit lifecycle runs before exitBar(); the Data2 or Data3 guard follows exitBar()");
			int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), inv = cb.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal);
			Check(news >= 0 && news < xb && inv >= 0 && inv < xb, "PS_12 sets GxMinutesToNews = minutesToNews() and clears GxInvalidate when flat before exitBar()");
			// Analyst audit of #295: same-bar fill and stop-out is judged after exitBar(), where GX drops the arm (gxNoteEmbeddedFillStop).
			int ps12Defer = cb.IndexOf("m_deferTouch = m_bk.State == _PS12Book.Pending && m_bk.Working", StringComparison.Ordinal), ps12Lim = cb.IndexOf("limitRoundTrip = true;", StringComparison.Ordinal);
			int ps12Mkt = cb.IndexOf("if (m_bk.MarketSent && pos == 0)", StringComparison.Ordinal), ps12MktRt = cb.IndexOf("m_bk.AttemptUsed = true; m_bk.ClearCluster();", StringComparison.Ordinal);
			Check(ps12Defer >= 0 && ps12Defer < xb && cb.Contains("if (pend && !m_deferTouch)") && ps12Lim > xb && cb.Contains("if (limitRoundTrip) return;") && !cb.Contains("sameBarRoundTrip"),
				"PS_12 primary limit same-bar fill and stop-out: the touch of a working limit is deferred past exitBar(), then consumes the attempt and returns (no resend)");
			Check(ps12Mkt > xb && ps12MktRt > ps12Mkt, "PS_12 HL / LH market same-bar fill and stop-out consumes the day's attempt after exitBar()");
		}
		Check(ps12.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "PS_12 enables the event calendar in Create()");
		Check(ps12.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps12.Contains("GxConfig.FlatByHHMM = -1;") && ps12.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps12.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& ps12.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;"), "PS_12 GX: SingleTarget in Points, FlatBy -1, BreakEven Off");
		Check(ps12.Contains("rollResetOn(1)") && ps12.Contains("IsRollWindow(day) || rollOn(1)"), "PS_12 rolls: rollResetOn(1) clears the cluster; roll gate IsRollWindow(day) || rollOn(1)");
		Check(Regex.IsMatch(ps12, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(ps12, @"\[Input\]\s*public\s+EEntryMode\s+EntryMode\b") && Regex.IsMatch(ps12, @"\[Input\]\s*public\s+EClusterMult\s+ClusterMultLong\b")
			&& ps12.Contains("public enum EEntryMode { Limit, HlConfirm }") && ps12.Contains("public enum EClusterMult { Two, Three }"), "PS_12 uses the nested ESide, EEntryMode and EClusterMult inputs (spec 38 section 8.1)");
		int ps12If = ps12.IndexOf("#if !PS12_OFFMC", StringComparison.Ordinal), ps12RulesAt = ps12.IndexOf("internal static class _PS12Rules", StringComparison.Ordinal), ps12BookAt = ps12.IndexOf("internal sealed class _PS12Book", StringComparison.Ordinal), ps12ClassAt = ps12.IndexOf("public class _PS_12_TrendClusterPullback", StringComparison.Ordinal);
		Check(ps12If > 0 && ps12RulesAt > 0 && ps12RulesAt < ps12If && ps12BookAt > 0 && ps12BookAt < ps12If && ps12ClassAt > ps12If && ps12.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_12 the internal _PS12Rules / _PS12Book sit outside #if !PS12_OFFMC and the strategy class inside it (tests/Ps12Tests)");
		Check(Regex.IsMatch(ps12, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps12, @"\$"""), "PS_12 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps12raw.Contains("// Rules version: specs/strategies/38-ps-12-trend-cluster-pullback.md Rev 1.2") && ps12.Contains("private const string RulesVersion = \"spec38-rev1.2\";") && !ps12raw.Contains("GX is not built")
			&& ps12raw.Contains("// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 60-minute. Data4 = 1-day."), "PS_12 header and CFG name spec 38 Rev 1.2; header section 8 chart line (Rev 1.1 N2)");
		foreach (string inp in new[] { "Side", "EntryMode", "ClusterMultLong / ClusterMultShort", "PauseAtrLong / PauseAtrShort", "DeltaTicksLong / DeltaTicksShort", "ValidCloses", "CompositeSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps12raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps12raw.Substring(hi, Math.Min(1600, ps12raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_12 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-23 full-spec rebuild (spec 39 Rev 1.1, Batch 13 PR 1 of 3): rebuilt in place (file and class kept), nested ESide, PortfolioFamily = PS, the no-cost-row
		// Warning once (optionalCostFloor(1) resolved once per run), buy-stop PS23LE / sell-stop PS23SE through entryOpen(), GX exits only, the prior Own RTH shape,
		// RTH 30-minute / 5-minute bars built from Data1, DailyConfig.dataStream = 2, the pending-stop lifecycle with the same-bar fill-and-exit check, the event
		// calendar, the roll gate, and _Ps23Rules / _Ps23Day / _Ps23Bucket outside #if !PS23_OFFMC.
		string ps23raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_23_", StringComparison.Ordinal)));
		string ps23 = Regex.Replace(ps23raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps23, @"public class _PS_23_ProfileShapeAt : _VolumeProfileFuturesBase\b") && ps23.Contains("public _PS_23_ProfileShapeAt(object _ctx) : base(_ctx)") && ps23.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_23 rebuilt in place: class _PS_23_ProfileShapeAt on _VolumeProfileFuturesBase, IOG disabled (spec 39 section 14 item 10)");
		Check(ps23.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_23 sets PortfolioFamily = PS (m-port pm.family)");
		Check(Regex.IsMatch(ps23, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps23.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps23, @"\bETradeSide\b") && !ps23.Contains("sideAllows(")
			&& ps23.Contains("logSkip(\"side-off\""), "PS_23 nested ESide (no ETradeSide / sideAllows): a blocked side logs side-off and uses the day (spec 39 section 4 step 8)");
		Check(ps23.Contains("optionalCostFloor(1)") && !ps23.Contains("requireCostFloor(") && ps23.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }")
			&& Regex.IsMatch(ps23, @"private void resetRun\(\)\s*\{\s*m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;") && Regex.IsMatch(ps23, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"),
			"PS_23 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc, m_floorResolved reset in resetRun (one startup Warning on a no-cost row, no throw)");
		Check(!Regex.IsMatch(ps23, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\bRestingEntry\b|\bhonorExit\(|\bm_resting\b|\bsized\(|\brequireRing\(|\bringAgo\(") && !ps23.Contains("[Obsolete"),
			"PS_23 drops the port's Gate / ExitMode / hostGate / entryCutoff / sandboxBook / RestingEntry / sized() / ring lookback (spec 39 section 12)");
		Check(ps23.Contains("\"PS23LE\"") && ps23.Contains("\"PS23SE\"") && ps23.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS23LE\", EOrderAction.Buy))")
			&& ps23.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS23SE\", EOrderAction.SellShort))")
			&& ps23.Contains("(entryOpen() ? m_le : null)?.Send(m_trigger, q);") && ps23.Contains("(entryOpen() ? m_se : null)?.Send(m_trigger, q);")
			&& ps23.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && ps23.Contains("GxOrderPrefix = \"PS23\"; createGxOrders();"),
			"PS_23 orders: buy-stop PS23LE / sell-stop PS23SE through entryOpen(); exits are GX's (prefix PS23)");
		Check(ps23.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps23.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps23.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& ps23.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps23.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps23.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps23.Contains("GxConfig.FlatByHHMM = -1;")
			&& ps23.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && ps23.Contains("GxMinutesToNews = minutesToNews();"),
			"PS_23 GX: EntryProvided, SingleTarget, FinalTargetUnit Points, no BE / trail, FlatByHHMM -1 (15:55 ET), Data1 bar minutes, GxMinutesToNews before exitBar");
		Check(ps23.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20;") && Regex.IsMatch(ps23, @"NeedsDaily = true; DailyConfig\.dataStream = 2;[^\n]*\*/ DailyConfig\.atrLength = 20;")
			&& ps23.Contains("DailyConfig.atrRestartOnRoll = false;") && !ps23.Contains("logMissingData(\"Data2\")"),
			"PS_23 M-DAILY: NeedsDaily, DailyConfig.dataStream = 2 (the Data2 daily series) in Create and re-applied before base.StartCalc; no unused Data2 guard (spec 39 G15, section 14 item 7)");
		Check(ps23.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && ps23.Contains("PriorRthProfile()") && ps23.Contains("prior.isPartial") && ps23.Contains("profileCrossesRoll(prior)")
			&& ps23.Contains("ProfileShape(prior)"), "PS_23 prior RTH profile: Own RTH profiles, isPartial skipped as warmup, profileCrossesRoll, ProfileShape");
		Check(ps23.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && ps23.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;")
			&& ps23raw.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table") && ps23.Contains("IsRollWindow(day) || rollOn(1)") && ps23.Contains("rollResetOn(1)"),
			"PS_23 rolls: Table from the profile (one statement), Off on a non-futures symbol, the header Engine settings line, roll gate IsRollWindow(day) || rollOn(1), pending stop cancelled on rollResetOn(1) (G11)");
		Check(ps23.Contains("EventConfig.enabled = true;") && ps23.Contains("EventConfig.blackoutTier = EEventTier.T1;") && ps23.Contains("if (EventBlackout) return \"event-blackout\";")
			&& ps23.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "PS_23 enables the event calendar in Create (tier-1 -2/+10, no flatten) and tests the NewsExitMinutes window with newsWindow()");
		Check(!Regex.IsMatch(ps23, @"\bIsRth\(") && ps23.Contains("bool rth = IsRthValueBarEt(et);") && ps23.Contains("new _Ps23Bucket(30)") && ps23.Contains("new _Ps23Bucket(5)"),
			"PS_23 tests RTH bars by ET close time (IsRthValueBarEt), never IsRth(); 30-minute and 5-minute bars built from Data1");
		Check(ps23.Contains("if (m_armed && !GxArmed) { clearPending(); m_day.ClearPending();") && ps23.Contains("if (q != m_restQty)") && !ps23.Contains("q != m_restQty || !GxArmed"),
			"PS_23 same-bar fill and exit (while flat, m_armed && !GxArmed) clears the pending stop and never resends; re-exitPlan only when q != m_restQty (Rev 1.1 B2)");
		Check(Regex.IsMatch(ps23, @"private void cancelPending\(string key, string detail\)\s*\{\s*m_day\.ClearPending\(\);\s*clearPending\(\);\s*if \(GxArmed && StrategyInfo\.MarketPosition == 0\) exitDisarm\(\);")
			&& ps23.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && ps23.Contains("cancelPending(\"entry-expired\"") && ps23.Contains("cancelPending(\"roll-window\"")
			&& ps23.Contains("cancelPending(\"trigger-passed\"") && ps23.Contains("cancelPending(\"acceptance-lost\"") && ps23.Contains("cancelPending(\"hl-broken\""),
			"PS_23 every cancel path (hl-broken, acceptance-lost, roll-window, entry-expired, trigger-passed, the day reset) disarms GX while flat (Rev 1.1 G1); the pending stop is cancelled at the entry cut-off");
		Check(ps23.Contains("throw new ArgumentException(\"_PS_23_ProfileShapeAt: \" + msg);") && ps23.Contains("_Ps23Rules.InputProblems(AcceptPeriods, TargetAtrLong, TargetAtrShort, NoEntryMinutesBeforeFlat)"),
			"PS_23 StartCalc validates AcceptPeriods, TargetAtrLong / TargetAtrShort and NoEntryMinutesBeforeFlat with Error + throw (Rev 1.1 G13)");
		Check(ps23.Contains("AcceptPeriods = 2;") && ps23.Contains("TargetAtrLong = 0.5; TargetAtrShort = 0.5;") && ps23.Contains("Side = ESide.Both;") && ps23.Contains("NewsExitMinutes = 0;") && ps23.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_23 defaults: Both, AcceptPeriods 2, target 0.5 x ATR20d, news off, cut-off 25");
		foreach (string pair in new[] { "TargetAtr" })
			Check(Regex.IsMatch(ps23, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps23, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_23 " + pair + " is a Long / Short input pair (spec 39 section 8.2)");
		foreach (string key in new[] { "warmup", "prior-crosses-roll", "no-shape", "acceptance-lost", "hl-broken", "trigger-passed", "stop-beyond-entry", "no-target", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff", "entry-expired" })
			Check(ps23.Contains("\"" + key + "\""), "PS_23 logs the " + key + " skip key (spec 39 section 9)");
		Check(ps23.Contains("ID + \" CFG ") && ps23.Contains("ID + \" SHAPE ") && ps23.Contains("ID + \" ACCEPT ") && ps23.Contains("ID + \" HL ") && ps23.Contains("ID + \" EXIT ") && ps23.Contains("logSignal(ID,"),
			"PS_23 logging: CFG (floorTicks, roll, AcceptPeriods, Side), SHAPE, ACCEPT, HL, EXIT and logSignal lines");
		int ps23If = ps23.IndexOf("#if !PS23_OFFMC", StringComparison.Ordinal), ps23RulesAt = ps23.IndexOf("internal static class _Ps23Rules", StringComparison.Ordinal), ps23ClassAt = ps23.IndexOf("public class _PS_23_ProfileShapeAt", StringComparison.Ordinal);
		Check(ps23If > 0 && ps23RulesAt > 0 && ps23RulesAt < ps23If && ps23ClassAt > ps23If && ps23.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_23 the internal _Ps23Rules sit outside #if !PS23_OFFMC and the strategy class inside it (tests/Ps23Tests)");
		Check(Regex.IsMatch(ps23, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps23, @"\$"""), "PS_23 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps23raw.Contains("// Rules version: specs/strategies/39-ps-23-profile-shape-next-session-tilt.md Rev 1.1") && ps23.Contains("private const string RulesVersion = \"spec39-rev1.1\";")
			&& ps23raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (daily ATR20 and ADV20, AdvDataStream).") && !ps23raw.Contains("Data2 = 30-minute"),
			"PS_23 header and CFG name spec 39 Rev 1.1; header section 8 declares Data2 = 1-day");
		foreach (string inp in new[] { "Side", "AcceptPeriods", "TargetAtrLong", "TargetAtrShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps23raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps23raw.Substring(hi, Math.Min(1600, ps23raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_23 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// SP-07 full-spec rebuild (spec 40 Rev 1.1, Batch 13 PR 2 of 3): rebuilt in place (file and class kept), typed nested ESide / ERebreakWindow and
		// Long / Short pairs, PortfolioFamily = SP, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), SP07LE / SP07SE stop
		// entries through entryOpen() (no Gate / hostGate / sandboxBook), GX exits only, no NeedsDaily, 5-minute bars built from Data1 (no Data2 guard),
		// the failure carried across sessions, rollResetOn(1) before any early return, the pending stop cancelled at the cut-off, the event calendar
		// enabled, RTH tested by ET close time (not IsRth()), _Sp07Rules outside #if !SP07_OFFMC.
		string sp07raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_SP_07_", StringComparison.Ordinal)));
		string sp07 = Regex.Replace(sp07raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(sp07, @"public class _SP_07_FailedFailureRe : _VolumeProfileFuturesBase\b") && sp07.Contains("[IOGMode(IOGMode.Disabled)]"), "SP_07 rebuilt in place: class _SP_07_FailedFailureRe on _VolumeProfileFuturesBase, IOG disabled");
		Check(sp07.Contains("protected override string PortfolioFamily { get { return \"SP\"; } }"), "SP_07 sets PortfolioFamily = SP (spec 40 section 6, G10)");
		Check(sp07.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(sp07, @"\boptionalCostFloor\(").Count == 1 && !sp07.Contains("requireCostFloor(")
			&& sp07.Contains("m_floorResolved = false;") && Regex.IsMatch(sp07, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "SP_07 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(sp07.Contains("\"SP07LE\", EOrderAction.Buy") && sp07.Contains("\"SP07SE\", EOrderAction.SellShort") && Regex.Matches(sp07, @"OrderCreator\.").Count == 2 && sp07.Contains("GxOrderPrefix = \"SP07\"; createGxOrders();")
			&& sp07.Contains("(entryOpen() ? m_le : null)?.Send(m_trigger, q);") && sp07.Contains("(entryOpen() ? m_se : null)?.Send(m_trigger, q);")
			&& sp07.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "SP_07 orders: SP07LE / SP07SE stop entries through entryOpen(); exits are GX's");
		Check(!Regex.IsMatch(sp07, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\bRestingEntry\b|\bhonorExit\("), "SP_07 no hostGate, no sandboxBook, no Gate / ExitMode (own-entry entryOpen() pattern)");
		Check(!sp07.Contains("NeedsDaily") && !sp07.Contains("DailyConfig") && !sp07.Contains("logMissingData("), "SP_07 no NeedsDaily / DailyConfig (N3) and no unused Data2 guard");
		Check(sp07.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && sp07.Contains("public enum ERebreakWindow { SameSession, TwoSessions }") && sp07.Contains("RebreakWindow = ERebreakWindow.TwoSessions;"), "SP_07 nested ESide and ERebreakWindow (default TwoSessions)");
		Check(sp07.Contains("if (newDay) newDayReset();") && Regex.IsMatch(sp07, @"private void newDayReset\(\)\s*\{\s*if \(m_armed\) cancelPending\(") && !sp07.Substring(sp07.IndexOf("private void newDayReset()", StringComparison.Ordinal), sp07.IndexOf("private void readLevel", StringComparison.Ordinal) - sp07.IndexOf("private void newDayReset()", StringComparison.Ordinal)).Contains("DropCarried"), "SP_07 day reset cancels a pending stop and keeps the carried failure across sessions");
		Check(Regex.IsMatch(sp07, @"if \(rollResetOn\(1\)\) rollReset\(\);[\s\S]*m_book\.Roll\(day\)"), "SP_07 rollResetOn(1) checked on every closed Data1 bar before the day reset (G5)");
		Check(sp07.Contains("cancelPending(\"entry-expired\"") && sp07.Contains("if (!entryOpen()) { cancelPending(\"entry-expired\""), "SP_07 pending stop cancelled at the entry cut-off (entry-expired)");
		Check(sp07.Contains("EventConfig.enabled = true;") && sp07.Contains("EventConfig.blackoutTier = EEventTier.T1;"), "SP_07 event calendar enabled");
		Check(!Regex.IsMatch(sp07, @"\bIsRth\(") && sp07.Contains("_Sp07Rules.RthFive("), "SP_07 RTH test by ET close time, not IsRth()");
		Check(sp07.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && sp07.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;") && sp07raw.Contains("RollDetection = Table (the CME roll-date table"), "SP_07 keeps the roll-table statement, the non-futures Off line and the header Engine settings line (G11)");
		Check(sp07.Contains("throw new ArgumentException(") && sp07.Contains("_Sp07Rules.InputProblems("), "SP_07 StartCalc invalid inputs Error + throw (G13)");
		Check(sp07.Contains("_Sp07Rules.SameBarFillExit(m_armed, GxArmed, StrategyInfo.MarketPosition)") && sp07.Contains("if (q != m_restQty)") && sp07.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "SP_07 same-bar fill and exit check, re-plan only on q change (B2), cancel paths disarm GX (G1)");
		int sp07If = sp07.IndexOf("#if !SP07_OFFMC", StringComparison.Ordinal), sp07RulesAt = sp07.IndexOf("internal static class _Sp07Rules", StringComparison.Ordinal), sp07ClassAt = sp07.IndexOf("public class _SP_07_FailedFailureRe", StringComparison.Ordinal);
		Check(sp07If > 0 && sp07RulesAt > 0 && sp07RulesAt < sp07If && sp07ClassAt > sp07If && sp07.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "SP_07 the internal _Sp07Rules sit outside #if !SP07_OFFMC and the strategy class inside it (tests/Sp07Tests)");
		Check(Regex.IsMatch(sp07, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(sp07, @"\$"""), "SP_07 escapes the colon in TimeSpan formats; no interpolated strings");
		// PS-24 full-spec rebuild (spec 09 Rev 1.3, Batch 3): typed nested inputs and Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once
		// (optionalCostFloor(1) resolved once per run), distinct market / stop entry order names, GX SingleTarget in R multiples, the pending-stop lifecycle,
		// the roll gate IsRollWindow(day) || rollOn(1), GxMinutesToNews = minutesToNews() before exitBar, and _Ps24Rules outside #if !PS24_OFFMC.
		string ps24 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_24_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(ps24.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_24 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps24.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps24, @"\boptionalCostFloor\(").Count == 1 && !ps24.Contains("requireCostFloor(")
			&& ps24.Contains("m_floorResolved = false;") && Regex.IsMatch(ps24, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_24 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps24, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(ps24, @"\[Input\]\s*public\s+EPs24Level\s+Level\b") && Regex.IsMatch(ps24, @"\[Input\]\s*public\s+EPs24Entry\s+EntryMode\b")
			&& ps24.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && ps24.Contains("public enum EPs24Level { OvernightExtreme, PriorRthExtreme }") && ps24.Contains("public enum EPs24Entry { CloseBeyond, HigherLow, WickRetest }")
			&& ps24.Contains("Side = ESide.Both; Level = EPs24Level.OvernightExtreme; EntryMode = EPs24Entry.CloseBeyond;") && ps24.Contains("TargetRLong = 1.5; TargetRShort = 1.5;") && ps24.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;"),
			"PS_24 uses the spec's typed nested inputs; defaults Both, OvernightExtreme, CloseBeyond, TargetR 1.5, delta floor 2 ticks");
		foreach (string pair in new[] { "ClosesNeeded", "DeltaMinTicks", "DeltaAtr", "MinOutsideAtr", "StopAtr", "TargetR", "EntryValidBars", "WickRetestTolAtr", "WickFraction", "WickRetestCloseLoc" })
			Check(Regex.IsMatch(ps24, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps24, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_24 " + pair + " is a Long / Short input pair (spec 09 section 8.2)");
		Check(ps24.Contains("\"PS24LE\", EOrderAction.Buy") && ps24.Contains("\"PS24SE\", EOrderAction.SellShort") && ps24.Contains("\"PS24LESTP\", EOrderAction.Buy") && ps24.Contains("\"PS24SESTP\", EOrderAction.SellShort")
			&& ps24.Contains("m_le = OrderCreator.MarketNextBar(") && ps24.Contains("m_leStp = OrderCreator.Stop(") && ps24.Contains("GxOrderPrefix = \"PS24\"; createGxOrders();") && !Regex.IsMatch(ps24, @"EOrderAction\.(Sell|BuyToCover)\b"),
			"PS_24 order names: PS24LE / PS24SE market, PS24LESTP / PS24SESTP stop; exits are GX's (PS24LS / LT / LX), the host creates no exit order");
		Check(ps24.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps24.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;") && ps24.Contains("GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;")
			&& ps24.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps24.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps24.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps24.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);")
			&& ps24.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps24.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"), "PS_24 GX: SingleTarget, FinalTargetUnit RMultiple = TargetRLong / TargetRShort, no BE / trail, flat by 15:55 ET, Data1 bar minutes");
		Check(Regex.IsMatch(ps24, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !ps24.Contains("GxMinutesToNews = double.NaN") && ps24.Contains("if (NewsExitMinutes <= 0) return double.NaN;"), "PS_24 sets GxMinutesToNews = minutesToNews() before exitBar (R2)");
		Check(ps24.Contains("return IsRollWindow(day) || rollOn(1);") && !ps24.Contains("sandboxBook(") && !ps24.Contains("sendExits"), "PS_24 roll gate IsRollWindow(day) || rollOn(1); no sandboxBook, no local sendExits");
		Check(ps24.Contains("if (m_armed && !GxArmed) {") && ps24.Contains("if (q != m_restQty || !GxArmed)") && ps24.Contains("if (GxArmed) exitDisarm();") && ps24.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps24.Contains("(entryOpen() ? m_le : null)?.Send(q);")
			&& ps24.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal) < ps24.IndexOf("pendingBar(day, fresh);", StringComparison.Ordinal), "PS_24 pending stop: armed && !GxArmed fill check first, exitPlan again when q != m_restQty || !GxArmed (R1), exitDisarm on cancel");
		Check(Regex.IsMatch(ps24, @"sizerNeeds\([^;]*\);[^;]*;[^;]*;\s*PriceActionConfig\.enabled = EntryMode == EPs24Entry\.HigherLow;[\s\S]*base\.StartCalc\(\);") && !ps24.Contains("portfolioArm(") && !Regex.IsMatch(ps24, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"PS_24 PriceActionConfig.enabled from EntryMode after sizerNeeds and before base.StartCalc; no portfolioArm, no position-size cap");
		int ps24If = ps24.IndexOf("#if !PS24_OFFMC", StringComparison.Ordinal), ps24RulesAt = ps24.IndexOf("internal static class _Ps24Rules", StringComparison.Ordinal), ps24AttAt = ps24.IndexOf("internal sealed class _Ps24Attempt", StringComparison.Ordinal), ps24ClassAt = ps24.IndexOf("public class _PS_24_OvernightBreak", StringComparison.Ordinal);
		Check(ps24If > 0 && ps24RulesAt > 0 && ps24RulesAt < ps24If && ps24AttAt > 0 && ps24AttAt < ps24If && ps24ClassAt > ps24If && ps24.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_24 the internal _Ps24Rules / _Ps24Attempt sit outside #if !PS24_OFFMC and the strategy class inside it");
		Check(Regex.IsMatch(ps24, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps24, @"\.ToString\(\s*""[hH]{2}:mm"), "PS_24 escapes the colon in TimeSpan formats");
		// PS-08 full-spec rebuild (spec 11 Rev 1.4, Batch 3 PR 3 of 3): in place, keeping MT-03's hook (hostGate(int side, out string why), [Input] ETradeSide Side,
		// the (object _ctx) constructor, the _VolumeProfileFuturesBase base), embedded GX with FinalTargetUnit Points / the EX-05 trail, the HL pending stop lifecycle,
		// optionalCostFloor(1) once per run, PortfolioFamily = PS (MT-03 inherits it), and the internal _Ps08Rules / _Ps08IbHistory / _Ps08Attempt outside #if !PS08_OFFMC.
		string ps08 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_08_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(ps08.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_08 sets PortfolioFamily = PS (m-port pm.family; MT-03 inherits it)");
		Check(ps08.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps08, @"\boptionalCostFloor\(").Count == 1 && !ps08.Contains("requireCostFloor(")
			&& ps08.Contains("m_floorResolved = false;") && Regex.IsMatch(ps08, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_08 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps08, @"public class _PS_08_NarrowIbBreak : _VolumeProfileFuturesBase\b") && ps08.Contains("public _PS_08_NarrowIbBreak(object _ctx) : base(_ctx)")
			&& Regex.IsMatch(ps08, @"protected virtual bool hostGate\(int side, out string why\)") && Regex.IsMatch(ps08, @"\[Input\]\s*public\s+ETradeSide\s+Side\s*\{") && ps08.Contains("if (!sideAllows(Side, side > 0))")
			&& ps08.Contains("[IOGMode(IOGMode.Disabled)]"), "PS_08 keeps MT-03's hook: hostGate(int side, out string why), [Input] ETradeSide Side honoured via sideAllows, (object _ctx), _VolumeProfileFuturesBase, IOG disabled");
		Check(Regex.IsMatch(ps08, @"\[Input\]\s*public\s+EPs08Entry\s+EntryMode\b") && Regex.IsMatch(ps08, @"\[Input\]\s*public\s+EPs08Exit\s+ExitMode\b") && ps08.Contains("public enum EPs08Entry { HigherLow, Close }") && ps08.Contains("public enum EPs08Exit { IbTarget, Trail }")
			&& ps08.Contains("Side = ETradeSide.Both; EntryMode = EPs08Entry.HigherLow; ExitMode = EPs08Exit.IbTarget;") && ps08.Contains("IbTierPct = 0.33; IbLookback = 20;") && ps08.Contains("DeltaTicksLong = 1; DeltaTicksShort = 1;")
			&& ps08.Contains("StopInsideIbLong = 0.25; StopInsideIbShort = 0.25;") && ps08.Contains("TargetIbLong = 1.0; TargetIbShort = 1.0;") && ps08.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && ps08.Contains("ClosesNeededLong = 2; ClosesNeededShort = 2;"),
			"PS_08 typed nested EPs08Entry / EPs08Exit inputs with the locked defaults (HigherLow, IbTarget, 0.33, 20, 1 tick, 0.25 / 1.0 x IB, 2 bars, 2 closes)");
		foreach (string pair in new[] { "ClosesNeeded", "DeltaTicks", "StopInsideIb", "TargetIb", "EntryValidBars" })
			Check(Regex.IsMatch(ps08, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps08, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_08 " + pair + " is a Long / Short input pair (spec 11 section 8.2)");
		Check(!ps08.Contains("class Ps08Config") && !ps08.Contains("Cfg.") && !Regex.IsMatch(ps08, @"/\s*100\b"), "PS_08 drops the port's Cfg class; IbTierPct is a 0..1 fraction (no /100)");
		Check(ps08.Contains("\"PS08LE\", EOrderAction.Buy") && ps08.Contains("\"PS08SE\", EOrderAction.SellShort") && ps08.Contains("\"PS08LESTP\", EOrderAction.Buy") && ps08.Contains("\"PS08SESTP\", EOrderAction.SellShort")
			&& ps08.Contains("m_le = OrderCreator.MarketNextBar(") && ps08.Contains("m_leStp = OrderCreator.Stop(") && ps08.Contains("GxOrderPrefix = \"PS08\"; createGxOrders();") && !Regex.IsMatch(ps08, @"EOrderAction\.(Sell|BuyToCover)\b") && !ps08.Contains("sendExits"),
			"PS_08 orders: PS08LE / PS08SE market (Close), PS08LESTP / PS08SESTP stop (HigherLow); exits are GX only (PS08LS / PS08LT / PS08LX), no local sendExits");
		Check(ps08.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps08.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps08.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);")
			&& ps08.Contains("GxConfig.TargetMode = ETargetMode.None;") && ps08.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;") && ps08.Contains("GxConfig.BreakEven = EBreakEven.Off;") && !ps08.Contains("EBreakEven.On")
			&& ps08.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps08.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);") && ps08.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps08.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"PS_08 GX: IbTarget SingleTarget with FinalTargetUnit Points = |target - entry|, Trail = BarExtreme from the first bar, BreakEven Off in every cell, flat by 15:55 ET, NewsExitMinutes, BarMinutes = Data1");
		Check(Regex.IsMatch(ps08, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !ps08.Contains("GxMinutesToNews = double.NaN") && ps08.Contains("if (NewsExitMinutes <= 0) return double.NaN;"), "PS_08 sets GxMinutesToNews = minutesToNews() before exitBar (R2)");
		Check(Regex.Matches(ps08, @"GxTrailLow = double\.NegativeInfinity; GxTrailHigh = double\.PositiveInfinity;").Count >= 3 && ps08.Contains("if (double.IsNaN(GxTrailLow)) {") && ps08.Contains("_Ps08Rules.Ex05Level(m_side, pv.price, out lo, out hi);") && ps08.Contains("GxTrailLow = lo; GxTrailHigh = hi;"),
			"PS_08 EX-05 trail: +/-inf at exitPlan, NaN guard in position, the raw pivot price only for pivots after the fill (PS-25 wiring)");
		Check(ps08.Contains("return IsRollWindow(day) || rollOn(1);") && !ps08.Contains("sandboxBook(") && ps08.IndexOf("ibBar(day);", StringComparison.Ordinal) < ps08.IndexOf("exitBar();", StringComparison.Ordinal), "PS_08 roll gate IsRollWindow(day) || rollOn(1); the IB width is recorded every session before the gates (I12); no sandboxBook");
		Check(ps08.Contains("if (m_armed && !GxArmed) {") && ps08.Contains("if (q != m_restQty || !GxArmed)") && ps08.Contains("if (GxArmed) exitDisarm();") && ps08.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps08.Contains("(entryOpen() ? m_le : null)?.Send(q);")
			&& ps08.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal) < ps08.IndexOf("pendingBar(day, fresh);", StringComparison.Ordinal), "PS_08 HL pending stop: armed && !GxArmed fill check first, exitPlan again when q != m_restQty || !GxArmed (R1), exitDisarm on cancel / expiry");
		Check(Regex.Matches(ps08, @"\bhostGate\(side, out why\)").Count == 2 && !MethodBody(ps08, @"private\s+void\s+pendingBar\s*\(").Contains("hostGate(") && !MethodBody(ps08, @"void\s+CalcBar\s*\(\s*\)").Contains("hostGate("),
			"PS_08 calls hostGate once per attempt: at the Close acceptance and at the HL arm, never on a resend (I2)");
		Check(Regex.IsMatch(ps08, @"sizerNeeds\([^;]*\);[^;]*;\s*PriceActionConfig\.enabled = true;\s*PriceActionConfig\.dataStream = 2;[\s\S]*base\.StartCalc\(\);") && !ps08.Contains("portfolioArm(") && !Regex.IsMatch(ps08, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"PS_08 StartCalc: sizerNeeds first, PRICEACTION on Data2 (5-minute pivots), no position-size cap");
		int ps08If = ps08.IndexOf("#if !PS08_OFFMC", StringComparison.Ordinal), ps08RulesAt = ps08.IndexOf("internal static class _Ps08Rules", StringComparison.Ordinal), ps08HistAt = ps08.IndexOf("internal sealed class _Ps08IbHistory", StringComparison.Ordinal),
			ps08AttAt = ps08.IndexOf("internal sealed class _Ps08Attempt", StringComparison.Ordinal), ps08ClassAt = ps08.IndexOf("public class _PS_08_NarrowIbBreak", StringComparison.Ordinal);
		Check(ps08If > 0 && ps08RulesAt > 0 && ps08RulesAt < ps08If && ps08HistAt > 0 && ps08HistAt < ps08If && ps08AttAt > 0 && ps08AttAt < ps08If && ps08ClassAt > ps08If && ps08.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_08 the internal _Ps08Rules / _Ps08IbHistory / _Ps08Attempt sit outside #if !PS08_OFFMC and the strategy class inside it (tests/Ps08Tests)");
		Check(Regex.IsMatch(ps08, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps08, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps08, @"\$"""), "PS_08 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		// MT-03 on the rebuilt host (spec 11 section 14 item 7, locked by Ettienne 2026-12-27): stays on the Close market entry, its constructor sets it, no input or orders of its own.
		string mt03raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_MT_03_", StringComparison.Ordinal))), mt03 = Regex.Replace(Regex.Replace(mt03raw, @"/\*[\s\S]*?\*/", ""), @"//[^\n]*", "");
		Check(Regex.IsMatch(mt03, @"public class _MT_03_CompositeValueGate : _PS_08_NarrowIbBreak\b") && Regex.IsMatch(mt03, @"protected override bool hostGate\(int side, out string why\)")
			&& Regex.IsMatch(mt03, @"public _MT_03_CompositeValueGate\(object _ctx\) : base\(_ctx\) \{ Side = ETradeSide\.Both; EntryMode = EPs08Entry\.Close; \}"), "MT_03 derives from PS_08, overrides hostGate(int side, out string why) and its constructor sets Side = Both and EntryMode = EPs08Entry.Close (item 7)");
		Check(!mt03.Contains("[Input]") && !mt03.Contains("OrderCreator.") && !mt03.Contains("PortfolioFamily") && !mt03.Contains("optionalCostFloor(") && !mt03.Contains("sizerNeeds(") && !mt03.Contains("proposeSize("),
			"MT_03 declares no [Input], orders, PortfolioFamily override, cost floor or sizer of its own (inherits PS from PS_08)");
		Check(!mt03raw.Contains("GX is not built") && !mt03raw.Contains("GX is specified and not yet in the build") && !mt03raw.Contains("_GenericExit is not in this build") && mt03raw.Contains("// Size: inherited from _PS_08_NarrowIbBreak: the #159 shared sizer"),
			"MT_03 header describes the embedded GX exits inherited from PS_08 (no stale 'GX is not built' lines) and keeps the inherited-sizer line");
		// PS-19 full-spec rebuild (spec 13 Rev 1.2, Batch 4): rebuilt in place (file and class kept), typed nested ESide / EPs19Level (PoorOnly, AnyPriorExtreme,
		// NonPoorOnly) and Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS19LE / PS19SE
		// market entries through entryOpen() (no Gate / hostGate / entryCutoff), GX exits only (PS19LS / LT / LX) with SingleTarget in R multiples, FlatByHHMM -1,
		// TimeStopMinutes / MaxHoldDays 0 (N6), the roll gate IsRollWindow(day) || rollOn(1), GxMinutesToNews = minutesToNews() before exitBar, _Ps19Rules outside #if !PS19_OFFMC.
		string ps19 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_19_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(Regex.IsMatch(ps19, @"public class _PS_19_PoorHighRun : _VolumeProfileFuturesBase\b") && ps19.Contains("public _PS_19_PoorHighRun(object _ctx) : base(_ctx)") && ps19.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_19 rebuilt in place: class _PS_19_PoorHighRun on _VolumeProfileFuturesBase, IOG disabled (spec 13 section 14 item 6)");
		Check(ps19.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_19 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps19.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps19, @"\boptionalCostFloor\(").Count == 1 && !ps19.Contains("requireCostFloor(")
			&& ps19.Contains("m_floorResolved = false;") && Regex.IsMatch(ps19, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_19 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps19, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(ps19, @"\[Input\]\s*public\s+EPs19Level\s+LevelMode\b") && ps19.Contains("public enum ESide { Both, LongOnly, ShortOnly }")
			&& ps19.Contains("public enum EPs19Level { PoorOnly, AnyPriorExtreme, NonPoorOnly }") && ps19.Contains("Side = ESide.Both; LevelMode = EPs19Level.PoorOnly;") && ps19.Contains("TargetRLong = 1.0; TargetRShort = 1.0;")
			&& ps19.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;") && ps19.Contains("DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;") && ps19.Contains("WindowStartHHMM = 945; WindowEndHHMM = 1430;"),
			"PS_19 typed nested inputs with the locked defaults: Both, PoorOnly (NonPoorOnly = K-FL control), TargetR 1.0, delta max(2 ticks, 0.10 x ATR5), window 09:45-14:30");
		foreach (string pair in new[] { "PoorFraction", "PoorMinRows", "DeltaMinTicks", "DeltaAtr", "StopAtr", "TargetR" })
			Check(Regex.IsMatch(ps19, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps19, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_19 " + pair + " is a Long / Short input pair (spec 13 section 8.2)");
		Check(!Regex.IsMatch(ps19, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(") && !ps19.Contains("Cfg.") && !ps19.Contains("class Ps19Config"), "PS_19 drops the port's Cfg, Gate and ExitMode (no hostGate / entryCutoff)");
		Check(ps19.Contains("\"PS19LE\", EOrderAction.Buy") && ps19.Contains("\"PS19SE\", EOrderAction.SellShort") && Regex.Matches(ps19, @"OrderCreator\.").Count == 2 && ps19.Contains("GxOrderPrefix = \"PS19\"; createGxOrders();")
			&& !Regex.IsMatch(ps19, @"EOrderAction\.(Sell|BuyToCover)\b") && ps19.Contains("(entryOpen() ? m_le : null)?.Send(q);") && ps19.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& ps19.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_19 orders: PS19LE / PS19SE market through entryOpen(); exits are GX's (PS19LS / PS19LT / PS19LX), the host creates no exit order");
		Check(ps19.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps19.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;") && ps19.Contains("GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;")
			&& ps19.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps19.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps19.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps19.Contains("GxConfig.FlatByHHMM = -1;")
			&& ps19.Contains("GxConfig.TimeStopMinutes = 0;") && ps19.Contains("GxConfig.MaxHoldDays = 0;") && ps19.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps19.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"PS_19 GX: SingleTarget, FinalTargetUnit RMultiple = TargetRLong / TargetRShort, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStopMinutes / MaxHoldDays 0 (N6), Data1 bar minutes");
		Check(Regex.IsMatch(ps19, @"double gxStop = exitPlan\(side > 0, entry, structural, q, mkt, name\);") && ps19.Contains("double tick = orderTick(), entry = m_c5;"), "PS_19 exitPlan takes the qualifying 5-minute close as the planned entry (N3)");
		Check(Regex.IsMatch(ps19, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !ps19.Contains("GxMinutesToNews = double.NaN") && ps19.Contains("if (NewsExitMinutes <= 0) return double.NaN;"), "PS_19 sets GxMinutesToNews = minutesToNews() before exitBar (R2)");
		Check(ps19.Contains("return IsRollWindow(day) || rollOn(1);") && !ps19.Contains("sandboxBook(") && !ps19.Contains("portfolioArm(") && !Regex.IsMatch(ps19, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"), "PS_19 roll gate IsRollWindow(day) || rollOn(1); no sandboxBook, no portfolioArm, no position-size cap");
		int ps19If = ps19.IndexOf("#if !PS19_OFFMC", StringComparison.Ordinal), ps19RulesAt = ps19.IndexOf("internal static class _Ps19Rules", StringComparison.Ordinal), ps19AttAt = ps19.IndexOf("internal sealed class _Ps19Attempt", StringComparison.Ordinal), ps19ClassAt = ps19.IndexOf("public class _PS_19_PoorHighRun", StringComparison.Ordinal);
		Check(ps19If > 0 && ps19RulesAt > 0 && ps19RulesAt < ps19If && ps19AttAt > 0 && ps19AttAt < ps19If && ps19ClassAt > ps19If && ps19.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_19 the internal _Ps19Rules / _Ps19Attempt sit outside #if !PS19_OFFMC and the strategy class inside it (tests/Ps19Tests)");
		Check(Regex.IsMatch(ps19, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps19, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps19, @"\$"""), "PS_19 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		// DV-23 full-spec rebuild (spec 14 Rev 1.3, Batch 4 PR 3 of 3): rebuilt in place (file and class kept), typed nested ESide and Long / Short pairs,
		// PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), DV23LE / DV23SE market entries through entryOpen()
		// (no Gate / ExitMode / hostGate / entryCutoff / sandboxBook), GX exits only (DV23LS / LT / LX) with SingleTarget in Points (FinalTargetValue = |target - entry|),
		// FlatByHHMM -1, TimeStopMinutes / MaxHoldDays 0 (N6), the roll gate, GxMinutesToNews = minutesToNews() before exitBar, no Data2, _Dv23Rules outside #if !DV23_OFFMC.
		string dv23 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_DV_23_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(Regex.IsMatch(dv23, @"public class _DV_23_InitialBalanceDraw : _VolumeProfileFuturesBase\b") && dv23.Contains("public _DV_23_InitialBalanceDraw(object _ctx) : base(_ctx)") && dv23.Contains("[IOGMode(IOGMode.Disabled)]"),
			"DV_23 rebuilt in place: class _DV_23_InitialBalanceDraw on _VolumeProfileFuturesBase, IOG disabled (spec 14 section 14 item 7)");
		Check(dv23.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "DV_23 sets PortfolioFamily = PS (m-port pm.family; catalogue family PS)");
		Check(dv23.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(dv23, @"\boptionalCostFloor\(").Count == 1 && !dv23.Contains("requireCostFloor(")
			&& dv23.Contains("m_floorResolved = false;") && Regex.IsMatch(dv23, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "DV_23 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(dv23, @"\[Input\]\s*public\s+ESide\s+Side\b") && dv23.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && dv23.Contains("Side = ESide.Both; TouchInclusive = true;") && dv23.Contains("DecisionHHMM = 1030;")
			&& dv23.Contains("StopIbLong = 0.25; StopIbShort = 0.25;") && dv23.Contains("TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;") && Regex.IsMatch(dv23, @"\[Input\]\s*public\s+bool\s+TouchInclusive\b"),
			"DV_23 typed nested inputs with the locked defaults: Both, decision 10:30 ET, StopIb 0.25, target offset 1 tick, inclusive touch");
		foreach (string pair in new[] { "StopIb", "TargetOffsetTicks" })
			Check(Regex.IsMatch(dv23, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(dv23, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "DV_23 " + pair + " is a Long / Short input pair (spec 14 section 8.2)");
		Check(!Regex.IsMatch(dv23, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|m_resting") && !dv23.Contains("IsExist(2)") && !dv23.Contains("logMissingData(") && !dv23.Contains("BarsOfData(2)"),
			"DV_23 drops the port's Gate, ExitMode, hostGate / entryCutoff, sandboxBook / RestingEntry and the Data2 requirement (locked item 6)");
		Check(dv23.Contains("\"DV23LE\", EOrderAction.Buy") && dv23.Contains("\"DV23SE\", EOrderAction.SellShort") && Regex.Matches(dv23, @"OrderCreator\.").Count == 2 && Regex.Matches(dv23, @"Contracts\.UserSpecified").Count == 2
			&& dv23.Contains("GxOrderPrefix = \"DV23\"; createGxOrders();") && !Regex.IsMatch(dv23, @"EOrderAction\.(Sell|BuyToCover)\b") && !dv23.Contains("\"DV23LX\"") && !dv23.Contains("\"DV23LT\"") && !dv23.Contains("\"DV23LS\"")
			&& dv23.Contains("(entryOpen() ? m_le : null)?.Send(q);") && dv23.Contains("(entryOpen() ? m_se : null)?.Send(q);") && dv23.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"),
			"DV_23 orders: DV23LE / DV23SE market through entryOpen(); exits are GX's (DV23LS / DV23LT / DV23LX), the host creates no exit order");
		Check(dv23.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && dv23.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && dv23.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);")
			&& dv23.Contains("GxConfig.BreakEven = EBreakEven.Off;") && dv23.Contains("GxConfig.TrailMode = ETrailMode.None;") && dv23.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && dv23.Contains("GxConfig.FlatByHHMM = -1;")
			&& dv23.Contains("GxConfig.TimeStopMinutes = 0;") && dv23.Contains("GxConfig.MaxHoldDays = 0;") && dv23.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && dv23.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"DV_23 GX: SingleTarget, FinalTargetUnit Points = |target - planned entry|, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStopMinutes / MaxHoldDays 0 (N6), Data1 bar minutes");
		Check(Regex.IsMatch(dv23, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !dv23.Contains("GxMinutesToNews = double.NaN") && dv23.Contains("if (NewsExitMinutes <= 0) return double.NaN;"), "DV_23 sets GxMinutesToNews = minutesToNews() before exitBar (R2)");
		Check(dv23.Contains("return IsRollWindow(day) || rollOn(1);") && !dv23.Contains("portfolioArm(") && !Regex.IsMatch(dv23, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"), "DV_23 roll gate IsRollWindow(day) || rollOn(1); no portfolioArm, no position-size cap");
		Check(dv23.Contains("public static bool IsDecisionBar(TimeSpan closeEt, int decisionHhmm) { return closeEt > Hhmm(decisionHhmm) && closeEt <= RthEnd && FiveMinuteClose(closeEt); }")
			&& dv23.Contains("return inclusive ? high >= ibHigh : high > ibHigh;") && dv23.Contains("if (side == 0) return \"at-mid\";") && dv23.Contains("m_st.Decide(side);"),
			"DV_23 decides on the first 5-minute close strictly after DecisionHHMM, inclusive touch, at-mid no trade, one decision per session (locked items 1-4, 8)");
		int dv23If = dv23.IndexOf("#if !DV23_OFFMC", StringComparison.Ordinal), dv23RulesAt = dv23.IndexOf("internal static class _Dv23Rules", StringComparison.Ordinal), dv23DayAt = dv23.IndexOf("internal sealed class _Dv23Day", StringComparison.Ordinal), dv23ClassAt = dv23.IndexOf("public class _DV_23_InitialBalanceDraw", StringComparison.Ordinal);
		Check(dv23If > 0 && dv23RulesAt > 0 && dv23RulesAt < dv23If && dv23DayAt > 0 && dv23DayAt < dv23If && dv23ClassAt > dv23If && dv23.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "DV_23 the internal _Dv23Rules / _Dv23Day sit outside #if !DV23_OFFMC and the strategy class inside it (tests/Dv23Tests)");
		Check(Regex.IsMatch(dv23, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(dv23, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(dv23, @"\$"""), "DV_23 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		// AV-11 full-spec rebuild (spec 16 Rev 1.2, Batch 5 PR 2 of 3): rebuilt in place (file and class kept), typed nested ESide / EAv11Stop (no ETradeSide Side) and
		// Long / Short pairs, PortfolioFamily = AV, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), AV11LE / AV11SE stop entries through
		// entryOpen() (no Cfg / sandboxBook / RestingEntry), GX exits only (AV11LS / LT / LX; no host exit orders) with SingleTarget in Points, the failed-break exit
		// through GxInvalidate set before exitBar, FlatByHHMM -1, the event calendar on in Create, the pending-stop lifecycle, the blocked-side break ignored,
		// the roll gate, GxMinutesToNews = minutesToNews() before exitBar, _Av11Rules / _Av11Avwap / _Av11Setup outside #if !AV11_OFFMC.
		string av11raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_AV_11_", StringComparison.Ordinal)));
		string av11 = Regex.Replace(av11raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(av11, @"public class _AV_11_BreakAvwapPullback : _VolumeProfileFuturesBase\b") && av11.Contains("public _AV_11_BreakAvwapPullback(object _ctx) : base(_ctx)") && av11.Contains("[IOGMode(IOGMode.Disabled)]"),
			"AV_11 rebuilt in place: class _AV_11_BreakAvwapPullback on _VolumeProfileFuturesBase, IOG disabled (spec 16 section 14 item 8)");
		Check(av11.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "AV_11 sets PortfolioFamily = AV (m-port pm.family)");
		Check(av11.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(av11, @"\boptionalCostFloor\(").Count == 1 && !av11.Contains("requireCostFloor(")
			&& av11.Contains("m_floorResolved = false;") && Regex.IsMatch(av11, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "AV_11 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(av11, @"\[Input\]\s*public\s+ESide\s+Side\b") && av11.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(av11, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !av11.Contains("sideAllows(")
			&& Regex.IsMatch(av11, @"\[Input\]\s*public\s+EAv11Stop\s+StopMode\b") && av11.Contains("public enum EAv11Stop { AvwapSigma, VahMinusW }"),
			"AV_11 uses the nested ESide and EAv11Stop inputs (no [Input] ETradeSide Side, no sideAllows; spec 16 Rev 1.1 B1)");
		Check(av11.Contains("Side != ESide.ShortOnly, Side != ESide.LongOnly") && av11.Contains("if (side > 0 ? !allowLong : !allowShort) return EAv11Step.BlockedSide;") && av11.Contains("private bool sideOff(int side) { return Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0; }")
			&& av11.Contains("logSkip(\"side-off\""), "AV_11 ignores a break on a blocked side (no anchor, the day not used) and keeps a side-off guard at the arm (spec 16 section 4 steps 2 and 8)");
		Check(av11.Contains("Side = ESide.Both; StopMode = EAv11Stop.AvwapSigma; CompositeSessions = 3; BalanceOverlap = 0.6;") && av11.Contains("EntryValidUntilHHMM = 1430; WindowStartHHMM = 945; WindowEndHHMM = 1430;") && av11.Contains("NewsExitMinutes = 0;") && av11.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"AV_11 typed inputs with the locked defaults: Both, AvwapSigma, 3 sessions, overlap 0.6, window 09:45-14:30, valid until 14:30");
		foreach (string pair in new[] { "MinVScore", "AcceptCloses", "DeltaMinTicks", "DeltaAtr", "ZoneSigma", "StopSigma", "StopVahFrac", "TargetW" })
			Check(Regex.IsMatch(av11, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(av11, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(av11, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "AV_11 " + pair + " is a Long / Short input pair with equal defaults (spec 16 section 8.2)");
		Check(!av11.Contains("Cfg.") && !av11.Contains("class Cfg") && !av11.Contains("sandboxBook(") && !av11.Contains("RestingEntry") && !av11.Contains("m_resting") && !Regex.IsMatch(av11, @"\bFlatBy\s*=") && !av11.Contains("sendExits") && !av11.Contains("mustFlatten()"),
			"AV_11 drops the port's Cfg, sandboxBook / RestingEntry, local FlatBy, sendExits and mustFlatten (GX owns the exits)");
		Check(av11.Contains("\"AV11LE\", EOrderAction.Buy") && av11.Contains("\"AV11SE\", EOrderAction.SellShort") && Regex.Matches(av11, @"OrderCreator\.").Count == 2 && Regex.Matches(av11, @"OrderCreator\.Stop\(").Count == 2 && Regex.Matches(av11, @"Contracts\.UserSpecified").Count == 2
			&& av11.Contains("GxOrderPrefix = \"AV11\"; createGxOrders();") && !Regex.IsMatch(av11, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(av11, @"""AV11(LX|SX|LS|SS|LT|ST)""")
			&& av11.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && av11.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);") && av11.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"),
			"AV_11 orders: AV11LE / AV11SE stop entries (UserSpecified) through entryOpen(); exits are GX's (AV11LS / AV11LT / AV11LX), the host creates no exit order");
		Check(av11.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && av11.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && av11.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && av11.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& av11.Contains("GxConfig.BreakEven = EBreakEven.Off;") && av11.Contains("GxConfig.TrailMode = ETrailMode.None;") && av11.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && av11.Contains("GxConfig.FlatByHHMM = -1;")
			&& av11.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && av11.Contains("GxConfig.MaxHoldDays = 0;") && av11.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && av11.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"AV_11 GX: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - planned entry|, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStop / MaxHoldDays 0, Data1 bar minutes");
		string av11calc = Regex.Match(av11, @"protected override void CalcBar\(\)[\s\S]*?private void newDay\(").Value;
		int av11Fresh = av11calc.IndexOf("bool fresh = ", StringComparison.Ordinal), av11Five = av11calc.IndexOf("if (fresh) fiveMinuteBar(pos);", StringComparison.Ordinal), av11Exit = av11calc.IndexOf("exitBar();", StringComparison.Ordinal),
			av11Fill = av11calc.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal), av11Pend = av11calc.IndexOf("pendingBar(day, fresh);", StringComparison.Ordinal);
		Check(av11Fresh > 0 && av11Five > av11Fresh && av11Exit > av11Five && av11Fill > av11Exit && av11Pend > av11Fill && Regex.Matches(av11calc, @"newSignalBar\(\)").Count == 1,
			"AV_11 intra-bar order: the closed 5-minute bar is detected once, read (GxInvalidate) before exitBar, then the fill check and the pending / entry logic reuse the same flag (spec 16 section 4)");
		Check(av11.Contains("GxInvalidate = true;") && av11.Contains("else if (GxInvalidate) GxInvalidate = false;") && av11.Contains("_Av11Rules.Failed(m_side, m_c5, m_vah, m_val, m_side > 0 ? m_dL : m_dS)") && av11.Contains("return gxReason == \"INVALIDATE\" ? \"FAILED-BREAK\" : gxReason;"),
			"AV_11 failed-break exit after the fill through GxInvalidate (cleared when flat), the INVALIDATE close labelled FAILED-BREAK");
		Check(av11.Contains("if (q != m_restQty || !GxArmed)") && av11.Contains("if (GxArmed) exitDisarm();") && av11.Contains("cancelPending(\"setup-failed\"") && av11.Contains("cancelPending(\"expired\"") && av11.Contains("_Av11Rules.Expired(m_et5, EntryValidUntilHHMM)"),
			"AV_11 pending stop: exitPlan again when q != m_restQty || !GxArmed (R1), cancelled on setup-failed, expiry after EntryValidUntilHHMM or a gate (exitDisarm)");
		Check(Regex.IsMatch(av11, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !av11.Contains("GxMinutesToNews = double.NaN") && av11.Contains("if (NewsExitMinutes <= 0) return double.NaN;")
			&& av11.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "AV_11 sets GxMinutesToNews = minutesToNews() before exitBar and tests the NewsExitMinutes window with newsWindow() (PS-25:1069-1074)");
		Check(av11.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"AV_11 enables the event calendar in Create (tier-1 -2/+10, no flatten; spec 16 Rev 1.1 I1)");
		Check(av11.Contains("comp = Composite(1, CompositeSessions);") && av11.Contains("IsBalanced(1, CompositeSessions, BalanceOverlap)") && av11.Contains("ValueMigrationScore(1, CompositeSessions, 0.10, 20, false)") && av11.Contains("comp.crossesRoll")
			&& av11.Contains("PriceActionConfig.dataStream = 2;") && av11.Contains("HtfStreams = new[] { 2 };") && av11.Contains("_Av11Rules.Weight(volume)"),
			"AV_11 context from Composite / IsBalanced / ValueMigrationScore with the splice skip, Data2 pivots and closed bars, AVWAP volume max(1, v)");
		Check(av11.Contains("return IsRollWindow(day) || rollOn(1);") && av11.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !av11.Contains("portfolioArm(") && !Regex.IsMatch(av11, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"AV_11 roll gate IsRollWindow(day) || rollOn(1); no portfolioArm, no position-size cap");
		foreach (string key in new[] { "no-composite", "composite-crosses-roll", "not-balanced", "v-score", "setup-failed", "no-target", "expired", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "warmup" })
			Check(av11.Contains("\"" + key + "\""), "AV_11 logs the " + key + " skip key (spec 16 section 9)");
		Check(av11.Contains("ID + \" CFG v(\"") && av11.Contains("floorTicks(\" + m_floorTicks") && av11.Contains("roll(\" + RollDetection") && av11.Contains("stopMode(\" + StopMode") && av11.Contains("side(\" + Side")
			&& av11.Contains("ID + \" CTX day(\"") && av11.Contains("ID + \" ANCHOR side(\"") && av11.Contains("ID + \" ACCEPT side(\"") && av11.Contains("ID + \" TOUCH side(\"") && av11.Contains("ID + \" SIGNAL side(\"") && av11.Contains("ID + \" EXIT side(\"")
			&& av11.Contains("logSignal(ID, side,") && av11.Contains("journalArm(name, entry, widened, m_st.Target, ctx);"), "AV_11 logging: CFG (floorTicks, roll, StopMode, Side), CTX, ANCHOR, ACCEPT, TOUCH, SIGNAL, EXIT, journalArm and logSignal lines");
		int av11If = av11.IndexOf("#if !AV11_OFFMC", StringComparison.Ordinal), av11RulesAt = av11.IndexOf("internal static class _Av11Rules", StringComparison.Ordinal), av11SetupAt = av11.IndexOf("internal sealed class _Av11Setup", StringComparison.Ordinal), av11ClassAt = av11.IndexOf("public class _AV_11_BreakAvwapPullback", StringComparison.Ordinal);
		Check(av11If > 0 && av11RulesAt > 0 && av11RulesAt < av11If && av11SetupAt > 0 && av11SetupAt < av11If && av11ClassAt > av11If && av11.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "AV_11 the internal _Av11Rules / _Av11Setup sit outside #if !AV11_OFFMC and the strategy class inside it (tests/Av11Tests)");
		Check(Regex.IsMatch(av11, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(av11, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(av11, @"\$"""), "AV_11 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(av11raw.Contains("// Rules version: specs/strategies/16-av-11-breakout-bar-avwap-pullback.md Rev 1.2") && !av11raw.Contains("Ported 2026-11-15. The ten sandbox files"), "AV_11 header names spec 16 Rev 1.2 (no stale port lines)");
		// TS-06 full-spec rebuild (spec 17 Rev 1.3, Batch 5 PR 3 of 3): rebuilt in place (file and class kept), typed nested ESide / ETs06Stop (no ETradeSide Side,
		// no Gate / ExitMode) and Long / Short pairs, PortfolioFamily = TS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), TS06LE / TS06SE
		// stop entries through entryOpen() (no hostGate / entryCutoff / sandboxBook / RestingEntry), GX exits only (TS06LS / LT / LX; no host exit orders) with
		// SingleTarget in Points at the frozen ETH VWAP, the 10:15 ET clock exit through GxInvalidate set before exitBar (never FlatByHHMM 1015, TimeStopMinutes 0),
		// the Data2 guard after exitBar, ATR5 = averageTrueRange(BarsOfData(2), 14), the event calendar on in Create, the roll gate, GxMinutesToNews before exitBar,
		// _Ts06Rules / _Ts06EthVwap / _Ts06Day outside #if !TS06_OFFMC.
		string ts06raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_TS_06_", StringComparison.Ordinal)));
		string ts06 = Regex.Replace(ts06raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ts06, @"public class _TS_06_OvernightInventoryCorrection : _VolumeProfileFuturesBase\b") && ts06.Contains("public _TS_06_OvernightInventoryCorrection(object _ctx) : base(_ctx)") && ts06.Contains("[IOGMode(IOGMode.Disabled)]"),
			"TS_06 rebuilt in place: class _TS_06_OvernightInventoryCorrection on _VolumeProfileFuturesBase, IOG disabled (spec 17 section 14 item 8)");
		Check(ts06.Contains("protected override string PortfolioFamily { get { return \"TS\"; } }"), "TS_06 sets PortfolioFamily = TS (m-port pm.family)");
		Check(ts06.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ts06, @"\boptionalCostFloor\(").Count == 1 && !ts06.Contains("requireCostFloor(")
			&& ts06.Contains("m_floorResolved = false;") && Regex.IsMatch(ts06, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "TS_06 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ts06, @"\[Input\]\s*public\s+ESide\s+Side\b") && ts06.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ts06, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !ts06.Contains("sideAllows(")
			&& Regex.IsMatch(ts06, @"\[Input\]\s*public\s+ETs06Stop\s+StopMode\b") && ts06.Contains("public enum ETs06Stop { OvernightExtreme, Atr5 }"),
			"TS_06 uses the nested ESide and ETs06Stop inputs (no [Input] ETradeSide Side, no sideAllows; spec 17 section 8.1)");
		Check(ts06.Contains("Side = ESide.Both; StopMode = ETs06Stop.OvernightExtreme;") && ts06.Contains("InventoryAtrLong = 0.3; InventoryAtrShort = 0.3;") && ts06.Contains("StopAtrLong = 0.5; StopAtrShort = 0.5;")
			&& ts06.Contains("EntryStartHHMM = 935; EntryEndHHMM = 945; TimeStopHHMM = 1015;") && ts06.Contains("NewsExitMinutes = 0;") && ts06.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"TS_06 typed inputs with the locked defaults: Both, OvernightExtreme, inventory 0.3 x ATR20d, stop 0.5 x ATR5, window 09:35-09:45, time stop 10:15, news off, cut-off 25");
		foreach (string pair in new[] { "InventoryAtr", "StopAtr" })
			Check(Regex.IsMatch(ts06, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(ts06, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "TS_06 " + pair + " is a Long / Short input pair (spec 17 section 8.2)");
		Check(!Regex.IsMatch(ts06, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b") && !ts06.Contains("Cfg.") && !ts06.Contains("m_timeStop"),
			"TS_06 drops the port's Gate, ExitMode, hostGate / entryCutoff, sandboxBook / RestingEntry and the 40-minute time stop");
		Check(ts06.Contains("\"TS06LE\", EOrderAction.Buy") && ts06.Contains("\"TS06SE\", EOrderAction.SellShort") && Regex.Matches(ts06, @"OrderCreator\.").Count == 2 && ts06.Contains("GxOrderPrefix = \"TS06\"; createGxOrders();")
			&& !Regex.IsMatch(ts06, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ts06, @"""TS06(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""") && ts06.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ts06.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& ts06.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "TS_06 orders: TS06LE / TS06SE stops through entryOpen(); exits are GX's (TS06LS / TS06LT / TS06LX), the host creates no exit order");
		Check(ts06.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ts06.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ts06.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ts06.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& ts06.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ts06.Contains("GxConfig.TrailMode = ETrailMode.None;") && ts06.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ts06.Contains("GxConfig.FlatByHHMM = -1;") && !ts06.Contains("FlatByHHMM = 1015")
			&& ts06.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && ts06.Contains("GxConfig.MaxHoldDays = 0;") && ts06.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ts06.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"TS_06 GX: EntryProvided, SingleTarget, FinalTargetUnit Points = |V - planned entry|, no BE / trail, FlatByHHMM -1 (never 1015), TimeStopBars / TimeStopMinutes / MaxHoldDays 0, Data1 bar minutes");
		string ts06calc = MethodBody(ts06, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
		int ts06Inv = ts06calc.IndexOf("GxInvalidate = true;", StringComparison.Ordinal), ts06News = ts06calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), ts06Exit = ts06calc.IndexOf("exitBar();", StringComparison.Ordinal),
			ts06D2 = ts06calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ts06Fill = ts06calc.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal), ts06Pend = ts06calc.IndexOf("pendingBar(day, closeEt);", StringComparison.Ordinal);
		Check(ts06Inv > 0 && ts06calc.Contains("_Ts06Rules.TimeStopDue(closeEt, TimeStopHHMM)") && ts06News > ts06Inv && ts06Exit > ts06News && ts06calc.Contains("else if (GxInvalidate) GxInvalidate = false;")
			&& ts06.Contains("return gxReason == \"INVALIDATE\" && TimeStopDue(closeEt, timeStopHhmm) ? \"TIME\" : gxReason;"),
			"TS_06 10:15 ET clock exit: GxInvalidate set before GxMinutesToNews / exitBar on the same Data1 bar, cleared whenever flat, INVALIDATE at or after TimeStopHHMM logged TIME (spec 17 Rev 1.1 I6)");
		Check(ts06D2 > ts06Exit && ts06Fill > ts06Exit && ts06Pend > ts06D2 && Regex.Matches(ts06calc, @"logMissingData\(").Count == 1,
			"TS_06 the Data2 guard sits after exitBar in the entry path (spec 17 Rev 1.2 R2), after the armed && !GxArmed fill check");
		Check(ts06.Contains("if (i == 0) return averageTrueRange(BarsOfData(2), 14);") && !ts06.Contains("averageTrueRange(Bars, 14)"), "TS_06 ATR5 is ATR(14) of the 5-minute Data2 stream (spec 17 Rev 1.1 B5)");
		Check(ts06.Contains("if (q != m_restQty || !GxArmed)") && ts06.Contains("if (GxArmed) exitDisarm();") && ts06.Contains("cancelPending(\"expired\"") && ts06.Contains("_Ts06Rules.Expired(closeEt, EntryEndHHMM)"),
			"TS_06 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on cancel, expired after EntryEndHHMM");
		Check(ts06.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && ts06.Contains("if (EventBlackout) return \"event-blackout\";") && ts06.Contains("if (newsWindow()) return \"news\";")
			&& ts06.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"TS_06 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create (I1), the NewsExitMinutes window");
		Check(ts06.Contains("NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;") && ts06.Contains("DailyConfig.atrLength = 20;") && ts06.Contains("Session.ethHigh") && ts06.Contains("Session.ethLow") && ts06.Contains("Session.rthOpen")
			&& ts06.Contains("prior.crossesRoll || profileCrossesRoll(prior)"), "TS_06 M-DAILY ATR20d, Session.ethHigh / ethLow / rthOpen, prior profile splice test through profileCrossesRoll (PriorRthProfile does not stamp crossesRoll)");
		Check(ts06.Contains("return !rthValueBar && (!sameCalendarDay || closeEt <= rthStart);"), "TS_06 the ETH VWAP includes the 09:30 bar (<= the RTH open, as Session.ethHigh / ethLow; spec 17 Rev 1.1 I7)");
		int ts06If = ts06.IndexOf("#if !TS06_OFFMC", StringComparison.Ordinal), ts06RulesAt = ts06.IndexOf("internal static class _Ts06Rules", StringComparison.Ordinal), ts06VwapAt = ts06.IndexOf("internal sealed class _Ts06EthVwap", StringComparison.Ordinal),
			ts06DayAt = ts06.IndexOf("internal sealed class _Ts06Day", StringComparison.Ordinal), ts06ClassAt = ts06.IndexOf("public class _TS_06_OvernightInventoryCorrection", StringComparison.Ordinal);
		Check(ts06If > 0 && ts06RulesAt > 0 && ts06RulesAt < ts06If && ts06VwapAt > 0 && ts06VwapAt < ts06If && ts06DayAt > 0 && ts06DayAt < ts06If && ts06ClassAt > ts06If && ts06.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"TS_06 the internal _Ts06Rules / _Ts06EthVwap / _Ts06Day sit outside #if !TS06_OFFMC and the strategy class inside it (tests/Ts06Tests)");
		Check(Regex.IsMatch(ts06, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ts06, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ts06, @"\$"""), "TS_06 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		foreach (string inp in new[] { "Side", "StopMode", "InventoryAtrLong", "InventoryAtrShort", "StopAtrLong", "StopAtrShort", "EntryStartHHMM", "EntryEndHHMM", "TimeStopHHMM", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ts06raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ts06raw.Substring(hi, Math.Min(1600, ts06raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"TS_06 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// A2-45 full-spec rebuild (spec 24 Rev 1.2, Batch 8 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide / EA245VwapAnchor and Long / Short pairs,
		// PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), A245LE / A245SE market entries through entryOpen() (no Gate /
		// hostGate / entryCutoff / sandboxBook / RestingEntry / Data1 ring), GX exits only (A245LS / LT1 / LT / LX; no host exit orders) with ScaleOutThenRunner in Points,
		// BreakEven AfterT1, Data2 = 15-minute through HtfClosedBar (no averageTrueRange), the Data2 guard after exitBar and before the first HtfClosedBar(2, the RTH test
		// through IsRthValueBarEt (never IsRth()), Vwap1Type only inside the ChartSession test in StartCalc, the event calendar on in Create, profileCrossesRoll(e) for the
		// roll exclusion (never e.crossesRoll on a migrationProfiles profile), the roll gate, _A245Rules outside #if !A245_OFFMC.
		string a245raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_45_", StringComparison.Ordinal)));
		string a245 = Regex.Replace(a245raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(a245, @"public class _A2_45_SinglePrintShelf : _VolumeProfileFuturesBase\b") && a245.Contains("public _A2_45_SinglePrintShelf(object _ctx) : base(_ctx)") && a245.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_45 rebuilt in place: class _A2_45_SinglePrintShelf on _VolumeProfileFuturesBase, IOG disabled (spec 24 section 14 item 9)");
		Check(a245.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "A2_45 sets PortfolioFamily = PS (spec 24 section 14 item 8)");
		Check(a245.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a245, @"\boptionalCostFloor\(").Count == 1 && !a245.Contains("requireCostFloor(")
			&& a245.Contains("m_floorResolved = false;") && Regex.IsMatch(a245, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_45 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(a245.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && a245.Contains("public enum EA245VwapAnchor { RthLocal, ChartSession }") && Regex.IsMatch(a245, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(a245, @"\[Input\]\s*public\s+EA245VwapAnchor\s+VwapAnchor\b")
			&& a245.Contains("Side = ESide.Both; VwapAnchor = EA245VwapAnchor.RthLocal;") && a245.Contains("ShelfAgeSessions = 5;") && a245.Contains("T1ScalePct = 0.60;") && a245.Contains("HvnBlockCount = 2;") && a245.Contains("DecisionStartHHMM = 1000; DecisionEndHHMM = 1430;"),
			"A2_45 typed nested inputs with the locked defaults: Both, RthLocal, 5 sessions, T1 0.60, 2 HVNs, decisions 10:00-14:30 ET");
		foreach (string pair in new[] { "ShelfMinRows", "MinDistAtr", "MaxDistAtr", "StopAtr", "StopBufferTicks", "TargetOffsetTicks", "MinT1R" })
			Check(Regex.IsMatch(a245, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(a245, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(a245, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "A2_45 " + pair + " is a Long / Short input pair with equal defaults (spec 24 section 8.2)");
		Check(!Regex.IsMatch(a245, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\blbBar\(|\brequireRing\(|\brollSkip\(") && !a245.Contains("Cfg."),
			"A2_45 drops the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip and the Data1 ring");
		Check(a245.Contains("\"A245LE\", EOrderAction.Buy") && a245.Contains("\"A245SE\", EOrderAction.SellShort") && Regex.Matches(a245, @"OrderCreator\.").Count == 2 && a245.Contains("GxOrderPrefix = \"A245\"; createGxOrders();")
			&& !Regex.IsMatch(a245, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(a245, @"""A245(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""") && a245.Contains("(entryOpen() ? m_le : null)?.Send(q);") && a245.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& a245.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "A2_45 orders: A245LE / A245SE market through entryOpen(); exits are GX's (A245LS / A245LT1 / A245LT / A245LX), the host creates no exit order");
		string a245gx = MethodBody(a245, @"void\s+configureGx\s*\([^)]*\)");
		foreach (string g in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;", "GxConfig.T1Unit = ETriggerUnit.Points;", "GxConfig.T1ScalePct = T1ScalePct;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;",
			"GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.BreakEven = EBreakEven.AfterT1;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;",
			"GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(a245gx.Contains(g), "A2_45 GX (spec 24 section 5): " + g);
		Check(a245.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && a245.Contains("double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);"), "A2_45 GX: Data1 bar minutes; exitPlan on the signal bar with the decision close as the planned entry");
		string a245calc = MethodBody(a245, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
		int a245News = a245calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), a245Exit = a245calc.IndexOf("exitBar();", StringComparison.Ordinal), a245D2 = a245calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal),
			a245New = a245calc.IndexOf("bool fresh = newSignalBar();", StringComparison.Ordinal), a245Dec = a245calc.IndexOf("decide(day);", StringComparison.Ordinal), a245Acc = a245calc.IndexOf("accumulate();", StringComparison.Ordinal);
		Check(a245Acc > 0 && a245News > a245Acc && a245Exit > a245News && a245D2 > a245Exit && a245New > a245D2 && a245Dec > a245New && !a245calc.Contains("HtfClosedBar(") && Regex.IsMatch(a245calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);"),
			"A2_45 intra-bar order (spec 24 section 4): accumulate, GxMinutesToNews / exitBar, the Data2 guard, the new 15-minute bar flag, then the decision");
		int a245FirstHtf = a245.IndexOf("HtfClosedBar(2,", StringComparison.Ordinal), a245NewSig = a245.IndexOf("private bool newSignalBar()", StringComparison.Ordinal);
		Check(a245FirstHtf > a245NewSig && a245NewSig > 0 && a245.Contains("HtfClosedBar(2, 0, out t0,") && a245.Contains("HtfClosedBar(2, 1, out t1,") && !a245.Contains("averageTrueRange(") && a245.Contains("_A245Rules.Atr15(m_bars.Items)") && a245.Contains("_A245Rules.Atr30(m_bars.Items)"),
			"A2_45 Data2 = 15-minute read only through HtfClosedBar(2, ...) in newSignalBar (after the guard); ATR15 / ATR30 from those closed bars, no averageTrueRange");
		Check(!Regex.IsMatch(a245, @"\bIsRth\(\)") && a245.Contains("if (IsRthValueBarEt(etClose)) m_vwap.Add(") && a245.Contains("if (!IsRthValueBarEt(et15) || !_A245Rules.InDecisionWindow(et15.TimeOfDay, DecisionStartHHMM, DecisionEndHHMM)) return;"),
			"A2_45 RTH bars by ET close time through IsRthValueBarEt, never IsRth() (spec 24 section 2)");
		string a245start = MethodBody(a245, @"protected\s+override\s+void\s+StartCalc\s*\(\s*\)"), a245create = MethodBody(a245, @"protected\s+override\s+void\s+Create\s*\(\s*\)");
		int a245Vw = a245start.IndexOf("if (VwapAnchor == EA245VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }", StringComparison.Ordinal), a245Base = a245start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(a245Vw > 0 && a245Base > a245Vw && Regex.Matches(a245, @"\bVwap1Type\s*=").Count == 1 && !a245create.Contains("Vwap1Type"), "A2_45 Vwap1Type / Vwap1DataStream set only inside the ChartSession test in StartCalc, before base.StartCalc (spec 24 section 3)");
		Check(a245create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& a245.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && a245.Contains("if (EventBlackout) return \"event-blackout\";") && a245.Contains("if (newsWindow()) return \"news\";"),
			"A2_45 event calendar on in Create (PS-24:650), the roll gate IsRollWindow(day) || rollOn(1), EventBlackout and newsWindow() gates");
		Check(a245.Contains("CrossesRoll = profileCrossesRoll(e)") && !Regex.IsMatch(a245, @"\be\.crossesRoll\b|prior\.crossesRoll") && a245.Contains("migrationProfiles(1, _A245Rules.MaxSessions)") && a245.Contains("SinglePrints(e, minRows)") && a245.Contains("comp.crossesRoll"),
			"A2_45 roll exclusion through profileCrossesRoll(e) on each shelf's profile (spec 24 B1), never e.crossesRoll; the HVN composite's own crossesRoll");
		Check(a245.Contains("throw new ArgumentException(\"_A2_45_SinglePrintShelf: \" + window);") && Regex.IsMatch(a245start, @"sizerNeeds\([^;]*\);\s*string window = _A245Rules\.DecisionWindowProblem\(DecisionStartHHMM, DecisionEndHHMM\);"),
			"A2_45 StartCalc throws ArgumentException for an invalid DecisionStartHHMM / DecisionEndHHMM (spec 24 section 8.1), after sizerNeeds");
		Check(a245.Contains("m_used.Use(shelf);") && a245.IndexOf("m_used.Use(shelf);", StringComparison.Ordinal) > a245.IndexOf("(entryOpen() ? m_se : null)?.Send(q);", StringComparison.Ordinal) && a245.Contains("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm();"),
			"A2_45 a shelf is used only after its entry is sent (spec 24 section 14 item 6); an unfilled market entry drops a flat GX arm");
		int a245If = a245.IndexOf("#if !A245_OFFMC", StringComparison.Ordinal), a245RulesAt = a245.IndexOf("internal static class _A245Rules", StringComparison.Ordinal), a245ClassAt = a245.IndexOf("public class _A2_45_SinglePrintShelf", StringComparison.Ordinal);
		Check(a245If > 0 && a245RulesAt > 0 && a245RulesAt < a245If && a245ClassAt > a245If && a245.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "A2_45 the internal _A245Rules sits outside #if !A245_OFFMC and the strategy class inside it (tests/A245Tests)");
		Check(Regex.IsMatch(a245, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a245, @"TimeSpan[^;]*\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(a245, @"\$"""), "A2_45 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		foreach (string key in new[] { "warmup", "no-shelf", "inside-shelf", "migration-against", "hvn-between", "no-trigger", "t1-under-r", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "entry-cutoff" })
			Check(a245.Contains("\"" + key + "\""), "A2_45 logs the spec 24 section 9 skip key " + key);
		// PS-06 full-spec rebuild (spec 18 Rev 1.2, Batch 6 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide / EPs06Exit (no ETradeSide Side,
		// no Gate / EGxPreset ExitMode) and Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS06LE /
		// PS06SE stop entries through entryOpen() (no hostGate / entryCutoff / sandboxBook / RestingEntry / Data1 ring), GX exits only (PS06LS / LT / LX; no host exit
		// orders) with SingleTarget in Points (GapTarget) or the EX-05 BarExtreme trail, Data2 = 5-minute (PRICEACTION dataStream 2, HtfClosedBar), M-DAILY on Data3
		// (NeedsDaily / DailyConfig.dataStream = 3 in Create and re-applied before base.StartCalc, B2 / R2), the day open gated on Session.rthOpen > 0 (B1), the 5-minute
		// touchBarEnd ceiling (R1), trigger-passed (I3), the Data2 guard after exitBar, the event calendar on in Create, the roll gate, _Ps06Rules / _Ps06Day outside #if !PS06_OFFMC.
		string ps06raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_06_", StringComparison.Ordinal)));
		string ps06 = Regex.Replace(ps06raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps06, @"public class _PS_06_DefeatedAdjustmentContinuation : _VolumeProfileFuturesBase\b") && ps06.Contains("public _PS_06_DefeatedAdjustmentContinuation(object _ctx) : base(_ctx)") && ps06.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_06 rebuilt in place: class _PS_06_DefeatedAdjustmentContinuation on _VolumeProfileFuturesBase, IOG disabled (spec 18 section 14 item 8)");
		Check(ps06.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_06 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps06.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps06, @"\boptionalCostFloor\(").Count == 1 && !ps06.Contains("requireCostFloor(")
			&& ps06.Contains("m_floorResolved = false;") && Regex.IsMatch(ps06, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_06 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps06, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps06.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps06, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !ps06.Contains("sideAllows(")
			&& Regex.IsMatch(ps06, @"\[Input\]\s*public\s+EPs06Exit\s+ExitMode\b") && ps06.Contains("public enum EPs06Exit { GapTarget, Trail }"),
			"PS_06 uses the nested ESide and EPs06Exit inputs (no [Input] ETradeSide Side, no sideAllows; spec 18 section 8.1)");
		Check(ps06.Contains("Side = ESide.Both; ExitMode = EPs06Exit.GapTarget;") && ps06.Contains("RetracePctLong = 0.5; RetracePctShort = 0.5;") && ps06.Contains("GapMinAtrLong = 0.25; GapMinAtrShort = 0.25;") && ps06.Contains("GapMaxAtrLong = 1.5; GapMaxAtrShort = 1.5;")
			&& ps06.Contains("TargetGapLong = 1.0; TargetGapShort = 1.0;") && ps06.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && ps06.Contains("SignalEndHHMM = 1030;") && ps06.Contains("NewsExitMinutes = 0;") && ps06.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_06 typed inputs with the locked defaults: Both, GapTarget, retrace 0.5, gap 0.25-1.5 x ATR20d, target 1.0 x gap, valid 2 five-minute bars, signal end 10:30, news off, cut-off 25");
		foreach (string pair in new[] { "RetracePct", "GapMinAtr", "GapMaxAtr", "TargetGap" })
			Check(Regex.IsMatch(ps06, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(ps06, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "PS_06 " + pair + " is a Long / Short input pair (spec 18 section 8.2)");
		Check(Regex.IsMatch(ps06, @"\[Input\]\s*public\s+int\s+EntryValidBarsLong\b") && Regex.IsMatch(ps06, @"\[Input\]\s*public\s+int\s+EntryValidBarsShort\b"), "PS_06 EntryValidBars is a Long / Short input pair (spec 18 section 8.2)");
		Check(!Regex.IsMatch(ps06, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\blbBar\(|\brequireRing\(|\bringAgo\(|\brollSkip\(") && !ps06.Contains("Cfg."),
			"PS_06 drops the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip and the Data1 ring (lbBar / requireRing)");
		Check(ps06.Contains("\"PS06LE\", EOrderAction.Buy") && ps06.Contains("\"PS06SE\", EOrderAction.SellShort") && Regex.Matches(ps06, @"OrderCreator\.").Count == 2 && ps06.Contains("GxOrderPrefix = \"PS06\"; createGxOrders();")
			&& !Regex.IsMatch(ps06, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ps06, @"""PS06(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""") && ps06.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps06.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& ps06.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_06 orders: PS06LE / PS06SE stops through entryOpen(); exits are GX's (PS06LS / PS06LT / PS06LX), the host creates no exit order");
		Check(ps06.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps06.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps06.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps06.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& ps06.Contains("GxConfig.TargetMode = ETargetMode.None;") && ps06.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;") && ps06.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& ps06.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps06.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps06.Contains("GxConfig.FlatByHHMM = -1;") && ps06.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& ps06.Contains("GxConfig.MaxHoldDays = 0;") && ps06.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && ps06.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps06.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"PS_06 GX: EntryProvided, GapTarget SingleTarget in Points = |open + TargetGap x gap - planned entry| or Trail (no target, BarExtreme Immediately), BE off, FlatByHHMM -1, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, Data1 bar minutes");
		Check(ps06.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;") && ps06.Contains("if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }") && ps06.Contains("GxTrailLow = lo; GxTrailHigh = hi;")
			&& ps06.Contains("return PivotMatches(side, isHigh, label) && extremeTime > fillBarTime;"), "PS_06 Trail: EX-05 with the PS-25 wiring (-/+ infinity at exitPlan, NaN reset in position, the raw pivot price after the fill)");
		string ps06calc = MethodBody(ps06, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
		int ps06New5 = ps06calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), ps06News = ps06calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), ps06Exit = ps06calc.IndexOf("exitBar();", StringComparison.Ordinal),
			ps06D2 = ps06calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ps06Fill = ps06calc.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal), ps06Setup = ps06calc.IndexOf("setupBar(day, et, closeEt, new5);", StringComparison.Ordinal);
		Check(ps06New5 > 0 && ps06News > ps06New5 && ps06Exit > ps06News && ps06calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && ps06Fill > ps06Exit && ps06D2 > ps06Fill && ps06Setup > ps06D2 && Regex.Matches(ps06calc, @"logMissingData\(").Count == 1 && !ps06calc.Contains("GxInvalidate = true"),
			"PS_06 intra-bar order (spec 18 section 4): the new 5-minute bar flag, then GxMinutesToNews / exitBar (GxInvalidate only cleared), the fill check, the Data2 guard, then the setup");
		Check(ps06.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && ps06.Contains("private const int SignalDs = 2;") && Regex.Matches(ps06, @"PriceActionConfig\.enabled = true; PriceActionConfig\.dataStream = 2;").Count == 2
			&& ps06raw.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "PS_06 Data2 = 5-minute: closed 5-minute bars through HtfClosedBar and PRICEACTION on Data2 in Create and StartCalc; header section 8 says Data2 = 5-minute, Data3 = 1-day");
		string ps06create = MethodBody(ps06, @"protected\s+override\s+void\s+Create\s*\(\s*\)"), ps06start = MethodBody(ps06, @"protected\s+override\s+void\s+StartCalc\s*\(\s*\)");
		int ps06Ds3 = ps06start.IndexOf("DailyConfig.dataStream = 3;", StringComparison.Ordinal), ps06Needs = ps06start.IndexOf("NeedsDaily = true;", StringComparison.Ordinal), ps06Base = ps06start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(ps06create.Contains("NeedsDaily = true; DailyConfig.dataStream = 3;") && ps06Ds3 > 0 && ps06Needs > 0 && ps06Base > ps06Ds3 && ps06Base > ps06Needs && ps06start.Contains("DailyConfig.atrRestartOnRoll = false;") && ps06start.Contains("DailyConfig.atrLength = 20;"),
			"PS_06 M-DAILY on Data3: NeedsDaily / DailyConfig.dataStream = 3 in Create and re-applied in StartCalc before base.StartCalc (spec 18 B2 / R2), atrLength 20, atrRestartOnRoll false");
		Check(ps06.Contains("return rthValueBar && closeEt > RthOpenEt && rthOpen > 0;") && ps06.Contains("_Ps06Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)") && ps06.Contains("Session.priorRthClose"),
			"PS_06 the day open waits for the first Data1 bar with ET close after 09:30 and Session.rthOpen > 0 (spec 18 B1); the gap is rthOpen - priorRthClose");
		Check(ps06.Contains("return r == 0 ? touchClose : new DateTime(touchClose.Ticks - r + five, touchClose.Kind);") && ps06.Contains("if (!(extremeTime > touchBarEnd)) return \"before-touch-bar\";"), "PS_06 touchBarEnd is the 5-minute ceiling of the touch's Data1 close and the HL extreme must be strictly after it (spec 18 R1 / I1)");
		Check(ps06.Contains("logSkip(\"trigger-passed\"") && ps06.Contains("cancelPending(\"trigger-passed\"") && ps06.Contains("return side > 0 ? close >= trigger : close <= trigger;"), "PS_06 trigger-passed at the first send and on the resend (spec 18 I3)");
		Check(ps06.Contains("return close >= val && close <= vah;") && ps06.Contains("valueReentry(et5)") && ps06.Contains("diag(\"value-reentry\");") && ps06.Contains("diag(\"signal\");") && ps06.Contains("\"no-hl\"") && ps06.Contains("\"no-retrace\""),
			"PS_06 inclusive value re-entry and the per-day PS-06 DIAG outcomes no-retrace / value-reentry / no-hl / signal (spec 18 section 9, I9)");
		Check(ps06.Contains("if (q != m_restQty || !GxArmed)") && ps06.Contains("if (GxArmed) exitDisarm();") && ps06.Contains("cancelPending(\"expired\"") && ps06.Contains("_Ps06Rules.Expired(m_day.BarsSinceSend, valid)"),
			"PS_06 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on cancel, expired after EntryValidBars 5-minute closes from the first send");
		Check(ps06.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && ps06.Contains("if (EventBlackout) return \"event-blackout\";") && ps06.Contains("if (newsWindow()) return \"news\";")
			&& ps06create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"PS_06 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window");
		Check(ps06.Contains("prior.crossesRoll || profileCrossesRoll(prior)") && ps06.Contains("DailyContext.Atr20d"), "PS_06 prior profile splice test through profileCrossesRoll (PriorRthProfile does not stamp crossesRoll), ATR20d from M-DAILY");
		int ps06If = ps06.IndexOf("#if !PS06_OFFMC", StringComparison.Ordinal), ps06RulesAt = ps06.IndexOf("internal static class _Ps06Rules", StringComparison.Ordinal), ps06DayAt = ps06.IndexOf("internal sealed class _Ps06Day", StringComparison.Ordinal),
			ps06ClassAt = ps06.IndexOf("public class _PS_06_DefeatedAdjustmentContinuation", StringComparison.Ordinal);
		Check(ps06If > 0 && ps06RulesAt > 0 && ps06RulesAt < ps06If && ps06DayAt > 0 && ps06DayAt < ps06If && ps06ClassAt > ps06If && ps06.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_06 the internal _Ps06Rules / _Ps06Day sit outside #if !PS06_OFFMC and the strategy class inside it (tests/Ps06Tests)");
		Check(Regex.IsMatch(ps06, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps06, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps06, @"\$"""), "PS_06 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps06raw.Contains("// Rules version: specs/strategies/18-ps-06-defeated-adjustment-continuation.md Rev 1.2") && !ps06raw.Contains("rewritten 2026-11-15"), "PS_06 header names spec 18 Rev 1.2 (no stale port lines)");
		foreach (string inp in new[] { "Side", "ExitMode", "RetracePctLong", "RetracePctShort", "GapMinAtrLong", "GapMinAtrShort", "GapMaxAtrLong", "GapMaxAtrShort", "TargetGapLong", "TargetGapShort", "EntryValidBarsLong", "EntryValidBarsShort", "SignalEndHHMM", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps06raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps06raw.Substring(hi, Math.Min(1600, ps06raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_06 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-09 full-spec rebuild (spec 19 Rev 1.2, Batch 6 PR 2 of 3): rebuilt in place (file and class kept), typed nested ESide / EPs09Pen / EPs09Target (no
		// ETradeSide Side, no Gate / EGxPreset ExitMode) and Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per
		// run), PS09LE / PS09SE stop entries through entryOpen() (no hostGate / entryCutoff / sandboxBook / RestingEntry / nativeAtr), GX exits only (PS09LS / LT / LX;
		// no host exit orders) with SingleTarget in Points, the 13:30 ET clock exit through GxInvalidate before exitBar with TimeStopMinutes = 0 (not the port's 150),
		// FlatByHHMM -1 (never 1330), the closed Data2 30-minute C bar at RthStart + 90 through HtfClosedBar(2, ...), the Data2 guard after exitBar, the event calendar
		// on in Create, the roll gate, the pending-stop lifecycle (12:00 expiry, C-extreme cancel), _Ps09Rules / _Ps09Day outside #if !PS09_OFFMC.
		string ps09raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_09_", StringComparison.Ordinal)));
		string ps09 = Regex.Replace(ps09raw, @"//[^\n]*", "");
		string ps09calc = MethodBody(ps09, @"void\s+CalcBar\s*\(\s*\)"), ps09create = MethodBody(ps09, @"void\s+Create\s*\(\s*\)"), ps09start = MethodBody(ps09, @"void\s+StartCalc\s*\(\s*\)");
		Check(Regex.IsMatch(ps09, @"public class _PS_09_IBCPeriod : _VolumeProfileFuturesBase\b") && ps09.Contains("public _PS_09_IBCPeriod(object _ctx) : base(_ctx)") && ps09.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_09 rebuilt in place: class _PS_09_IBCPeriod on _VolumeProfileFuturesBase, IOG disabled (spec 19 section 14 item 8)");
		Check(ps09.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_09 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps09.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps09, @"\boptionalCostFloor\(").Count == 1 && !ps09.Contains("requireCostFloor(")
			&& ps09.Contains("m_floorResolved = false;") && Regex.IsMatch(ps09, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_09 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps09, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps09.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps09, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !ps09.Contains("sideAllows(")
			&& Regex.IsMatch(ps09, @"\[Input\]\s*public\s+EPs09Pen\s+Penetration\b") && ps09.Contains("public enum EPs09Pen { Delta, IbFraction }")
			&& Regex.IsMatch(ps09, @"\[Input\]\s*public\s+EPs09Target\s+TargetMode\b") && ps09.Contains("public enum EPs09Target { IbMid, OppositeEdge }"),
			"PS_09 uses the nested ESide, EPs09Pen and EPs09Target inputs (no [Input] ETradeSide Side, no sideAllows; spec 19 section 8.1)");
		Check(ps09.Contains("Side = ESide.Both; Penetration = EPs09Pen.Delta; TargetMode = EPs09Target.IbMid;") && ps09.Contains("DeltaTicksLong = 2; DeltaTicksShort = 2;") && ps09.Contains("PenIbLong = 0.25; PenIbShort = 0.25;")
			&& ps09.Contains("EntryEndHHMM = 1200; TimeStopHHMM = 1330;") && ps09.Contains("NewsExitMinutes = 0;") && ps09.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_09 typed inputs with the locked defaults: Both, Delta 2 ticks (IbFraction 0.25), IbMid, entry end 12:00, time stop 13:30, news off, cut-off 25");
		Check(Regex.IsMatch(ps09, @"\[Input\]\s*public\s+int\s+DeltaTicksLong\b") && Regex.IsMatch(ps09, @"\[Input\]\s*public\s+int\s+DeltaTicksShort\b") && Regex.IsMatch(ps09, @"\[Input\]\s*public\s+double\s+PenIbLong\b") && Regex.IsMatch(ps09, @"\[Input\]\s*public\s+double\s+PenIbShort\b"),
			"PS_09 DeltaTicks and PenIb are Long / Short input pairs (spec 19 section 8.2)");
		Check(!Regex.IsMatch(ps09, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bm_restBuy\b|\bnativeAtr\(|\bm_timeStop\b|\bApplyPreset\(") && !ps09.Contains("Cfg."),
			"PS_09 drops the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, nativeAtr and the 150-minute m_timeStop (spec 19 section 12)");
		Check(ps09.Contains("\"PS09LE\", EOrderAction.Buy") && ps09.Contains("\"PS09SE\", EOrderAction.SellShort") && Regex.Matches(ps09, @"OrderCreator\.").Count == 2 && ps09.Contains("GxOrderPrefix = \"PS09\"; createGxOrders();")
			&& !Regex.IsMatch(ps09, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ps09, @"""PS09(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""") && ps09.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps09.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& ps09.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_09 orders: PS09LE / PS09SE stops through entryOpen(); exits are GX's (PS09LS / PS09LT / PS09LX), the host creates no exit order");
		Check(ps09.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps09.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps09.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps09.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& ps09.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps09.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps09.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps09.Contains("GxConfig.FlatByHHMM = -1;") && !ps09.Contains("GxConfig.FlatByHHMM = 1330")
			&& ps09.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && ps09.Contains("GxConfig.MaxHoldDays = 0;") && ps09.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && ps09.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& ps09.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"PS_09 GX: EntryProvided, SingleTarget in Points = |target - planned entry|, BE off, no trail, FlatByHHMM -1 (never 1330), TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, NewsExitMinutes, Data1 bar minutes");
		int ps09Inv = ps09calc.IndexOf("GxInvalidate = true;", StringComparison.Ordinal), ps09Clr = ps09calc.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal), ps09News = ps09calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			ps09Exit = ps09calc.IndexOf("exitBar();", StringComparison.Ordinal), ps09D2 = ps09calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ps09Eval = ps09calc.IndexOf("cBar(day, et, closeEt);", StringComparison.Ordinal);
		Check(ps09Inv > 0 && ps09calc.Contains("_Ps09Rules.TimeStopDue(closeEt, TimeStopHHMM)") && ps09Clr > ps09Inv && ps09News > ps09Clr && ps09Exit > ps09News && ps09D2 > ps09Exit && ps09Eval > ps09D2 && ps09.Contains("return gxReason == \"INVALIDATE\" && TimeStopDue(closeEt, timeStopHhmm) ? \"TIME\" : gxReason;"),
			"PS_09 intra-bar order: GxInvalidate at or after TimeStopHHMM (cleared when flat), GxMinutesToNews, exitBar, then the Data2 guard and the C-bar evaluation; INVALIDATE at the time stop is logged TIME (spec 19 section 4)");
		Check(ps09.Contains("HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);") && ps09.Contains("_Ps09Rules.IsCBar(sessionClock(t), m_rthStart)") && ps09.Contains("public static TimeSpan CBarEnd(TimeSpan rthStart) { return rthStart + CBarOffset; }")
			&& ps09.Contains("CBarOffset = TimeSpan.FromMinutes(90)") && ps09.Contains("logSkip(\"no-c-bar\"") && ps09.Contains("logSkip(\"ib-not-ready\"") && ps09.Contains("!s.ibComplete || !(s.IbRange > 0)"),
			"PS_09 C bar: the closed Data2 bar stamped RthStart + 90 min read through HtfClosedBar(2, ...), once per session; ib-not-ready and no-c-bar skips (spec 19 sections 3, 4)");
		Check(ps09.Contains("Math.Abs(raw - whole) < 1e-9 ? whole : Math.Ceiling(raw);") && ps09.Contains("return Math.Max(1.0, n) * tick;") && ps09.Contains("bool inside = cClose > ibLow && cClose < ibHigh;") && ps09.Contains("if (up && dn) return \"both-sides\";"),
			"PS_09 penetration rounded up to whole ticks (at least 1, I6), close strictly back inside the IB, both-sides skip (spec 19 section 4 steps 3-4)");
		Check(ps09.Contains("if (q != m_restQty || !GxArmed)") && ps09.Contains("if (GxArmed) exitDisarm();") && ps09.Contains("cancelPending(\"expired\"") && ps09.Contains("cancelPending(\"invalidated\"") && ps09.Contains("_Ps09Rules.Expired(closeEt, EntryEndHHMM)")
			&& ps09.Contains("return side > 0 ? close < cLow : close > cHigh;") && ps09calc.Contains("if (m_armed && !GxArmed) {"),
			"PS_09 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on cancel, expired after EntryEndHHMM, invalidated on a Data1 close beyond the C extreme, armed && !GxArmed fill check");
		Check(ps09.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && ps09.Contains("if (EventBlackout) return \"event-blackout\";") && ps09.Contains("if (newsWindow()) return \"news\";")
			&& ps09create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"PS_09 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window");
		Check(ps09start.Substring(ps09start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal)
			&& ps09create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !ps09.Contains("DevelopingSource =") && !ps09.Contains("NeedsDaily =") && !ps09.Contains("PriceActionConfig."),
			"PS_09 StartCalc starts with sizerNeeds; roll Table in Create; no profile, M-DAILY or PRICEACTION engine (spec 19 section 3)");
		int ps09If = ps09.IndexOf("#if !PS09_OFFMC", StringComparison.Ordinal), ps09RulesAt = ps09.IndexOf("internal static class _Ps09Rules", StringComparison.Ordinal), ps09DayAt = ps09.IndexOf("internal sealed class _Ps09Day", StringComparison.Ordinal),
			ps09ClassAt = ps09.IndexOf("public class _PS_09_IBCPeriod", StringComparison.Ordinal);
		Check(ps09If > 0 && ps09RulesAt > 0 && ps09RulesAt < ps09If && ps09DayAt > 0 && ps09DayAt < ps09If && ps09ClassAt > ps09If && ps09.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_09 the internal _Ps09Rules / _Ps09Day sit outside #if !PS09_OFFMC and the strategy class inside it (tests/Ps09Tests)");
		Check(Regex.IsMatch(ps09, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps09, @"\.ToString\(\s*""[hH]{2}:mm""\s*\)") && !Regex.IsMatch(ps09, @"\$"""), "PS_09 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps09raw.Contains("// Rules version: specs/strategies/19-ps-09-ib-c-period-failure.md Rev 1.2") && !ps09raw.Contains("rewritten 2026-11-15") && ps09raw.Contains("// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 1-day (AdvDataStream)."),
			"PS_09 header names spec 19 Rev 1.2 (no stale port lines) and keeps the Data1 / Data2 chart substring with Data3 appended (N7)");
		foreach (string inp in new[] { "Side", "Penetration", "TargetMode", "DeltaTicksLong", "DeltaTicksShort", "PenIbLong", "PenIbShort", "EntryEndHHMM", "TimeStopHHMM", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps09raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps09raw.Substring(hi, Math.Min(1600, ps09raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_09 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-20 full-spec rebuild (spec 20 Rev 1.2, Batch 6 PR 3 of 3): rebuilt in place (file and class kept), typed nested ESide / EPs20Depth / EPs20Exit (no Gate /
		// EGxPreset ExitMode) and Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS20LE / PS20SE
		// stop entries through entryOpen() (no hostGate / entryCutoff / sandboxBook / RestingEntry / Data1 ring / m_chk), GX exits only (PS20LS / LT / LX; no host exit
		// orders) with SingleTarget in Points (ZoneTarget) or the EX-05 BarExtreme trail, RangeProfile(1, m_open, Bars.Time[1]) through the previous bar with
		// RangeProfiles enabled, m_open on the first RTH value bar after 09:30 (B1), the ZoneStartHHMM scan start (B3, default 1000), post-latch pivots only (I1),
		// band edges keep scanning (I4), trigger-passed (I3), Data2 = 5-minute with the guard after exitBar, the event calendar on in Create, the roll gate,
		// _Ps20Rules / _Ps20Day outside #if !PS20_OFFMC.
		string ps20raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_20_", StringComparison.Ordinal)));
		string ps20 = Regex.Replace(ps20raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps20, @"public class _PS_20_SinglePrintInitiative : _VolumeProfileFuturesBase\b") && ps20.Contains("public _PS_20_SinglePrintInitiative(object _ctx) : base(_ctx)") && ps20.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_20 rebuilt in place: class _PS_20_SinglePrintInitiative on _VolumeProfileFuturesBase, IOG disabled (spec 20 section 14 item 8)");
		Check(ps20.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_20 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps20.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps20, @"\boptionalCostFloor\(").Count == 1 && !ps20.Contains("requireCostFloor(")
			&& ps20.Contains("m_floorResolved = false;") && Regex.IsMatch(ps20, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_20 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps20, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps20.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps20, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !ps20.Contains("sideAllows(")
			&& Regex.IsMatch(ps20, @"\[Input\]\s*public\s+EPs20Depth\s+EntryDepth\b") && ps20.Contains("public enum EPs20Depth { UpperHalf, TopOfZone }")
			&& Regex.IsMatch(ps20, @"\[Input\]\s*public\s+EPs20Exit\s+ExitMode\b") && ps20.Contains("public enum EPs20Exit { ZoneTarget, Trail }"),
			"PS_20 uses the nested ESide, EPs20Depth and EPs20Exit inputs (no [Input] ETradeSide Side, no sideAllows; spec 20 section 8.1)");
		Check(ps20.Contains("Side = ESide.Both; EntryDepth = EPs20Depth.UpperHalf; ExitMode = EPs20Exit.ZoneTarget;") && ps20.Contains("ZoneMinTicksLong = 4; ZoneMinTicksShort = 4;") && ps20.Contains("TopTicksLong = 2; TopTicksShort = 2;")
			&& ps20.Contains("TargetZoneLong = 0.5; TargetZoneShort = 0.5;") && ps20.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && ps20.Contains("ZoneStartHHMM = 1000; ZoneEndHHMM = 1200;") && ps20.Contains("NewsExitMinutes = 0;") && ps20.Contains("NoEntryMinutesBeforeFlat = 25;")
			&& Regex.IsMatch(ps20, @"\[Input\]\s*public\s+int\s+ZoneStartHHMM\b") && Regex.IsMatch(ps20, @"\[Input\]\s*public\s+int\s+ZoneEndHHMM\b"),
			"PS_20 typed inputs with the locked defaults: Both, UpperHalf, ZoneTarget, zone 4 ticks, top 2 ticks, target 0.5 x zone height, valid 2 five-minute bars, scan 10:00-12:00 ET (ZoneStartHHMM [Input], B3), news off, cut-off 25");
		foreach (string pair in new[] { "ZoneMinTicks", "TopTicks", "EntryValidBars" })
			Check(Regex.IsMatch(ps20, @"\[Input\]\s*public\s+int\s+" + pair + @"Long\b") && Regex.IsMatch(ps20, @"\[Input\]\s*public\s+int\s+" + pair + @"Short\b"), "PS_20 " + pair + " is a Long / Short input pair (spec 20 section 8.2)");
		Check(Regex.IsMatch(ps20, @"\[Input\]\s*public\s+double\s+TargetZoneLong\b") && Regex.IsMatch(ps20, @"\[Input\]\s*public\s+double\s+TargetZoneShort\b"), "PS_20 TargetZone is a Long / Short input pair (spec 20 section 8.2)");
		Check(!Regex.IsMatch(ps20, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\blbBar\(|\brequireRing\(|\bringAgo\(|\bm_chk\b|\bchkDay\(") && !ps20.Contains("Cfg."),
			"PS_20 drops the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring (lbBar / requireRing) and the m_chk / chkDay counters");
		Check(ps20.Contains("\"PS20LE\", EOrderAction.Buy") && ps20.Contains("\"PS20SE\", EOrderAction.SellShort") && Regex.Matches(ps20, @"OrderCreator\.").Count == 2 && ps20.Contains("GxOrderPrefix = \"PS20\"; createGxOrders();")
			&& !Regex.IsMatch(ps20, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ps20, @"""PS20(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""") && ps20.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps20.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& ps20.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_20 orders: PS20LE / PS20SE stops through entryOpen(); exits are GX's (PS20LS / PS20LT / PS20LX), the host creates no exit order");
		Check(ps20.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps20.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps20.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps20.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& ps20.Contains("GxConfig.TargetMode = ETargetMode.None;") && ps20.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;") && ps20.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& ps20.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps20.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps20.Contains("GxConfig.FlatByHHMM = -1;") && ps20.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& ps20.Contains("GxConfig.MaxHoldDays = 0;") && ps20.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && ps20.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps20.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"PS_20 GX: EntryProvided, ZoneTarget SingleTarget in Points = |rthHigh + TargetZone x zone height - planned entry| or Trail (no target, BarExtreme Immediately), BE off, FlatByHHMM -1, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, Data1 bar minutes");
		Check(ps20.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;") && ps20.Contains("if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }") && ps20.Contains("GxTrailLow = lo; GxTrailHigh = hi;")
			&& ps20.Contains("return PivotMatches(side, isHigh, label) && extremeTime > fillBarTime;"), "PS_20 Trail: EX-05 with the PS-25 wiring (-/+ infinity at exitPlan, NaN reset in position, the raw pivot price after the fill)");
		string ps20calc = MethodBody(ps20, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
		int ps20New5 = ps20calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), ps20News = ps20calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), ps20Exit = ps20calc.IndexOf("exitBar();", StringComparison.Ordinal),
			ps20D2 = ps20calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ps20Fill = ps20calc.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal), ps20Setup = ps20calc.IndexOf("setupBar(day, et, closeEt, new5);", StringComparison.Ordinal);
		Check(ps20New5 > 0 && ps20News > ps20New5 && ps20Exit > ps20News && ps20calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && ps20Fill > ps20Exit && ps20D2 > ps20Fill && ps20Setup > ps20D2 && Regex.Matches(ps20calc, @"logMissingData\(").Count == 1 && !ps20calc.Contains("GxInvalidate = true"),
			"PS_20 intra-bar order (spec 20 section 4): the new 5-minute bar flag, then GxMinutesToNews / exitBar (GxInvalidate only cleared), the fill check, the Data2 guard, then the setup");
		Check(ps20.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && ps20.Contains("private const int SignalDs = 2;") && Regex.Matches(ps20, @"PriceActionConfig\.enabled = true; PriceActionConfig\.dataStream = 2;").Count == 2
			&& ps20raw.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "PS_20 Data2 = 5-minute: closed 5-minute bars through HtfClosedBar and PRICEACTION on Data2 in Create and StartCalc; header section 8 says Data2 = 5-minute, Data3 = 1-day");
		string ps20create = MethodBody(ps20, @"protected\s+override\s+void\s+Create\s*\(\s*\)");
		Check(ps20create.Contains("RangeProfiles.enabled = true;") && ps20.Contains("dev = RangeProfile(1, m_open, Bars.Time[1]);") && ps20.Contains("Bars.Time[1] < m_open) return;") && ps20.Contains("SinglePrints(dev, ZoneMinTicksLong)") && ps20.Contains("SinglePrints(dev, ZoneMinTicksShort)"),
			"PS_20 zone: RangeProfiles enabled in Create, RangeProfile(1, m_open, Bars.Time[1]) through the previous Data1 bar, SinglePrints with the Long / Short zone minimums (spec 20 section 3)");
		Check(ps20.Contains("return rthValueBar && closeEt > RthOpenEt && rthOpen > 0;") && ps20.Contains("_Ps20Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)") && ps20.Contains("m_open = Bars.Time[0]; m_day.Open(m_open);") && !Regex.IsMatch(ps20, @"IsRth\(\)\s*&&\s*m_open"),
			"PS_20 m_open is the first RTH value bar with ET close after 09:30 (the 09:31 bar), never the IsRth() 09:30 bar (spec 20 B1)");
		Check(ps20.Contains("_Ps20Rules.InScanWindow(et5, ZoneStartHHMM, ZoneEndHHMM)") && ps20.Contains("return close5Et >= Hhmm(zoneStartHhmm) && close5Et <= Hhmm(zoneEndHhmm);") && ps20.Contains("zoneStart < MinZoneStart || zoneStart >= zoneEnd") && ps20.Contains("throw new ArgumentException(msg);"),
			"PS_20 the zone scan runs on 5-minute closes from ZoneStartHHMM through ZoneEndHHMM; ZoneStartHHMM is validated in StartCalc (0935 <= value < ZoneEndHHMM, ArgumentException) (spec 20 B3)");
		Check(ps20.Contains("if (!(extremeTime > latchTime)) return EPs20Pivot.PreLatch;") && ps20.Contains("m_day.Latch(side, lo, hi, dev.val, dev.vah, Bars.Time[1], m_t5);") && ps20.Contains("if (k == EPs20Pivot.OutsideBand) m_day.OutsideBand();"),
			"PS_20 the signal and the zone-failure pivot need extremeTime strictly after the latch's 5-minute close (I1); an HL outside the band keeps scanning (I4)");
		Check(ps20.Contains("logSkip(\"trigger-passed\"") && ps20.Contains("cancelPending(\"trigger-passed\"") && ps20.Contains("return side > 0 ? close >= trigger : close <= trigger;"), "PS_20 trigger-passed at the first send and on the resend (spec 20 I3)");
		Check(ps20.Contains("if (q != m_restQty || !GxArmed)") && ps20.Contains("if (GxArmed) exitDisarm();") && ps20.Contains("cancelPending(\"expired\"") && ps20.Contains("_Ps20Rules.Expired(m_day.BarsSinceSend, valid)") && ps20.Contains("zoneFilled("),
			"PS_20 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on cancel and on zone failure, expired after EntryValidBars 5-minute closes from the first send");
		Check(ps20.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && ps20.Contains("if (EventBlackout) return \"event-blackout\";") && ps20.Contains("if (newsWindow()) return \"news\";")
			&& ps20create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"PS_20 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window");
		int ps20If = ps20.IndexOf("#if !PS20_OFFMC", StringComparison.Ordinal), ps20RulesAt = ps20.IndexOf("internal static class _Ps20Rules", StringComparison.Ordinal), ps20DayAt = ps20.IndexOf("internal sealed class _Ps20Day", StringComparison.Ordinal),
			ps20ClassAt = ps20.IndexOf("public class _PS_20_SinglePrintInitiative", StringComparison.Ordinal);
		Check(ps20If > 0 && ps20RulesAt > 0 && ps20RulesAt < ps20If && ps20DayAt > 0 && ps20DayAt < ps20If && ps20ClassAt > ps20If && ps20.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_20 the internal _Ps20Rules / _Ps20Day sit outside #if !PS20_OFFMC and the strategy class inside it (tests/Ps20Tests)");
		Check(Regex.IsMatch(ps20, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps20, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps20, @"\$"""), "PS_20 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps20raw.Contains("// Rules version: specs/strategies/20-ps-20-single-print-pullback-continuation.md Rev 1.2") && !ps20raw.Contains("rewritten 2026-11-15"), "PS_20 header names spec 20 Rev 1.2 (no stale port lines)");
		foreach (string inp in new[] { "Side", "EntryDepth", "ExitMode", "ZoneMinTicksLong", "ZoneMinTicksShort", "TopTicksLong", "TopTicksShort", "TargetZoneLong", "TargetZoneShort", "EntryValidBarsLong", "EntryValidBarsShort", "ZoneStartHHMM", "ZoneEndHHMM", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps20raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps20raw.Substring(hi, Math.Min(1600, ps20raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_20 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// VW-03 full-spec rebuild (spec 21 Rev 1.2, Batch 7 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide / EVw03VwapAnchor / EVw03Exit
		// (no ETradeSide Side, no Gate / EGxPreset ExitMode) and Long / Short pairs, PortfolioFamily = VW, the no-cost-row Warning once (optionalCostFloor(1) resolved
		// once per run, N6), VW03LE / VW03SE market entries through entryOpen() (no hostGate / entryCutoff / sandboxBook / RestingEntry), GX exits only (VW03LS / LT /
		// LX; no host exit orders) with SingleTarget in Points (BandTarget) or the 5-minute close trail through GxInvalidate (Trail, N3), Data2 = 5-minute read through
		// HtfClosedBar(2, ...), the local RTH accumulator on IsRthValueBarEt bars (not IsRth()), ATR5 from closed Data2 bars (no averageTrueRange, B1), the intra-bar
		// order exitBar -> IsExist(2) guard -> new-bar detection -> Trail -> setup (B2), the snapshot at the Data2 close time (I3), Vwap1Type only in the ChartSession
		// branch of StartCalc (I2), no NeedsDaily, the event calendar on in Create, the roll gate, _Vw03Rules / _Vw03Day outside #if !VW03_OFFMC.
		string vw03raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_VW_03_", StringComparison.Ordinal)));
		string vw03 = Regex.Replace(vw03raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(vw03, @"public class _VW_03_BandExpansionContinuation : _VolumeProfileFuturesBase\b") && vw03.Contains("public _VW_03_BandExpansionContinuation(object _ctx) : base(_ctx)") && vw03.Contains("[IOGMode(IOGMode.Disabled)]"),
			"VW_03 rebuilt in place: class _VW_03_BandExpansionContinuation on _VolumeProfileFuturesBase, IOG disabled (spec 21 section 14 item 8)");
		Check(vw03.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "VW_03 sets PortfolioFamily = VW (m-port pm.family)");
		Check(vw03.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(vw03, @"\boptionalCostFloor\(").Count == 1 && !vw03.Contains("requireCostFloor(")
			&& vw03.Contains("m_floorResolved = false;") && Regex.IsMatch(vw03, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "VW_03 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw; N6)");
		Check(Regex.IsMatch(vw03, @"\[Input\]\s*public\s+ESide\s+Side\b") && vw03.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(vw03, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !vw03.Contains("sideAllows(")
			&& Regex.IsMatch(vw03, @"\[Input\]\s*public\s+EVw03VwapAnchor\s+VwapAnchor\b") && vw03.Contains("public enum EVw03VwapAnchor { RthLocal, ChartSession }") && Regex.IsMatch(vw03, @"\[Input\]\s*public\s+EVw03Exit\s+ExitMode\b") && vw03.Contains("public enum EVw03Exit { BandTarget, Trail }"),
			"VW_03 uses the nested ESide, EVw03VwapAnchor and EVw03Exit inputs (no [Input] ETradeSide Side, no sideAllows; spec 21 section 8.1)");
		Check(vw03.Contains("Side = ESide.Both; VwapAnchor = EVw03VwapAnchor.RthLocal; ExitMode = EVw03Exit.BandTarget;") && vw03.Contains("BandSigmaLong = 2.0; BandSigmaShort = 2.0;") && vw03.Contains("SlopeAtrPerBarLong = 0.15; SlopeAtrPerBarShort = 0.15;") && vw03.Contains("SlopeBars = 6;")
			&& vw03.Contains("SigmaExpandPctLong = 0.1; SigmaExpandPctShort = 0.1;") && vw03.Contains("StopSigmaLong = 1.0; StopSigmaShort = 1.0;") && vw03.Contains("TargetSigmaLong = 3.0; TargetSigmaShort = 3.0;") && vw03.Contains("NewsExitMinutes = 0;") && vw03.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"VW_03 typed inputs with the locked defaults: Both, RthLocal, BandTarget, band 2.0 sigma, slope 0.15 x ATR5 per bar over 6 samples, expansion 0.10 (fraction), stop 1.0 sigma, target 3.0 sigma, news off, cut-off 25");
		foreach (string pair in new[] { "BandSigma", "SlopeAtrPerBar", "SigmaExpandPct", "StopSigma", "TargetSigma" })
			Check(Regex.IsMatch(vw03, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(vw03, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "VW_03 " + pair + " is a Long / Short input pair (spec 21 section 8.2)");
		Check(!Regex.IsMatch(vw03, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bObsolete\b|\bESandbox\w*"),
			"VW_03 drops the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff and sandboxBook / RestingEntry (spec 21 section 12)");
		Check(vw03.Contains("\"VW03LE\", EOrderAction.Buy") && vw03.Contains("\"VW03SE\", EOrderAction.SellShort") && Regex.Matches(vw03, @"OrderCreator\.").Count == 2 && Regex.Matches(vw03, @"OrderCreator\.MarketNextBar\(new SOrderParameters\(Contracts\.UserSpecified, ""VW03(LE|SE)""").Count == 2
			&& vw03.Contains("GxOrderPrefix = \"VW03\"; createGxOrders();") && !Regex.IsMatch(vw03, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(vw03, @"""VW03(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""")
			&& vw03.Contains("(entryOpen() ? m_le : null)?.Send(q);") && vw03.Contains("(entryOpen() ? m_se : null)?.Send(q);") && vw03.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"),
			"VW_03 orders: VW03LE / VW03SE market entries (Contracts.UserSpecified, q in Send) through entryOpen(); exits are GX's (VW03LS / VW03LT / VW03LX), the host creates no exit order");
		Check(vw03.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && vw03.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && vw03.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && vw03.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& vw03.Contains("GxConfig.TargetMode = ETargetMode.None;") && vw03.Contains("GxConfig.TrailMode = ETrailMode.None;") && !vw03.Contains("ETrailMode.BarExtreme")
			&& vw03.Contains("GxConfig.BreakEven = EBreakEven.Off;") && vw03.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && vw03.Contains("GxConfig.FlatByHHMM = -1;") && vw03.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& vw03.Contains("GxConfig.MaxHoldDays = 0;") && vw03.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && vw03.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && vw03.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"VW_03 GX: EntryProvided, BandTarget SingleTarget in Points = |VWAP +/- TargetSigma x sigma - planned entry| or Trail (no target, no GX trail), BE off, FlatByHHMM -1, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, NewsExitMinutes, Data1 bar minutes");
		string vw03calc = MethodBody(vw03, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
		int vw03Acc = vw03calc.IndexOf("accumulate(et);", StringComparison.Ordinal), vw03News = vw03calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), vw03Exit = vw03calc.IndexOf("exitBar();", StringComparison.Ordinal),
			vw03D2 = vw03calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), vw03New5 = vw03calc.IndexOf("Vw03Sample s = readData2(day);", StringComparison.Ordinal),
			vw03Trail = vw03calc.IndexOf("trail(s);", StringComparison.Ordinal), vw03Setup = vw03calc.IndexOf("setup(day, closeEt, s);", StringComparison.Ordinal);
		Check(vw03Acc > 0 && vw03News > vw03Acc && vw03Exit > vw03News && vw03calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && vw03D2 > vw03Exit && vw03New5 > vw03D2 && vw03Trail > vw03New5 && vw03Setup > vw03Trail
			&& Regex.Matches(vw03calc, @"logMissingData\(").Count == 1 && !vw03calc.Contains("HtfClosedBar("),
			"VW_03 intra-bar order (spec 21 section 4, B2): the accumulator snapshot, GxMinutesToNews / exitBar (GxInvalidate cleared when flat), the Data2 guard, the new 5-minute bar, the Trail check, then the setup");
		int vw03FirstHtf = vw03.IndexOf("HtfClosedBar(", vw03.IndexOf("public class _VW_03_BandExpansionContinuation", StringComparison.Ordinal), StringComparison.Ordinal);
		Check(vw03.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && vw03.Contains("HtfClosedBar(SignalDs, k, out t, out o, out h, out l, out c, out v);") && vw03.Contains("private const int SignalDs = 2;")
			&& vw03FirstHtf > vw03.IndexOf("private Vw03Sample readData2(DateTime day)", StringComparison.Ordinal) && !vw03.Contains("averageTrueRange(") && vw03.Contains("if (BarsOfData(SignalDs).CurrentBar < n + 2) return double.NaN;")
			&& vw03raw.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "VW_03 Data2 = 5-minute through HtfClosedBar(2, ...): the samples and ATR5 from closed Data2 bars (NaN in warm-up, no averageTrueRange, B1); header section 8 says Data2 = 5-minute, Data3 = 1-day");
		Check(vw03.Contains("if (!IsRthValueBarEt(et)) return;") && vw03.Contains("if (tradingDayKey(t) != day || !IsRthValueBarEt(et5)) return null;") && !Regex.IsMatch(vw03, @"\bIsRth\(\)") && vw03.Contains("double w = Math.Max(1.0, volume);")
			&& vw03.Contains("return Math.Sqrt(Math.Max(0, m_sumP2W / m_sumW - vw * vw));") && vw03.Contains("Vw03Sample s = m_day.AddSample(t, et5.TimeOfDay, c);") && vw03.Contains("if (m_ring[i].Time > closeTime) continue;"),
			"VW_03 the local RTH VWAP / sigma on IsRthValueBarEt bars (never IsRth()), typical price, max(1, volume), engine sigma formula; samples snapshot the accumulator at the Data2 close time (I3)");
		string vw03create = MethodBody(vw03, @"protected\s+override\s+void\s+Create\s*\(\s*\)"), vw03start = MethodBody(vw03, @"protected\s+override\s+void\s+StartCalc\s*\(\s*\)");
		int vw03Vt = vw03start.IndexOf("if (VwapAnchor == EVw03VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }", StringComparison.Ordinal), vw03Base = vw03start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(vw03Vt > 0 && vw03Base > vw03Vt && Regex.Matches(vw03, @"\bVwap1Type\s*=").Count == 1 && !vw03create.Contains("Vwap1Type") && !vw03.Contains("NeedsDaily") && !vw03.Contains("DailyConfig.") && !vw03.Contains("PriceActionConfig.")
			&& vw03start.IndexOf("sizerNeeds(", StringComparison.Ordinal) >= 0 && vw03start.IndexOf("sizerNeeds(", StringComparison.Ordinal) < vw03Vt,
			"VW_03 Vwap1Type / Vwap1DataStream set only in the ChartSession branch of StartCalc before base.StartCalc (I2), never in Create; no NeedsDaily / DailyConfig / PRICEACTION; sizerNeeds first");
		Check(vw03.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && vw03.Contains("if (EventBlackout) return \"event-blackout\";") && vw03.Contains("if (newsWindow()) return \"news\";") && vw03.Contains("if (!entryOpen()) return \"entry-cutoff\";")
			&& vw03create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& vw03create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "VW_03 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window, the entry cut-off; RollDetection Table");
		Check(vw03.Contains("if (ExitMode != EVw03Exit.Trail || m_trailSet) return;") && vw03.Contains("GxInvalidate = true; m_trailSet = true;") && vw03.Contains("\" TRAIL-1S side(\"") && vw03.Contains("if (m_trailSet && r == \"INVALIDATE\") r = \"TRAIL-1S\";")
			&& vw03.Contains("return side > 0 ? s.Close < s.Vwap + k * s.Sigma : s.Close > s.Vwap - k * s.Sigma;"), "VW_03 Trail: a 5-minute close back inside the live VWAP +/- StopSigma x sigma sets GxInvalidate and logs TRAIL-1S (GX logs INVALIDATE, N3)");
		Check(vw03.Contains("int q = proposeSize(side, entry, stop, widened);") && vw03.Contains("double gxStop = exitPlan(side > 0, entry, stop, q, market(stop), name);") && vw03.Contains("logSkip(\"size-0\"") && vw03.Contains("logSkip(\"no-target\"") && vw03.Contains("logSkip(\"stop-beyond-entry\"")
			&& vw03.Contains("logSkip(\"side-off\"") && vw03.Contains("logSkip(\"attempt-used\"") && vw03.Contains("logSkip(f, "), "VW_03 sizes with proposeSize on the signal bar, exitPlan before the Send, and logs the section 9 skip reasons (warmup / no-slope / no-expansion / gates / side-off / stop-beyond-entry / no-target / size-0 / attempt-used)");
		int vw03If = vw03.IndexOf("#if !VW03_OFFMC", StringComparison.Ordinal), vw03RulesAt = vw03.IndexOf("internal static class _Vw03Rules", StringComparison.Ordinal), vw03DayAt = vw03.IndexOf("internal sealed class _Vw03Day", StringComparison.Ordinal),
			vw03ClassAt = vw03.IndexOf("public class _VW_03_BandExpansionContinuation", StringComparison.Ordinal);
		Check(vw03If > 0 && vw03RulesAt > 0 && vw03RulesAt < vw03If && vw03DayAt > 0 && vw03DayAt < vw03If && vw03ClassAt > vw03If && vw03.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"VW_03 the internal _Vw03Rules / _Vw03Day sit outside #if !VW03_OFFMC and the strategy class inside it (tests/Vw03Tests)");
		Check(Regex.IsMatch(vw03, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(vw03, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(vw03, @"\$"""), "VW_03 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(vw03raw.Contains("// Rules version: specs/strategies/21-vw-03-sigma-band-expansion-continuation.md Rev 1.2") && !vw03raw.Contains("rewritten 2026-11-15"), "VW_03 header names spec 21 Rev 1.2 (no stale port lines)");
		foreach (string inp in new[] { "Side", "VwapAnchor", "ExitMode", "BandSigmaLong", "BandSigmaShort", "SlopeAtrPerBarLong", "SlopeAtrPerBarShort", "SlopeBars", "SigmaExpandPctLong", "SigmaExpandPctShort", "StopSigmaLong", "StopSigmaShort", "TargetSigmaLong", "TargetSigmaShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(vw03raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : vw03raw.Substring(hi, Math.Min(1600, vw03raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"VW_03 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// VW-08 new sandbox host (spec 34 Rev 1.3, Batch 11 PR 2 of 3; section 14 item 1: keep the Gate 0 canary and build the standalone host): own-entry, host-managed
		// exits without GX (B2), entryOpen() = !gxPastFlatCutoff(-1) with no NoEntryMinutesBeforeFlat input (B3, VW_08 in ownWindowExempt), _PortSize constructor
		// defaults and SizerBatch1 (B4), proposeSize with the 1-tick sizing-only reference stop (NB1), Verbose DVP journals (O1), roll latch on rollResetOn(1) (O4).
		// Counts: cutOwn +1 (47 -> 48, floor 45 kept); flatBy / gx stay 138 (no ESessionExit.FlatBy literal); gate, resting-book, sandboxBook and d2Hosts unchanged.
		string vw08raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_VW_08_", StringComparison.Ordinal)));
		string vw08 = Regex.Replace(vw08raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(vw08, @"public class _VW_08_VwapCrossCanary : _VolumeProfileFuturesBase\b") && vw08.Contains("public _VW_08_VwapCrossCanary(object _ctx) : base(_ctx)") && vw08.Contains("[IOGMode(IOGMode.Disabled)]")
			&& vw08.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "VW_08 class _VW_08_VwapCrossCanary on _VolumeProfileFuturesBase, IOG disabled, PortfolioFamily VW (spec 34 sections 2 and 6)");
		Check(vw08raw.Contains("// Rules version: specs/strategies/34-vw-08-vwap-cross-holy-grail-canary.md Rev 1.3") && vw08.Contains("private const string RulesVersion = \"spec34-rev1.3\";"), "VW_08 header and CFG name spec 34 Rev 1.3");
		Check(!vw08.Contains("exitBar(") && !vw08.Contains("exitPlan(") && !vw08.Contains("createGxOrders(") && !vw08.Contains("GxInvalidate") && !vw08.Contains("GxConfig.") && !vw08.Contains("ESessionExit.")
			&& !vw08.Contains("sandboxBook(") && !Regex.IsMatch(vw08, @"\bhostGate\b") && !vw08.Contains("entryCutoff(") && !Regex.IsMatch(vw08, @"\[Input\]\s*public\s+ESandboxGate\b") && !vw08.Contains("NoEntryMinutesBeforeFlat"),
			"VW_08 host-managed: no GX (exitBar / exitPlan / createGxOrders / GxInvalidate / GxConfig / ESessionExit), no sandboxBook / hostGate / entryCutoff / Gate, no NoEntryMinutesBeforeFlat (B2, B3)");
		string vw08create = MethodBody(vw08, @"protected\s+override\s+void\s+Create\s*\(\s*\)"), vw08start = MethodBody(vw08, @"protected\s+override\s+void\s+StartCalc\s*\(\s*\)"), vw08calc = MethodBody(vw08, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
		Check(vw08create.Contains("m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08LE\", EOrderAction.Buy));") && vw08create.Contains("m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08SE\", EOrderAction.SellShort));")
			&& vw08create.Contains("m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08LX\", EOrderAction.Sell));") && vw08create.Contains("m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08SX\", EOrderAction.BuyToCover));")
			&& vw08create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "VW_08 orders: market VW08LE / VW08SE entries and VW08LX / VW08SX host exits (Contracts.UserSpecified); RollDetection Table");
		Check(vw08.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1); }") && vw08.Contains("(entryOpen() ? m_le : null)?.Send(q);") && vw08.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& vw08.Contains("if (posSide > 0) m_lx.Send(qty); else m_sx.Send(qty);"), "VW_08 entries only through entryOpen() (B3); host exits send the open quantity");
		Check(vw08.Contains("double stop = roundPx(EPriceRole.Stop, side > 0, entry - side * orderTick());") && vw08.Contains("return proposeSize(side, entry, stop, stop);") && Regex.Matches(vw08, @"proposeSize\(").Count == 1, "VW_08 sizes through proposeSize with the 1-tick sizing-only reference stop (NB1)");
		int vw08Needs = vw08start.IndexOf("sizerNeeds(", StringComparison.Ordinal), vw08Nd = vw08start.IndexOf("NeedsDaily = false;", StringComparison.Ordinal), vw08Base = vw08start.IndexOf("base.StartCalc();", StringComparison.Ordinal),
			vw08Reset = vw08start.IndexOf("resetRun();", StringComparison.Ordinal), vw08Floor = vw08start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(vw08Needs >= 0 && vw08start.Substring(vw08start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal) && vw08Nd > vw08Needs && vw08Base > vw08Nd && vw08Reset > vw08Base && vw08Floor > vw08Reset
			&& !vw08.Contains("DailyConfig.") && !vw08.Contains("PriceActionConfig.") && !vw08.Contains("Vwap1Type"), "VW_08 StartCalc: sizerNeeds first, NeedsDaily = false before base.StartCalc (G1), resetRun, then ensureFloor; no DailyConfig / PRICEACTION / Session VWAP slot");
		Check(Regex.Matches(vw08, @"optionalCostFloor\(").Count == 1 && vw08.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && MethodBody(vw08, @"private\s+void\s+resetRun\s*\(\s*\)").Contains("m_floorResolved = false;")
			&& !vw08.Contains("requireCostFloor(") && !vw08.Contains("costFloorTicks("), "VW_08 cost floor: optionalCostFloor(1) resolved once per run (m_floorResolved reset in resetRun)");
		int vw08Roll = vw08calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal), vw08Latch = vw08calc.IndexOf("if (rollResetOn(1)) m_day.MarkRoll();", StringComparison.Ordinal),
			vw08Add = vw08calc.IndexOf("if (rth) m_day.Vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);", StringComparison.Ordinal), vw08Flat = vw08calc.IndexOf("bool flatDue = flatByDue(-1, out flatWhy);", StringComparison.Ordinal),
			vw08Unf = vw08calc.IndexOf("if (m_day.Unfilled(posSide, out expected)) unfilled(posSide, expected);", StringComparison.Ordinal), vw08Fl = vw08calc.IndexOf("if (flatDue) { if (pos != 0) flatten(pos, flatWhy); return; }", StringComparison.Ordinal),
			vw08Sig = vw08calc.IndexOf("signalBar(et, pos);", StringComparison.Ordinal), vw08FirstRet = vw08calc.IndexOf("return;", vw08calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal) + 45, StringComparison.Ordinal);
		Check(vw08Roll > 0 && vw08Latch > vw08Roll && vw08Add > vw08Latch && vw08Flat > vw08Add && vw08Unf > vw08Flat && vw08Fl > vw08Unf && vw08Sig > vw08Fl && vw08FirstRet > vw08Unf,
			"VW_08 intra-bar order (spec 34 section 4): day reset, roll latch on rollResetOn(1) (O4), the RTH VWAP, flatByDue, the unfilled check before any early return, the host flat-by exit, then the signal");
		Check(vw08.Contains("bool rth = IsRthValueBarEt(et);") && !Regex.IsMatch(vw08, @"\bIsRth\(\)") && !vw08.Contains("IsRollWindow(") && vw08.Contains("if (!(volume > 0) || double.IsInfinity(volume)) return false;")
			&& vw08.Contains("public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }"), "VW_08 the RTH VWAP on IsRthValueBarEt bars (never IsRth()), typical price, Volume <= 0 not added (G2a); roll gate without IsRollWindow (G2b)");
		Check(vw08.Contains("if (rollBlocked) return \"roll-window\";") && vw08.Contains("if (!entryOpen) return \"entry-cutoff\";") && vw08.Contains("logSkip(\"warmup\"") && vw08.Contains("logSkip(\"size-0\"") && vw08.Contains("logSkip(\"unfilled\"")
			&& vw08.Contains("if (d.Skip != null) logSkip(d.Skip, skipDetail(d, et));") && vw08.Contains("d.Action = EVw08Action.ExitOnly; d.Skip = gate;"), "VW_08 section 9 skip reasons (warmup / roll-window / entry-cutoff / size-0 / unfilled); a blocked reversal still exits (O4)");
		int vw08If = vw08.IndexOf("#if !VW08_OFFMC", StringComparison.Ordinal), vw08RulesAt = vw08.IndexOf("internal static class _Vw08Rules", StringComparison.Ordinal), vw08DayAt = vw08.IndexOf("internal sealed class _Vw08Day", StringComparison.Ordinal),
			vw08ClassAt = vw08.IndexOf("public class _VW_08_VwapCrossCanary", StringComparison.Ordinal);
		Check(vw08If > 0 && vw08RulesAt > 0 && vw08RulesAt < vw08If && vw08DayAt > 0 && vw08DayAt < vw08If && vw08ClassAt > vw08If && vw08.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"VW_08 the internal _Vw08Rules / _Vw08Day sit outside #if !VW08_OFFMC and the strategy class inside it (tests/Vw08Tests)");
		Check(Regex.IsMatch(vw08, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(vw08, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(vw08, @"\$"""), "VW_08 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		foreach (string inp in new[] { "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
		{
			Match hm = Regex.Match(vw08raw, @"// Input: [^\n]*\b" + inp + @"\b[^\n]*\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : vw08raw.Substring(hi, Math.Min(2400, vw08raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"VW_08 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// SW-01 full-spec rebuild (spec 22 Rev 1.2, Batch 7 PR 2 of 3): rebuilt in place (file and class kept), typed nested ESide and Long / Short pairs,
		// PortfolioFamily = SW, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), SW01LE / SW01SE stops through entryOpen() with the
		// RTH-only entry gate (no Gate / ExitMode / hostGate / entryCutoff / sandboxBook), GX exits only, HoldOvernight with MaxHoldDays = MaxHoldSessions (15,
		// the header hold line kept for HoldChecks), Data2 = 60-minute read through HtfClosedBar after the Data2 guard, M-DAILY on Data3, the event calendar on
		// in Create, trigger-passed, break-roll, exitBar before any entry send, _Sw01Rules / _Sw01Break outside #if !SW01_OFFMC.
		string sw01raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_SW_01_", StringComparison.Ordinal)));
		string sw01 = Regex.Replace(sw01raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(sw01, @"public class _SW_01_WeeklyBalanceBreak : _VolumeProfileFuturesBase\b") && sw01.Contains("public _SW_01_WeeklyBalanceBreak(object _ctx) : base(_ctx)") && sw01.Contains("[IOGMode(IOGMode.Disabled)]"),
			"SW_01 rebuilt in place: class _SW_01_WeeklyBalanceBreak on _VolumeProfileFuturesBase, IOG disabled (spec 22 section 14 item 9)");
		Check(sw01.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "SW_01 sets PortfolioFamily = SW (m-port pm.family)");
		Check(sw01.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(sw01, @"optionalCostFloor\(").Count == 1
			&& sw01.Contains("m_floorResolved = false;") && Regex.IsMatch(sw01, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "SW_01 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw; spec 22 N6)");
		Check(Regex.IsMatch(sw01, @"\[Input\]\s*public\s+ESide\s+Side\b") && sw01.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(sw01, @"\[Input\]\s*public\s+ETradeSide\b"), "SW_01 uses the nested ESide input (spec 22 section 8.1)");
		Check(sw01.Contains("Side = ESide.Both;") && sw01.Contains("Weeks = 3; OverlapMinPct = 0.6; AcceptDays = 2;") && sw01.Contains("AcceptAtrLong = 0.1; AcceptAtrShort = 0.1;") && sw01.Contains("StopWidthLong = 0.25; StopWidthShort = 0.25;")
			&& sw01.Contains("TargetWidthLong = 1.0; TargetWidthShort = 1.0;") && sw01.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && sw01.Contains("BreakValidDays = 10; MaxHoldSessions = 15;") && sw01.Contains("NewsExitMinutes = 0;") && sw01.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"SW_01 typed inputs with the locked defaults: Both, 3 weeks, overlap 0.6, 2 accept days, accept 0.1 x ATR20d, stop 0.25 W, target 1.0 W, valid 2 sixty-minute bars, break 10 days, hold 15 sessions, news off, cut-off 25");
		foreach (string pair in new[] { "AcceptAtr", "StopWidth", "TargetWidth" })
			Check(Regex.IsMatch(sw01, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(sw01, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "SW_01 " + pair + " is a Long / Short input pair (spec 22 section 8.2)");
		Check(Regex.IsMatch(sw01, @"\[Input\]\s*public\s+int\s+EntryValidBarsLong\b") && Regex.IsMatch(sw01, @"\[Input\]\s*public\s+int\s+EntryValidBarsShort\b"), "SW_01 EntryValidBars is a Long / Short input pair (spec 22 section 8.2)");
		Check(!Regex.IsMatch(sw01, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bringAgo\(|\bflatByDue\(") && !sw01.Contains("[Obsolete"),
			"SW_01 drops the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring (lbBar / requireRing) and the 15:55 flat-window close; no [Obsolete] members");
		Check(sw01.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"SW01LE\", EOrderAction.Buy))") && sw01.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"SW01SE\", EOrderAction.SellShort))") && Regex.Matches(sw01, @"OrderCreator\.").Count == 2
			&& sw01.Contains("GxOrderPrefix = \"SW01\"; createGxOrders();") && sw01.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && sw01.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& sw01.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "SW_01 orders: SW01LE / SW01SE stops through entryOpen(); exits are GX's (SW01LS / SW01LT / SW01LX), the host creates no exit order");
		Check(sw01.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && sw01.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && sw01.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && sw01.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& sw01.Contains("GxConfig.BreakEven = EBreakEven.Off;") && sw01.Contains("GxConfig.TrailMode = ETrailMode.None;") && sw01.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && sw01.Contains("GxConfig.MaxHoldDays = MaxHoldSessions;")
			&& sw01.Contains("GxConfig.FlatByHHMM = -1;") && sw01.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && sw01.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && sw01.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& !sw01.Contains("ESessionExit.FlatBy") && sw01.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"SW_01 GX: EntryProvided, SingleTarget in Points = |target - planned entry|, BE off, no trail, HoldOvernight with MaxHoldDays = MaxHoldSessions, FlatByHHMM -1, TimeStopBars / TimeStopMinutes 0, ExitAtT1, Data1 bar minutes (spec 22 section 5)");
		Check(Regex.IsMatch(sw01raw, @"^// Exit orders: GX\. Stop and target as above\. MaxHoldDays is 15\.\r?$", RegexOptions.Multiline), "SW_01 keeps the header hold line '// Exit orders: GX. ... MaxHoldDays is 15.' (HoldChecks byHeader; spec 22 I9)");
		{
			string calc = MethodBody(sw01, @"void\s+CalcBar\s*\(\s*\)");
			int iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iGuard = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal),
				iNew = calc.IndexOf("bool new60 = readData2();", StringComparison.Ordinal), iPv = calc.IndexOf("newPivot();", StringComparison.Ordinal), iRoll = calc.IndexOf("rollCheck(day);", StringComparison.Ordinal), iCount = calc.IndexOf("dailyCount(pos);", StringComparison.Ordinal), iSetup = calc.IndexOf("setupBar(", StringComparison.Ordinal);
			Check(iNews >= 0 && iExit > iNews && iGuard > iExit && iNew > iGuard && iPv > iNew && iRoll > iPv && iCount > iRoll && iSetup > iCount && !Regex.IsMatch(calc.Substring(0, Math.Max(0, iExit)), @"\.Send\(|exitPlan\(|setupBar\(|armStop\("),
				"SW_01 intra-bar order (spec 22 section 4, B2 / I9): GxMinutesToNews, exitBar before any entry Send / exitPlan, then the Data2 guard, the new 60-minute bar flag and pivot, the break-roll check, the daily count, the setup");
			Check(MethodBody(sw01, @"bool\s+readData2\s*\(\s*\)").Contains("HtfClosedBar(SignalDs, 0,") && sw01.Contains("private const int SignalDs = 2;") && Regex.IsMatch(sw01raw, @"// Chart: Data1 = 1-minute\. Data2 = 60-minute\. Data3 = 1-day \(AdvDataStream\)\."),
				"SW_01 Data2 = 60-minute: closed 60-minute bars through HtfClosedBar(2, 0, ...); header section 8 says Data2 = 60-minute, Data3 = 1-day");
		}
		{
			Func<string, string, string> swBetween = (from, to) => { int a = sw01.IndexOf(from, StringComparison.Ordinal); if (a < 0) return ""; int b = sw01.IndexOf(to, a + from.Length, StringComparison.Ordinal); return b < 0 ? sw01.Substring(a) : sw01.Substring(a, b - a); };
			string create = swBetween("protected override void Create()", "protected override void StartCalc()");
			string start = swBetween("protected override void StartCalc()", "private void resetRun()");
			int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
			Check(create.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;") && create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;") && create.Contains("WeeklyProfiles.enabled = true;")
				&& create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"),
				"SW_01 Create: M-DAILY on Data3, PRICEACTION on Data2, weekly profiles, the event calendar enabled (EventBlackout is false while EventConfig.enabled is false), the roll table");
			string first = start.Substring(start.IndexOf('{') + 1).TrimStart();
			Check(first.StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal) && iBase > 0
				&& start.IndexOf("NeedsDaily = true;", StringComparison.Ordinal) > 0 && start.IndexOf("NeedsDaily = true;", StringComparison.Ordinal) < iBase && start.IndexOf("DailyConfig.dataStream = 3;", StringComparison.Ordinal) > 0 && start.IndexOf("DailyConfig.dataStream = 3;", StringComparison.Ordinal) < iBase
				&& start.IndexOf("WeeklyProfiles.enabled = true;", StringComparison.Ordinal) > 0 && start.IndexOf("WeeklyProfiles.enabled = true;", StringComparison.Ordinal) < iBase
				&& start.IndexOf("PriceActionConfig.dataStream = 2;", StringComparison.Ordinal) > 0 && start.IndexOf("PriceActionConfig.dataStream = 2;", StringComparison.Ordinal) < iBase,
				"SW_01 StartCalc: sizerNeeds first; NeedsDaily / DailyConfig.dataStream = 3, WeeklyProfiles.enabled and PRICEACTION on Data2 re-applied before base.StartCalc (spec 22 section 3)");
		}
		Check(sw01.Contains("cancelPending(\"trigger-passed\"") && sw01.Contains("dropSignal(\"trigger-passed\"") && sw01.Contains("return side > 0 ? close >= trigger : close <= trigger;"), "SW_01 trigger-passed at the first send and on the resend (spec 22 section 4 step 5)");
		Check(sw01.Contains("endBreak(\"break-roll\"") && sw01.Contains("if (rollOn(1) || rollResetOn(1)) m_rollSeen = true;") && sw01.Contains("if (roll || IsRollWindow(day))"), "SW_01 break-roll: a roll bar (latched every closed Data1 bar) or a roll-window day ends an active break (spec 22 B3)");
		Check(sw01.Contains("return rthValueBar && closeEt > RthOpenEt && entryOpen;") && sw01.Contains("bool eligible = _Sw01Rules.EntryEligible(rthBar, closeEt, open);") && sw01.Contains("if (new60 && eligible) m_brk.SixtyMinuteClose();"),
			"SW_01 RTH-only entries: sends, re-sends and counted 60-minute closes only on entry-eligible Data1 bars (spec 22 section 14 item 10, I6 / R1 / R2)");
		Check(sw01.Contains("if (q != m_restQty || !GxArmed)") && sw01.Contains("exitDisarm();") && sw01.Contains("cancelPending(\"expired\"") && sw01.Contains("if (pos == 0 && m_armed && !GxArmed)"),
			"SW_01 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on cancel, expiry after EntryValidBars counted 60-minute closes, the armed && !GxArmed fill check");
		Check(sw01.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && sw01.Contains("if (EventBlackout) return \"event-blackout\";") && sw01.Contains("if (newsWindow()) return \"news\";"),
			"SW_01 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window");
		Check(sw01.Contains("WeeklyComposite(Weeks)") && sw01.Contains("logSkip(\"composite-crosses-roll\"") && sw01.Contains("s.rthComplete") && sw01.Contains("double dc = s.rthClose") && sw01.Contains("DailyContext.Atr20d"),
			"SW_01 balance and daily close: WeeklyComposite(Weeks) (null across a roll), Session.rthClose at the RTH value end (rthComplete), ATR20d from M-DAILY");
		{
			int swIf = sw01.IndexOf("#if !SW01_OFFMC", StringComparison.Ordinal), swRules = sw01.IndexOf("internal static class _Sw01Rules", StringComparison.Ordinal), swBreak = sw01.IndexOf("internal sealed class _Sw01Break", StringComparison.Ordinal),
				swClass = sw01.IndexOf("public class _SW_01_WeeklyBalanceBreak", StringComparison.Ordinal);
			Check(swIf > 0 && swRules > 0 && swRules < swIf && swBreak > 0 && swBreak < swIf && swClass > swIf, "SW_01 the internal _Sw01Rules / _Sw01Break sit outside #if !SW01_OFFMC and the strategy class inside it (tests/Sw01Tests)");
		}
		Check(Regex.IsMatch(sw01, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(sw01, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(sw01, @"\$"""), "SW_01 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(sw01raw.Contains("// Rules version: specs/strategies/22-sw-01-weekly-balance-break.md Rev 1.2") && !sw01raw.Contains("rewritten 2026-11-15"), "SW_01 header names spec 22 Rev 1.2 (no stale port lines)");
		foreach (string inp in new[] { "Side", "Weeks", "OverlapMinPct", "AcceptDays", "AcceptAtrLong", "AcceptAtrShort", "StopWidthLong", "StopWidthShort", "TargetWidthLong", "TargetWidthShort", "EntryValidBarsLong", "EntryValidBarsShort", "BreakValidDays", "MaxHoldSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(sw01raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : sw01raw.Substring(hi, Math.Min(1600, sw01raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"SW_01 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-10 full-spec rebuild (spec 27 Rev 1.2, Batch 9 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide / EEntryLevel / EExitMode (no
		// ETradeSide Side, no Gate / EGxPreset ExitMode) and Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once
		// per run), PS10LE / PS10SE stop entries through entryOpen() (no hostGate / entryCutoff / sandboxBook / RestingEntry / RangeProfiles / Data1 ring), GX exits only
		// (PS10LS / LT / LX; no host exit orders) with SingleTarget in Points (Target) or the EX-05 BarExtreme trail, the developing Own RTH profile through RthProfile()
		// (DevelopingSource / OwnProfileWindow re-applied before base.StartCalc), Data2 = 5-minute (PRICEACTION dataStream 2 in Create and StartCalc, HtfClosedBar), ATR5
		// from closed Data2 bars (no averageTrueRange, halt / missing-bar guard), the RTH test by ET close (IsRthValueBarEt, never IsRth()), the confirming bar by
		// p.confirmTime (I8), trigger-passed on the current Data1 close (R1), the day reset before exitBar (I7), the Data2 guard after exitBar, exitDisarm on every
		// cancel, the event calendar on in Create, the roll gate, _Ps10Rules / _Ps10Day outside #if !PS10_OFFMC.
		string ps10raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_10_", StringComparison.Ordinal)));
		string ps10 = Regex.Replace(ps10raw, @"//[^\n]*", "");
		string ps10create = MethodBody(ps10, @"void\s+Create\s*\(\s*\)"), ps10start = MethodBody(ps10, @"void\s+StartCalc\s*\(\s*\)"), ps10calc = MethodBody(ps10, @"void\s+CalcBar\s*\(\s*\)");
		Check(Regex.IsMatch(ps10, @"public class _PS_10_DevelopingPOCMigration : _VolumeProfileFuturesBase\b") && ps10.Contains("public _PS_10_DevelopingPOCMigration(object _ctx) : base(_ctx)") && ps10.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_10 rebuilt in place: class _PS_10_DevelopingPOCMigration on _VolumeProfileFuturesBase, IOG disabled (spec 27 section 14 item 8)");
		Check(ps10.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_10 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps10.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps10, @"\boptionalCostFloor\(").Count == 1 && !ps10.Contains("requireCostFloor(")
			&& ps10.Contains("m_floorResolved = false;") && Regex.IsMatch(ps10, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && Regex.IsMatch(ps10, @"_Ps10Rules\.Widen\([^;]*m_floorTicks \* tick\)"),
			"PS_10 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw) and widens from the stored m_floorTicks");
		Check(Regex.IsMatch(ps10, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps10.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps10, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !ps10.Contains("sideAllows(")
			&& Regex.IsMatch(ps10, @"\[Input\]\s*public\s+EEntryLevel\s+EntryLevel\b") && ps10.Contains("public enum EEntryLevel { Vah, Poc }") && Regex.IsMatch(ps10, @"\[Input\]\s*public\s+EExitMode\s+ExitMode\b") && ps10.Contains("public enum EExitMode { Target, Trail }"),
			"PS_10 uses the nested ESide, EEntryLevel and EExitMode inputs (no [Input] ETradeSide Side, no sideAllows; spec 27 section 8.1)");
		Check(ps10.Contains("Side = ESide.Both; EntryLevel = EEntryLevel.Vah; ExitMode = EExitMode.Target;") && ps10.Contains("MigrationStartHHMM = 1100;") && ps10.Contains("MigrationAtrLong = 3.0; MigrationAtrShort = 3.0;")
			&& ps10.Contains("DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;") && ps10.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;") && ps10.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;")
			&& ps10.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ps10.Contains("TargetIbLong = 0.5; TargetIbShort = 0.5;") && ps10.Contains("NewsExitMinutes = 0;") && ps10.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_10 typed inputs with the locked defaults: Both, Vah, Target, start 11:00, migration 3.0 x ATR5, delta max(2 ticks, 0.10 x ATR5), valid 2 five-minute bars, buffer 1 tick, target 0.5 x IB, news off, cut-off 25");
		foreach (string pair in new[] { "MigrationAtr", "DeltaAtr", "DeltaMinTicks", "EntryValidBars", "StopBufferTicks", "TargetIb" })
			Check(Regex.IsMatch(ps10, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps10, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(ps10, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "PS_10 " + pair + " is a Long / Short input pair with equal defaults (spec 27 section 8.2)");
		Check(!Regex.IsMatch(ps10, @"\bGate\b") && !ps10.Contains("entryGateNeeds(") && !ps10.Contains("EGxPreset") && !ps10.Contains("honorExit(") && !ps10.Contains("hostGate(") && !ps10.Contains("entryCutoff(") && !ps10.Contains("sandboxBook(")
			&& !ps10.Contains("RestingEntry") && !ps10.Contains("m_resting") && !ps10.Contains("RangeProfiles.enabled") && !ps10.Contains("RangeProfileAfter(") && !ps10.Contains("requireRing(") && !ps10.Contains("lbBar(") && !ps10.Contains("rollSkip("),
			"PS_10 drops the port's Gate / entryGateNeeds, ExitMode EGxPreset / honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, RangeProfiles / RangeProfileAfter and the Data1 ring (requireRing / lbBar)");
		Check(ps10.Contains("m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS10LE\", EOrderAction.Buy));") && ps10.Contains("m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS10SE\", EOrderAction.SellShort));")
			&& Regex.Matches(ps10, @"OrderCreator\.").Count == 2 && ps10.Contains("GxOrderPrefix = \"PS10\"; createGxOrders();") && ps10.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps10.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& ps10.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !Regex.IsMatch(ps10, @"EOrderAction\.(Sell|BuyToCover)\b"),
			"PS_10 orders: PS10LE / PS10SE stops through entryOpen(); exits are GX's (PS10LS / PS10LT / PS10LX), the host creates no exit order");
		Check(ps10.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps10.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps10.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps10.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;")
			&& ps10.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);") && ps10.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps10.Contains("GxConfig.FlatByHHMM = -1;") && ps10.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& ps10.Contains("GxConfig.MaxHoldDays = 0;") && ps10.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && ps10.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps10.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"PS_10 GX: EntryProvided, Target SingleTarget in Points = |session high + TargetIb x IB - planned entry|, BE off, FlatByHHMM -1 (15:55 ET), TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, Data1 bar minutes");
		Check(ps10.Contains("GxConfig.TargetMode = ETargetMode.None;") && ps10.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;") && ps10.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;")
			&& ps10.Contains("return PivotMatches(side, isHigh, label) && extremeTime > fillBarTime;"), "PS_10 Trail: EX-05 with the PS-25 wiring (-/+ infinity at exitPlan, NaN reset in position, the raw pivot price after the fill)");
		Check(ps10create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && ps10start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) >= 0
			&& ps10start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) < ps10start.IndexOf("base.StartCalc()", StringComparison.Ordinal) && ps10.Contains("dev = RthProfile();") && !ps10.Contains("NeedsDaily"),
			"PS_10 F-DEV: the developing Own RTH profile through RthProfile(), DevelopingSource / OwnProfileWindow in Create and re-applied before base.StartCalc; M-DAILY not used");
		Check(ps10create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;") && ps10start.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;") && ps10.Contains("private const int SignalDs = 2;")
			&& ps10.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v)") && ps10raw.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."),
			"PS_10 Data2 = 5-minute: closed 5-minute bars through HtfClosedBar and PRICEACTION on Data2 in Create and StartCalc; header section 8 says Data2 = 5-minute, Data3 = 1-day");
		Check(ps10.Contains("HtfClosedBar(SignalDs, k + 1, out t1, out o1, out h1, out l1, out pc, out v1);") && ps10.Contains("if (time - prevTime != TimeSpan.FromMinutes(Math.Max(1, barMinutes))) return high - low;") && ps10.Contains("public const int AtrLength = 14;")
			&& !ps10.Contains("averageTrueRange("), "PS_10 ATR5 from 14 closed Data2 true ranges (simple mean, NaN in warm-up) with the halt / missing-bar guard; no averageTrueRange");
		Check(!Regex.IsMatch(ps10, @"\bIsRth\(\)") && ps10.Contains("_Ps10Rules.InWindow(IsRthValueBarEt(confirmEtFull), confirmEt, MigrationStartHHMM)") && ps10.Contains("return rthValueBar && closeEt > Hhmm(startHhmm);"),
			"PS_10 RTH 5-minute bars by ET close time (IsRthValueBarEt) strictly after MigrationStartHHMM; never IsRth()");
		int ps10Roll = ps10calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal), ps10Exit = ps10calc.IndexOf("exitBar();", StringComparison.Ordinal), ps10News = ps10calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			ps10Guard = ps10calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ps10Fill = ps10calc.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal),
			ps10New5 = ps10calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), ps10Pend = ps10calc.IndexOf("pendingBar(day, new5)", StringComparison.Ordinal), ps10Setup = ps10calc.IndexOf("setupBar(day,", StringComparison.Ordinal);
		Check(ps10Roll >= 0 && ps10News > ps10Roll && ps10Exit > ps10News && ps10Guard > ps10Exit && ps10Fill > ps10Guard && ps10New5 > ps10Fill && ps10Pend > ps10New5 && ps10Setup > ps10Pend && !ps10calc.Contains("HtfClosedBar("),
			"PS_10 intra-bar order (spec 27 section 4): the day reset, GxMinutesToNews / exitBar, the Data2 guard, the fill check, one new 5-minute bar flag, the pending stop, then the setup");
		Check(ps10.Contains("k = _Ps10Rules.ConfirmIndex(timeAt, available, confirmTime, _Ps10Rules.MaxConfirmK);") && ps10.Contains("public const int MaxConfirmK = 12;") && ps10.Contains("logSkip(\"no-confirm-bar\""),
			"PS_10 the confirming 5-minute bar is found by p.confirmTime at HtfClosedBar(2, k <= 12), not assumed to be bar 0 (spec 27 I8)");
		Check(ps10.Contains("_Ps10Rules.TriggerPassed(side, Bars.Close[0], trigger)") && ps10.Contains("return side > 0 ? close >= trigger : close <= trigger;") && ps10.Contains("logSkip(\"trigger-passed\""),
			"PS_10 trigger-passed on the current Data1 close at the arm (spec 27 Rev 1.2 R1)");
		Check(ps10.Contains("if (q != m_restQty || !GxArmed)") && Regex.Matches(ps10, @"if \(GxArmed\) exitDisarm\(\);").Count == 1 && ps10.Contains("cancelPending(\"expired\"") && ps10.Contains("cancelPending(\"hl-broken\"")
			&& ps10.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && Regex.Matches(ps10, @"\bm_day\.Cancel\(\);").Count >= 2,
			"PS_10 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on every cancel (hl-broken, expired, gate, size-0) and at the day reset");
		Check(ps10.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && ps10.Contains("if (EventBlackout) return \"event-blackout\";") && ps10.Contains("if (newsWindow()) return \"news\";") && ps10.Contains("if (!entryOpen()) return \"entry-cutoff\";")
			&& ps10create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& ps10.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"),
			"PS_10 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window, the entry cut-off");
		foreach (string key in new[] { "warmup", "no-profile", "no-ib-poc", "no-migration", "not-at-level", "no-confirm-bar", "trigger-passed", "no-target", "stop-beyond-entry", "hl-broken", "expired", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(ps10.Contains("\"" + key + "\""), "PS_10 logs the " + key + " skip key (spec 27 section 9)");
		Check(ps10.Contains("ID + \" CFG v(\"") && ps10.Contains("ID + \" IB day(\"") && ps10.Contains("ID + \" PIVOT side(\"") && ps10.Contains("ID + \" SIGNAL side(\"") && ps10.Contains("ID + \" EXIT side(\"")
			&& ps10.Contains("logSignal(ID, side,") && ps10.Contains("journalArm(name, entry, widened,"), "PS_10 logging: CFG, IB, PIVOT (Verbose), SIGNAL, EXIT, journalArm and logSignal lines (spec 27 section 9)");
		Check(ps10.Contains("throw new ArgumentException(startBad") && ps10.Contains("startHhmm < MinStartHhmm || startHhmm > MaxStartHhmm"), "PS_10 an invalid MigrationStartHHMM throws ArgumentException in StartCalc (spec 27 section 8.1)");
		int ps10If = ps10.IndexOf("#if !PS10_OFFMC", StringComparison.Ordinal), ps10RulesAt = ps10.IndexOf("internal static class _Ps10Rules", StringComparison.Ordinal), ps10DayAt = ps10.IndexOf("internal sealed class _Ps10Day", StringComparison.Ordinal),
			ps10ClassAt = ps10.IndexOf("public class _PS_10_DevelopingPOCMigration", StringComparison.Ordinal);
		Check(ps10If > 0 && ps10RulesAt > 0 && ps10RulesAt < ps10If && ps10DayAt > 0 && ps10DayAt < ps10If && ps10ClassAt > ps10If && ps10.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_10 the internal _Ps10Rules / _Ps10Day sit outside #if !PS10_OFFMC and the strategy class inside it (tests/Ps10Tests)");
		Check(Regex.IsMatch(ps10, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps10, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps10, @"\$"""), "PS_10 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps10raw.Contains("// Rules version: specs/strategies/27-ps-10-developing-poc-migration-join.md Rev 1.2") && !ps10raw.Contains("rewritten 2026-11-15"), "PS_10 header names spec 27 Rev 1.2 (no stale port lines)");
		foreach (string inp in new[] { "Side", "EntryLevel", "ExitMode", "MigrationStartHHMM", "MigrationAtrLong", "MigrationAtrShort", "DeltaAtrLong", "DeltaAtrShort", "DeltaMinTicksLong", "DeltaMinTicksShort", "EntryValidBarsLong", "EntryValidBarsShort",
			"StopBufferTicksLong", "StopBufferTicksShort", "TargetIbLong", "TargetIbShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps10raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps10raw.Substring(hi, Math.Min(1600, ps10raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_10 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-03 full-spec rebuild (spec 29 Rev 1.2, Batch 9 PR 3 of 3): rebuilt in place (file and class kept), typed nested ESide / ETarget and Long / Short pairs,
		// PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) behind ensureFloor), PS03LE / PS03SE stop entries through entryOpen() (no Gate /
		// ExitMode / hostGate / entryCutoff / sandboxBook), GX exits only (PS03LS / LT1 / LT / LX; no host exit orders) with ScaleOutThenRunner T1 at the POC,
		// Data2 read through HtfClosedBar(2, and the IsExist(2) guard after exitBar, PRICEACTION on Data2, profileCrossesRoll on the prior profile, the RTH test by
		// ET close (no IsRth()), ATR5 from HtfClosedBar(2, (no averageTrueRange(), the event calendar on in Create, exitDisarm() on every cancel, the day reset before
		// exitBar (I7), the same-bar fill-and-stop guard, _Ps03Rules / _Ps03Episode / _Ps03Day outside #if !PS03_OFFMC.
		string ps03raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_03_", StringComparison.Ordinal)));
		string ps03 = Regex.Replace(ps03raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps03, @"public class _PS_03_ConfirmedFailedBreak : _VolumeProfileFuturesBase\b") && ps03.Contains("public _PS_03_ConfirmedFailedBreak(object _ctx) : base(_ctx)") && ps03.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_03 rebuilt in place: class _PS_03_ConfirmedFailedBreak on _VolumeProfileFuturesBase, IOG disabled (spec 29 section 14 item 10)");
		Check(ps03.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_03 sets PortfolioFamily = PS (m-port pm.family)");
		Check(Regex.IsMatch(ps03, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps03.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(ps03, @"\[Input\]\s*public\s+ETarget\s+Target\b")
			&& ps03.Contains("public enum ETarget { PocThenEdge, Poc, OppositeEdge }") && !Regex.IsMatch(ps03, @"\[Input\]\s*public\s+ETradeSide\b"), "PS_03 uses the nested ESide and ETarget inputs (no [Input] ETradeSide Side; spec 29 section 8.1)");
		Check(ps03.Contains("Side = ESide.Both; Target = ETarget.PocThenEdge;") && ps03.Contains("T1ScalePct = 0.5;") && ps03.Contains("DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;") && ps03.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;")
			&& ps03.Contains("MaxClosesBeyondLong = 1; MaxClosesBeyondShort = 1;") && ps03.Contains("InsideClosesLong = 2; InsideClosesShort = 2;") && ps03.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;")
			&& ps03.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ps03.Contains("TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;") && ps03.Contains("NewsExitMinutes = 0;") && ps03.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_03 constructor defaults match spec 29 section 8.1 (Long / Short pairs equal)");
		Check(!Regex.IsMatch(ps03, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bringAgo\(|\brollSkip\(|\bIsRth\(\)|\baverageTrueRange\("),
			"PS_03 drops the port's Gate, ExitMode, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip, the Data1 ring; no IsRth() and no averageTrueRange( (spec 29 section 12)");
		Check(Regex.Matches(ps03, @"OrderCreator\.").Count == 2 && ps03.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS03LE\", EOrderAction.Buy))") && ps03.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS03SE\", EOrderAction.SellShort))")
			&& ps03.Contains("GxOrderPrefix = \"PS03\"; createGxOrders();") && !Regex.IsMatch(ps03, @"EOrderAction\.(Sell|BuyToCover)\b"), "PS_03 order names: PS03LE / PS03SE stops only, GX exits PS03LS / LT1 / LT / LX (no host exit orders)");
		Check(ps03.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps03.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);") && ps03.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"),
			"PS_03 sends both stops through the own-entry entryOpen() cut-off");
		string ps03Create = ps03.Substring(ps03.IndexOf("protected override void Create()", StringComparison.Ordinal));
		ps03Create = ps03Create.Substring(0, Math.Max(0, ps03Create.IndexOf("protected override void StartCalc()", StringComparison.Ordinal)));
		Check(ps03Create.Contains("EventConfig.enabled = true;") && ps03Create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;") && ps03Create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;")
			&& ps03Create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "PS_03 Create: event calendar on, PRICEACTION on Data2, Own RTH profile, roll table");
		string ps03Start = ps03.Substring(ps03.IndexOf("protected override void StartCalc()", StringComparison.Ordinal));
		ps03Start = ps03Start.Substring(0, Math.Max(0, ps03Start.IndexOf("private void resetRun()", StringComparison.Ordinal)));
		int ps03Base = ps03Start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(ps03Start.TrimStart().Substring("protected override void StartCalc()".Length).TrimStart().TrimStart('{').TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(", StringComparison.Ordinal)
			&& ps03Start.IndexOf("PriceActionConfig.dataStream = 2;", StringComparison.Ordinal) is int ps03Pa && ps03Pa > 0 && ps03Pa < ps03Base
			&& ps03Start.IndexOf("OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) is int ps03Own && ps03Own > 0 && ps03Own < ps03Base
			&& ps03Start.IndexOf("ensureFloor();", StringComparison.Ordinal) > ps03Base && !ps03.Contains("NeedsDaily = true"),
			"PS_03 StartCalc: sizerNeeds first, PRICEACTION Data2 and the Own RTH source re-applied before base.StartCalc, ensureFloor at startup, M-DAILY off (spec 29 section 3)");
		Check(Regex.Matches(ps03, @"optionalCostFloor\(1\)").Count == 1 && ps03.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && ps03.Contains("m_floorResolved = false;"),
			"PS_03 resolves optionalCostFloor(1) once per run behind m_floorResolved (no-cost-row Warning once, reset in resetRun)");
		string ps03Calc = ps03.Substring(ps03.IndexOf("protected override void CalcBar()", StringComparison.Ordinal));
		ps03Calc = ps03Calc.Substring(0, Math.Max(0, ps03Calc.IndexOf("private bool readData2()", StringComparison.Ordinal)));
		int ps03Roll = ps03Calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal), ps03Exit = ps03Calc.IndexOf("exitBar();", StringComparison.Ordinal),
			ps03News = ps03Calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), ps03Fill = ps03Calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal),
			ps03D2 = ps03Calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ps03New5 = ps03Calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal);
		Check(ps03Roll > 0 && ps03News > ps03Roll && ps03Exit > ps03News && ps03Fill > ps03Exit && ps03D2 > ps03Fill && ps03New5 > ps03D2 && Regex.Matches(ps03, @"HtfClosedBar\(SignalDs,").Count >= 3 && ps03.Contains("private const int SignalDs = 2;"),
			"PS_03 intra-bar order: day reset before exitBar (I7), GxMinutesToNews then exitBar, the armed && !GxArmed fill check, the IsExist(2) guard, then HtfClosedBar(2, ...) reads");
		Check(ps03.Contains("prior.crossesRoll || profileCrossesRoll(prior)") && ps03.Contains("IsRthValueBarEt(et)") && ps03.Contains("return close5Et > RthOpenEt && close5Et <= RthCloseEt;"),
			"PS_03 prior profile splice test through profileCrossesRoll; RTH bars by ET close time (spec 29 sections 2, 3)");
		Check(ps03.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && ps03.Contains("if (EventBlackout) return \"event-blackout\";") && ps03.Contains("if (newsWindow()) return \"news\";"),
			"PS_03 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout, the NewsExitMinutes window");
		Check(ps03.Contains("if (GxArmed) exitDisarm();") && ps03.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && ps03.Contains("if (q != m_restQty || !GxArmed)")
			&& ps03.Contains("cancelPending(\"expired\"") && ps03.Contains("_Ps03Rules.PendingCancel(") && ps03.Contains("_Ps03Rules.TriggerPassed(side, Bars.Close[0], trigger)"),
			"PS_03 pending-stop lifecycle: exitDisarm on every cancel and at the day reset, exitPlan again on a quantity change, back-beyond / new-extreme / expired, trigger-passed on the Data1 close");
		Check(ps03.Contains("GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;") && ps03.Contains("GxConfig.T1Mode = ET1Mode.Trigger;") && ps03.Contains("GxConfig.T1Unit = ETriggerUnit.Points;") && ps03.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& ps03.Contains("GxConfig.T1ScalePct = T1ScalePct;") && ps03.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps03.Contains("GxConfig.FlatByHHMM = -1;") && ps03.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;")
			&& ps03.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && ps03.Contains("GxConfig.MaxHoldDays = 0;") && ps03.Contains("mkt.BarMinutes = barMinutes(1);"),
			"PS_03 GX: ScaleOutThenRunner / SingleTarget in Points, T1Mode Trigger, BreakEven Off, FlatByHHMM -1, ExitAtT1, time stops 0, Data1 bar minutes (spec 29 section 5)");
		int ps03If = ps03.IndexOf("#if !PS03_OFFMC", StringComparison.Ordinal), ps03RulesAt = ps03.IndexOf("internal static class _Ps03Rules", StringComparison.Ordinal), ps03EpAt = ps03.IndexOf("internal sealed class _Ps03Episode", StringComparison.Ordinal),
			ps03DayAt = ps03.IndexOf("internal sealed class _Ps03Day", StringComparison.Ordinal), ps03ClassAt = ps03.IndexOf("public class _PS_03_ConfirmedFailedBreak", StringComparison.Ordinal);
		Check(ps03If > 0 && ps03RulesAt > 0 && ps03RulesAt < ps03If && ps03EpAt > 0 && ps03EpAt < ps03If && ps03DayAt > 0 && ps03DayAt < ps03If && ps03ClassAt > ps03If && ps03.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_03 the internal _Ps03Rules / _Ps03Episode / _Ps03Day sit outside #if !PS03_OFFMC and the strategy class inside it (tests/Ps03Tests)");
		Check(Regex.IsMatch(ps03, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps03, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps03, @"\$"""), "PS_03 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps03raw.Contains("// Rules version: specs/strategies/29-ps-03-confirmed-failed-break-rotation.md Rev 1.2") && ps03.Contains("private const string RulesVersion = \"spec29-rev1.2\";") && !ps03raw.Contains("ASSUMPTION: ASSUMPTION"),
			"PS_03 header and CFG name spec 29 Rev 1.2 (no stale port lines)");
		foreach (string inp in new[] { "Side", "Target", "T1ScalePct", "DeltaAtrLong", "DeltaAtrShort", "DeltaMinTicksLong", "DeltaMinTicksShort", "MaxClosesBeyondLong", "MaxClosesBeyondShort", "InsideClosesLong", "InsideClosesShort",
			"EntryValidBarsLong", "EntryValidBarsShort", "StopBufferTicksLong", "StopBufferTicksShort", "TargetOffsetTicksLong", "TargetOffsetTicksShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps03raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps03raw.Substring(hi, Math.Min(1600, ps03raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_03 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// SW-05 full-spec rebuild (spec 30 Rev 1.2, Batch 10 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide / ESw05ExitMode (no ETradeSide Side,
		// no Gate / EGxPreset ExitMode / hostGate / entryCutoff / sandboxBook / RestingEntry) and the GapAtrLong / GapAtrShort pair, PortfolioFamily = SW, the no-cost-row
		// Warning once (optionalCostFloor(1) resolved once per run), SW05LE / SW05SE market entries through entryOpen(), GX exits only (SW05LS / LX; no host exit orders)
		// with TargetMode None, HoldOvernight and MaxHoldDays = HoldSessions, the daily series on Data2 (DailyConfig.dataStream = 2, no logMissingData / Data2 guard),
		// the composite count and crossesRoll checks, the RTH test by ET close (IsRthValueBarEt, not IsRth()), the unfilled-entry disarm right after exitBar before any
		// early return, GxInvalidate cleared when flat, the avwap-wrong-side skip, the event calendar on in Create, the roll gate, _Sw05Rules / _Sw05Avwap / _Sw05Day
		// outside #if !SW05_OFFMC.
		string sw05raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_SW_05_", StringComparison.Ordinal)));
		string sw05 = Regex.Replace(sw05raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(sw05, @"public class _SW_05_CompositeGapAnd : _VolumeProfileFuturesBase\b") && sw05.Contains("public _SW_05_CompositeGapAnd(object _ctx) : base(_ctx)") && sw05.Contains("[IOGMode(IOGMode.Disabled)]"),
			"SW_05 rebuilt in place: class _SW_05_CompositeGapAnd on _VolumeProfileFuturesBase, IOG disabled (spec 30 section 14 item 9)");
		Check(sw05.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "SW_05 sets PortfolioFamily = SW (m-port pm.family)");
		Check(sw05.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(sw05, @"\boptionalCostFloor\(").Count == 1 && !sw05.Contains("requireCostFloor(")
			&& sw05.Contains("m_floorResolved = false;") && Regex.IsMatch(sw05, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "SW_05 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(sw05, @"\[Input\]\s*public\s+ESide\s+Side\b") && sw05.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(sw05, @"\bETradeSide\b") && !sw05.Contains("sideAllows(")
			&& Regex.IsMatch(sw05, @"\[Input\]\s*public\s+ESw05ExitMode\s+ExitMode\b") && sw05.Contains("public enum ESw05ExitMode { Time, AvwapTrail }") && !sw05.Contains("EGxPreset") && !sw05.Contains("EEntryGate") && !sw05.Contains("honorExit("),
			"SW_05 uses the nested ESide and ESw05ExitMode inputs (no ETradeSide Side / sideAllows, no Gate / EGxPreset ExitMode)");
		Check(sw05.Contains("Side = ESide.Both; ExitMode = ESw05ExitMode.Time; CompositeSessions = 20; FirstHourMinutes = 60;") && sw05.Contains("GapAtrLong = 0.25; GapAtrShort = 0.25;") && sw05.Contains("HoldSessions = 1; NewsExitMinutes = 0;") && sw05.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"SW_05 typed inputs with the locked defaults: Both, Time, 20 sessions, 60 minutes, gap 0.25 x ATR20d, hold 1 session (section 8.1, section 14)");
		Check(!sw05.Contains("hostGate(") && !sw05.Contains("entryCutoff(") && !sw05.Contains("sandboxBook(") && !sw05.Contains("RestingEntry") && !sw05.Contains("m_resting") && !sw05.Contains("entryGateNeeds(") && !sw05.Contains("rollSkip("),
			"SW_05 drops the port's hostGate / entryCutoff / sandboxBook / RestingEntry / entryGateNeeds / rollSkip (own-entry entryOpen() pattern)");
		Check(sw05.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW05LE\", EOrderAction.Buy))") && sw05.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW05SE\", EOrderAction.SellShort))")
			&& sw05.Contains("(entryOpen() ? m_le : null)?.Send(q);") && sw05.Contains("(entryOpen() ? m_se : null)?.Send(q);") && sw05.Contains("GxOrderPrefix = \"SW05\"; createGxOrders();")
			&& Regex.Matches(sw05, @"OrderCreator\.").Count == 2 && !Regex.IsMatch(sw05, @"""SW05L[SXTF]1?""|""SW05S[SXTF]1?"""),
			"SW_05 orders: SW05LE / SW05SE market entries (UserSpecified) through entryOpen(); exits are GX's (SW05LS / LX / LF), the host creates no exit order");
		Check(sw05.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && sw05.Contains("GxConfig.TargetMode = ETargetMode.None;") && sw05.Contains("GxConfig.BreakEven = EBreakEven.Off;") && sw05.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& sw05.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && !sw05.Contains("ESessionExit.FlatBy") && sw05.Contains("GxConfig.FlatByHHMM = -1;") && sw05.Contains("GxConfig.MaxHoldDays = HoldSessions;")
			&& sw05.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && sw05.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && sw05.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& sw05.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && sw05.Contains("GxConfig.RollExit = ERollExit.FlattenBeforeSplice;") && sw05.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"SW_05 GX: EntryProvided, TargetMode None, no BE / trail, HoldOvernight with FlatByHHMM -1 and MaxHoldDays = HoldSessions, TimeStop 0, ExitAtT1, RollExit FlattenBeforeSplice, Data1 bar minutes (section 5)");
		Check(sw05.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;") && Regex.IsMatch(sw05, @"NeedsDaily = true; DailyConfig\.dataStream = 2; DailyConfig\.atrRestartOnRoll = false;[\s\S]*?base\.StartCalc\(\);")
			&& !sw05.Contains("logMissingData(") && !sw05.Contains("IsExist(2)") && !sw05.Contains("HtfStreams"),
			"SW_05 daily series on Data2 (DailyConfig.dataStream = 2 in Create and re-applied before base.StartCalc), no 60-minute Data2, no logMissingData / IsExist(2) guard (Rev 1.1 G5)");
		Check(Regex.IsMatch(sw05, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);")
			&& sw05.Contains("if (own != null) foreach (VpExtra e in own) if (e != null && !e.isPartial) nonPartial++;") && sw05.Contains("if (nonPartial >= n) { try { comp = Composite(1, n); }") && sw05.Contains("bool crosses = comp != null && comp.crossesRoll;"),
			"SW_05 composite: Own RTH profiles re-applied before base.StartCalc, the completed non-partial count before Composite(1, n), the crossesRoll skip (section 3, section 14 item 1)");
		Check(sw05.Contains("bool rthValue = IsRthValueBarEt(et);") && !Regex.IsMatch(sw05, @"\bIsRth\(\)") && sw05.Contains("if (closeEt == at) return ESw05Decision.Decide;") && sw05.Contains("if (rthOpen >= vah + gapLong * atr20d) return +1;") && sw05.Contains("return side > 0 ? close > vah : side < 0 && close < val;"),
			"SW_05 decision bar by ET close = RTH start + FirstHourMinutes (IsRthValueBarEt, never IsRth()), inclusive gap, strict acceptance (section 4 steps 3-4)");
		string sw05calc = MethodBody(sw05, @"void\s+CalcBar\s*\(\s*\)");
		int sw05Ex = sw05calc.IndexOf("exitBar();", StringComparison.Ordinal), sw05Inv = sw05calc.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal), sw05Trail = sw05calc.IndexOf("trailBar(et);", StringComparison.Ordinal),
			sw05News = sw05calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), sw05Unf = sw05calc.IndexOf("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip(\"unfilled\"", StringComparison.Ordinal),
			sw05Inval = sw05calc.IndexOf("if (m_invalid) return;", StringComparison.Ordinal), sw05Dec = sw05calc.IndexOf("decisionBar(day, et);", StringComparison.Ordinal), sw05Roll = sw05calc.IndexOf("m_day.Roll(day);", StringComparison.Ordinal);
		Check(sw05Roll >= 0 && sw05Trail > sw05Roll && sw05Inv > sw05Trail && sw05News > sw05Inv && sw05Ex > sw05News && sw05Unf > sw05Ex && sw05Inval > sw05Unf && sw05Dec > sw05Inval,
			"SW_05 intra-bar order: day reset, AVWAP / trail (GxInvalidate, cleared when flat), GxMinutesToNews, exitBar, the unfilled-entry disarm before any early return, then the decision (section 4)");
		Check(sw05.Contains("logSkip(\"avwap-wrong-side\"") && sw05.Contains("if (ExitMode == ESw05ExitMode.AvwapTrail && _Sw05Rules.AvwapWrongSide(side, c, avwap))") && sw05.Contains("if (!TradeOpen) { Trade.CopyFrom(Daily); TradeOpen = true; FillBar = true; SessionsHeld = 0; }"),
			"SW_05 AvwapTrail: the trade-owned AVWAP copied from the daily RTH-open accumulator on the fill, the avwap-wrong-side skip (Rev 1.1 G4)");
		Check(sw05.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& sw05.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);") && sw05.Contains("return IsRollWindow(day) || rollOn(1);") && !sw05.Contains("portfolioArm(") && !Regex.IsMatch(sw05, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"SW_05 event calendar on in Create (T1 -2/+10, no flatten), the NewsExitMinutes window, the roll gate IsRollWindow(day) || rollOn(1); no portfolioArm, no position-size cap");
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "no-decision-bar", "no-gap", "not-accepted", "avwap-wrong-side", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(sw05.Contains("\"" + key + "\""), "SW_05 logs the " + key + " skip key (spec 30 section 9)");
		Check(sw05.Contains("\" CFG rules(\"") && sw05.Contains("\" LEVEL day(\"") && sw05.Contains("\" SIGNAL side(\"") && sw05.Contains("\" EXIT side(\"") && sw05.Contains("\") sessionsHeld(\"") && sw05.Contains("logSignal(ID, side,") && sw05.Contains("journalArm(name, entry, widened, double.NaN, ctx);"),
			"SW_05 logging: CFG, LEVEL, SIGNAL, ARM, EXIT (sessionsHeld) and logSignal / journalArm (section 9)");
		int sw05If = sw05.IndexOf("#if !SW05_OFFMC", StringComparison.Ordinal), sw05RulesAt = sw05.IndexOf("internal static class _Sw05Rules", StringComparison.Ordinal), sw05AvAt = sw05.IndexOf("internal sealed class _Sw05Avwap", StringComparison.Ordinal),
			sw05DayAt = sw05.IndexOf("internal sealed class _Sw05Day", StringComparison.Ordinal), sw05ClassAt = sw05.IndexOf("public class _SW_05_CompositeGapAnd", StringComparison.Ordinal);
		Check(sw05If > 0 && sw05RulesAt > 0 && sw05RulesAt < sw05If && sw05AvAt > 0 && sw05AvAt < sw05If && sw05DayAt > 0 && sw05DayAt < sw05If && sw05ClassAt > sw05If && sw05.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"SW_05 the internal _Sw05Rules / _Sw05Avwap / _Sw05Day sit outside #if !SW05_OFFMC and the strategy class inside it (tests/Sw05Tests)");
		Check(Regex.IsMatch(sw05, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(sw05, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(sw05, @"\$"""), "SW_05 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(sw05raw.Contains("// Rules version: specs/strategies/30-sw-05-composite-gap-and-go.md Rev 1.2") && !sw05raw.Contains("rewritten 2026-11-15") && sw05raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (daily ATR20d and ADV20).")
			&& sw05raw.Contains("HoldSessions = 2 exits one session later"), "SW_05 header names spec 30 Rev 1.2, the Data1 1-minute / Data2 1-day chart and the HoldSessions 2 hold (no stale port lines)");
		foreach (string inp in new[] { "Side", "ExitMode", "CompositeSessions", "FirstHourMinutes", "GapAtrLong", "GapAtrShort", "HoldSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(sw05raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : sw05raw.Substring(hi, Math.Min(1600, sw05raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"SW_05 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// VW-06 full-spec rebuild (spec 31 Rev 1.3, Batch 10 PR 2 of 3): rebuilt in place (file and class kept), typed nested ESide / EVw06VwapAnchor and Long / Short
		// pairs, PortfolioFamily = VW, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), VW06LE / VW06SE stop entries through entryOpen() (no
		// Gate / ExitMode / hostGate / entryCutoff / sandboxBook / RestingEntry / RangeProfiles / Data1 ring), GX exits only (VW06LS / LT / LX; no host exit orders) with
		// SingleTarget in Points at the developing POC, Data2 = 5-minute (PRICEACTION dataStream 2, HtfClosedBar(2, ...)), the developing Own RTH profile (RthProfile()),
		// the local RTH VWAP accumulator (CurrentVwap1 only in the ChartSession comparison cell), the Data2 guard after exitBar, the event calendar on in Create, the roll
		// gate, the armed && !GxArmed fill check, exitDisarm on every cancel, trigger-passed at the arm, _Vw06Rules / _Vw06RthVwap / _Vw06Day outside #if !VW06_OFFMC.
		string vw06raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_VW_06_", StringComparison.Ordinal)));
		string vw06 = Regex.Replace(vw06raw, @"//[^\n]*", "");
		string vw06create = MethodBody(vw06, @"void\s+Create\s*\(\s*\)"), vw06start = MethodBody(vw06, @"void\s+StartCalc\s*\(\s*\)"), vw06calc = MethodBody(vw06, @"void\s+CalcBar\s*\(\s*\)");
		Check(Regex.IsMatch(vw06, @"public class _VW_06_POCVWAPSkew : _VolumeProfileFuturesBase\b") && vw06.Contains("public _VW_06_POCVWAPSkew(object _ctx) : base(_ctx)") && vw06.Contains("[IOGMode(IOGMode.Disabled)]"),
			"VW_06 rebuilt in place: class _VW_06_POCVWAPSkew on _VolumeProfileFuturesBase, IOG disabled (spec 31 section 14 item 8)");
		Check(vw06.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "VW_06 sets PortfolioFamily = VW (m-port pm.family)");
		Check(vw06.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(vw06, @"\boptionalCostFloor\(").Count == 1 && !vw06.Contains("requireCostFloor(")
			&& vw06.Contains("m_floorResolved = false;") && Regex.IsMatch(vw06start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "VW_06 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(vw06.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && vw06.Contains("public enum EVw06VwapAnchor { RthLocal, ChartSession }") && !Regex.IsMatch(vw06, @"\[Input\]\s*public\s+ETradeSide\b"),
			"VW_06 uses the nested ESide and EVw06VwapAnchor inputs (no [Input] ETradeSide Side; spec 31 section 8.1)");
		Check(Regex.IsMatch(vw06, @"Side = ESide\.Both; VwapAnchor = EVw06VwapAnchor\.RthLocal;") && vw06.Contains("SkewStartHHMM = 1100;") && vw06.Contains("SkewSigmaLong = 0.5; SkewSigmaShort = 0.5;") && vw06.Contains("PullbackSigmaLong = 0.25; PullbackSigmaShort = 0.25;")
			&& vw06.Contains("StopSigmaLong = 1.5; StopSigmaShort = 1.5;") && vw06.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && vw06.Contains("NewsExitMinutes = 0;") && vw06.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"VW_06 typed inputs with the locked defaults: Both, RthLocal, 11:00, skew 0.5 sigma, pullback 0.25 sigma, stop 1.5 sigma, valid 2 five-minute bars, news off, cut-off 25");
		foreach (string pair in new[] { "SkewSigma", "PullbackSigma", "StopSigma" })
			Check(Regex.IsMatch(vw06, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(vw06, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "VW_06 " + pair + " is a Long / Short input pair (spec 31 section 8.2)");
		Check(Regex.IsMatch(vw06, @"\[Input\]\s*public\s+int\s+EntryValidBarsLong\b") && Regex.IsMatch(vw06, @"\[Input\]\s*public\s+int\s+EntryValidBarsShort\b"), "VW_06 EntryValidBars is a Long / Short input pair (spec 31 section 8.2)");
		Check(!Regex.IsMatch(vw06, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|RangeProfiles\.enabled|RangeProfileAfter\(|\bIsRth\(\)"),
			"VW_06 drops the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, RangeProfiles / RangeProfileAfter, IsRth() and the Data1 ring (lbBar / requireRing)");
		Check(vw06create.Contains("GxOrderPrefix = \"VW06\"; createGxOrders();") && vw06create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"VW06LE\", EOrderAction.Buy))") && vw06create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"VW06SE\", EOrderAction.SellShort))")
			&& Regex.Matches(vw06, @"OrderCreator\.").Count == 2 && vw06.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && vw06.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& vw06.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "VW_06 orders: VW06LE / VW06SE stops through entryOpen(); exits are GX's (VW06LS / VW06LT / VW06LX), the host creates no exit order");
		Check(vw06.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && vw06.Contains("GxConfig.BreakEven = EBreakEven.Off;") && vw06.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && vw06.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& vw06.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);") && vw06.Contains("GxConfig.TrailMode = ETrailMode.None;") && vw06.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && vw06.Contains("GxConfig.FlatByHHMM = -1;")
			&& vw06.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && vw06.Contains("GxConfig.MaxHoldDays = 0;") && vw06.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && vw06.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& vw06.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"VW_06 GX: EntryProvided, SingleTarget in Points = |dev POC - planned entry|, no trail, BE off, FlatByHHMM -1, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, NewsExitMinutes, Data1 bar minutes");
		Check(vw06.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && vw06.Contains("HtfClosedBar(SignalDs, i, out bt, out o, out bh, out bl, out c, out v);") && vw06.Contains("private const int SignalDs = 2;")
			&& vw06create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;") && vw06raw.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."),
			"VW_06 Data2 = 5-minute: closed 5-minute bars through HtfClosedBar(2, ...) (the confirming bar searched by p.confirmTime) and PRICEACTION on Data2; header section 8 says Data2 = 5-minute, Data3 = 1-day");
		int vw06Base = vw06start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(vw06start.Substring(vw06start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal)
			&& vw06start.IndexOf("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;", StringComparison.Ordinal) is int vwPa && vwPa > 0 && vwPa < vw06Base
			&& vw06start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) is int vwDs && vwDs > 0 && vwDs < vw06Base
			&& vw06create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && vw06.Contains("dev = RthProfile();"),
			"VW_06 sizerNeeds first; PRICEACTION on Data2 and the Own RTH developing profile in Create and re-applied before base.StartCalc; the setup reads RthProfile()");
		Check(vw06start.Contains("if (VwapAnchor == EVw06VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }") && vw06start.IndexOf("Vwap1Type = EVwapType.Session;", StringComparison.Ordinal) < vw06Base
			&& Regex.Matches(vw06, @"\bCurrentVwap1\b").Count == 1 && vw06.Contains("if (VwapAnchor == EVw06VwapAnchor.ChartSession) { vwap = CurrentVwap1; sigma = CurrentVwapSigma1; }") && !vw06create.Contains("Vwap1Type"),
			"VW_06 default VWAP is the local RTH accumulator: CurrentVwap1 / Vwap1Type Session only in the ChartSession comparison cell (spec 31 section 3)");
		Check(vw06.Contains("return closeEt > RthOpenEt && closeEt <= rthValueEnd;") && vw06calc.Contains("if (_Vw06Rules.RthValueBar(closeEt, rthEnd)) accumulate(closeEt);") && vw06.Contains("double v = double.IsNaN(volume) || double.IsInfinity(volume) ? 1.0 : Math.Max(1.0, volume);")
			&& vw06.Contains("return Math.Sqrt(Math.Max(0.0, m_sp2v / m_sv - m * m));"), "VW_06 RTH VWAP accumulator on ET close in (09:30, RTH value end], v = max(1, Volume), engine sigma formula");
		int vwReset = vw06calc.IndexOf("newDay(day);", StringComparison.Ordinal), vwAcc = vw06calc.IndexOf("accumulate(closeEt);", StringComparison.Ordinal), vwNews = vw06calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			vwExit = vw06calc.IndexOf("exitBar();", StringComparison.Ordinal), vwGuard = vw06calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), vwFill = vw06calc.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal),
			vwNew5 = vw06calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), vwPend = vw06calc.IndexOf("pendingBar(day, closeEt, new5);", StringComparison.Ordinal), vwSetup = vw06calc.IndexOf("setupBar(day, rthEnd);", StringComparison.Ordinal);
		Check(vwReset > 0 && vwAcc > vwReset && vwNews > vwAcc && vwExit > vwNews && vwGuard > vwExit && vwFill > vwGuard && vwNew5 > vwFill && vwPend > vwNew5 && vwSetup > vwPend,
			"VW_06 intra-bar order (spec 31 section 4): day reset, accumulator, GxMinutesToNews / exitBar, the Data2 guard, the armed && !GxArmed fill check, the new 5-minute flag, the pending resend, then the setup");
		Check(vw06.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && vw06.Contains("if (GxArmed) exitDisarm();") && vw06.Contains("if (q != m_restQty || !GxArmed)")
			&& vw06.Contains("cancelPending(\"hl-broken\"") && vw06.Contains("cancelPending(\"expired\"") && vw06.Contains("_Vw06Rules.Expired(m_day.BarsSinceSend, valid)"),
			"VW_06 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on every cancel and at the day reset, hl-broken and expiry after EntryValidBars 5-minute closes");
		Check(vw06.Contains("logSkip(\"trigger-passed\"") && vw06.Contains("return side > 0 ? close >= trigger : close <= trigger;") && vw06.Contains("_Vw06Rules.TriggerPassed(side, Bars.Close[0], trigger)"), "VW_06 trigger-passed on the current Data1 close at the arm (spec 31 section 4 step 4)");
		Check(vw06.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && vw06.Contains("if (EventBlackout) return \"event-blackout\";") && vw06.Contains("if (newsWindow()) return \"news\";") && vw06.Contains("if (!entryOpen()) return \"entry-cutoff\";")
			&& vw06create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"VW_06 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window, the entry cut-off");
		Check(vw06.Contains("if (!m_day.TryGetSnap(pv.confirmTime, out snap)") && vw06.Contains("_Vw06Rules.FindConfirmBar(") && vw06.Contains("_Vw06Rules.ExtremeInRth(tradingDayKey(pv.extremeTime) == day, extremeEt, rthEnd)"),
			"VW_06 the skew / pullback use the confirmation bar's snapshot, the confirming bar is found by p.confirmTime and the HL extreme must be in the current RTH session (spec 31 G8)");
		int vw06If = vw06.IndexOf("#if !VW06_OFFMC", StringComparison.Ordinal), vw06RulesAt = vw06.IndexOf("internal static class _Vw06Rules", StringComparison.Ordinal), vw06DayAt = vw06.IndexOf("internal sealed class _Vw06Day", StringComparison.Ordinal),
			vw06ClassAt = vw06.IndexOf("public class _VW_06_POCVWAPSkew", StringComparison.Ordinal);
		Check(vw06If > 0 && vw06RulesAt > 0 && vw06RulesAt < vw06If && vw06DayAt > 0 && vw06DayAt < vw06If && vw06ClassAt > vw06If && vw06.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"VW_06 the internal _Vw06Rules / _Vw06Day sit outside #if !VW06_OFFMC and the strategy class inside it (tests/Vw06Tests)");
		Check(Regex.IsMatch(vw06, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(vw06, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(vw06, @"\$"""), "VW_06 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(vw06raw.Contains("// Rules version: specs/strategies/31-vw-06-poc-vwap-skew-pullback.md Rev 1.3") && !vw06raw.Contains("rewritten 2026-11-15") && vw06.Contains("private const string RulesVersion = \"spec31-rev1.3\";"), "VW_06 header and CFG name spec 31 Rev 1.3 (no stale port lines)");
		foreach (string inp in new[] { "Side", "VwapAnchor", "SkewStartHHMM", "SkewSigmaLong", "SkewSigmaShort", "PullbackSigmaLong", "PullbackSigmaShort", "StopSigmaLong", "StopSigmaShort", "EntryValidBarsLong", "EntryValidBarsShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(vw06raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : vw06raw.Substring(hi, Math.Min(1600, vw06raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"VW_06 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// SW-06 full-spec rebuild (spec 33 Rev 1.3, Batch 11 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide (no Gate / EGxPreset ExitMode) and
		// Long / Short pairs, PortfolioFamily = SW, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), SW06LE / SW06SE stop entries through
		// entryOpen() (no hostGate / entryCutoff / sandboxBook / RestingEntry / Data1 ring), GX exits only (SW06LS / LT / LX; no host exit orders), SingleTarget in Points,
		// HoldOvernight as its own statement or FlatBy when no open session remains (B1), M-DAILY on Data2 (DailyConfig.dataStream = 2 in Create and re-applied before
		// base.StartCalc; no 60-minute Data2 and no logMissingData guard), RTH tested by ET close time (IsRthValueBarEt, not IsRth()), the pending-stop lifecycle after
		// exitBar, GxInvalidate cleared when flat, week-crosses-roll through ResetBars, the event calendar on in Create, the roll gate, _Sw06Rules / _Sw06Week outside #if !SW06_OFFMC.
		string sw06raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_SW_06_", StringComparison.Ordinal)));
		string sw06 = Regex.Replace(sw06raw, @"//[^\n]*", "");
		string sw06create = MethodBody(sw06, @"void\s+Create\s*\(\s*\)"), sw06start = MethodBody(sw06, @"void\s+StartCalc\s*\(\s*\)"), sw06calc = MethodBody(sw06, @"void\s+CalcBar\s*\(\s*\)");
		Check(Regex.IsMatch(sw06, @"public class _SW_06_WeeklyIBMon : _VolumeProfileFuturesBase\b") && sw06.Contains("public _SW_06_WeeklyIBMon(object _ctx) : base(_ctx)") && sw06.Contains("[IOGMode(IOGMode.Disabled)]"),
			"SW_06 rebuilt in place: class _SW_06_WeeklyIBMon on _VolumeProfileFuturesBase, IOG disabled (spec 33 section 14 item 10)");
		Check(sw06.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "SW_06 sets PortfolioFamily = SW (m-port pm.family)");
		Check(sw06.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && sw06.Contains("m_floorResolved = false;") && Regex.IsMatch(sw06, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);")
			&& Regex.Matches(sw06, @"optionalCostFloor\(").Count == 1 && !sw06.Contains("requireCostFloor("), "SW_06 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(sw06.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(sw06, @"\[Input\]\s*public\s+ESide\s+Side\b") && !sw06.Contains("EEntryGate") && !sw06.Contains("EGxPreset") && !sw06.Contains("entryGateNeeds") && !sw06.Contains("honorExit("),
			"SW_06 uses the nested ESide input; Gate / ExitMode (EEntryGate, EGxPreset, entryGateNeeds, honorExit) dropped (spec 33 section 12)");
		foreach (string pair in new[] { "Delta60Atr", "EntryValidBars", "TargetRange" })
			Check(Regex.IsMatch(sw06, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Long\b") && Regex.IsMatch(sw06, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Short\b"), "SW_06 Long / Short pair: " + pair + " (spec 33 section 8.2)");
		Check(sw06.Contains("NarrowIbFilter = false; NarrowLookbackWeeks = 20;") && sw06.Contains("Delta60AtrLong = 0.10; Delta60AtrShort = 0.10;") && sw06.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && sw06.Contains("TargetRangeLong = 1.0; TargetRangeShort = 1.0;")
			&& sw06.Contains("NoEntryMinutesBeforeFlat = 25;") && sw06.Contains("NewsExitMinutes = 0;") && sw06.Contains("Side = ESide.Both;"), "SW_06 locked defaults (spec 33 section 8.1 / 14)");
		Check(sw06.Contains("m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"SW06LE\", EOrderAction.Buy));") && sw06.Contains("m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"SW06SE\", EOrderAction.SellShort));")
			&& sw06.Contains("GxOrderPrefix = \"SW06\"; createGxOrders();") && Regex.Matches(sw06, @"OrderCreator\.").Count == 2, "SW_06 orders: SW06LE / SW06SE stop entries, GX SW06 exits only (no host exit orders)");
		Check(sw06.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && sw06.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);") && !sw06.Contains("hostGate(") && !sw06.Contains("entryCutoff(") && !sw06.Contains("sandboxBook(")
			&& !sw06.Contains("RestingEntry") && !sw06.Contains("requireRing(") && !sw06.Contains("ringAgo("), "SW_06 own-entry stops through entryOpen(); no hostGate / entryCutoff / sandboxBook / RestingEntry / Data1 ring");
		Check(sw06create.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;") && Regex.IsMatch(sw06start, @"NeedsDaily = true; DailyConfig\.dataStream = 2;[\s\S]*base\.StartCalc\(\);")
			&& !sw06.Contains("logMissingData(") && !sw06.Contains("IsExist(2)"), "SW_06 M-DAILY on Data2 in Create and re-applied before base.StartCalc; no 60-minute Data2 guard (spec 33 section 2, locked item 3)");
		Check(sw06.Contains("IsRthValueBarEt(et)") && !Regex.IsMatch(sw06, @"\bIsRth\(\)"), "SW_06 RTH bars by ET close time (IsRthValueBarEt), not IsRth() (Batch 6 B1 lesson)");
		Check(sw06.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && sw06.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && sw06.Contains("GxConfig.MaxHoldDays = m_hold;") && sw06.Contains("InstrumentFlatCalendar.Of(p.calendar, d).Closed")
			&& sw06.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && sw06.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && sw06.Contains("GxConfig.BreakEven = EBreakEven.Off;") && sw06.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& sw06.Contains("GxConfig.FlatByHHMM = -1;") && sw06.Contains("mkt.BarMinutes = barMinutes(1);"), "SW_06 GX: HoldOvernight (MaxHoldDays = open sessions left in the week) or FlatBy when none remain (B1), SingleTarget in Points, no break-even, no trail");
		int sw06Exit = sw06calc.IndexOf("exitBar();", StringComparison.Ordinal), sw06Fill = sw06calc.IndexOf("onFill(pos, day);", StringComparison.Ordinal), sw06Guard = sw06calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal),
			sw06Pend = sw06calc.IndexOf("pendingBar(", StringComparison.Ordinal), sw06Inv = sw06calc.IndexOf("if (m_invalid) return;", StringComparison.Ordinal);
		Check(sw06Fill > 0 && sw06Fill < sw06Exit && sw06Guard > sw06Exit && sw06Pend > sw06Guard && sw06Inv > sw06Guard && sw06calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && sw06calc.Contains("GxMinutesToNews = minutesToNews();"),
			"SW_06 intra-bar order: fill (later-day hold re-set) before exitBar, the same-bar fill+exit guard and the pending lifecycle after exitBar, GxInvalidate cleared when flat");
		Check(sw06.Contains("if (q != m_restQty || !GxArmed)") && Regex.Matches(sw06, @"if \(GxArmed\) exitDisarm\(\);").Count >= 2 && sw06.Contains("cancelPending(\"expired\"") && sw06.Contains("cancelPending(\"trigger-passed\"") && sw06.Contains("cancelPending(\"break-roll\"")
			&& sw06.Contains("m_week.Pause();") && sw06.Contains("m_week.Resume() && _Sw06Rules.TriggerPassed("), "SW_06 pending stop: exitPlan again when q != m_restQty || !GxArmed, exitDisarm on cancel, expired / break-roll, the cut-off pause and NB2 trigger-passed on the first resend");
		Check(sw06.Contains("_Sw06Rules.SpansRoll(ResetBars, m_week.FirstBar, cur)") && sw06.Contains("m_week.AddRthBar(dow, Bars.High[0], Bars.Low[0], cur);") && sw06.Contains("int cur = Bars.FullSymbolData.Current;"),
			"SW_06 week-crosses-roll through ResetBars from the week's first RTH value bar (Bars.FullSymbolData numbering, G6 / O3)");
		Check(sw06.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && sw06.Contains("if (EventBlackout) return \"event-blackout\";") && sw06.Contains("if (newsWindow()) return \"news\";")
			&& sw06create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"SW_06 gates: roll window IsRollWindow(day) || rollOn(1), EventBlackout with the calendar on in Create, the NewsExitMinutes window");
		int sw06If = sw06.IndexOf("#if !SW06_OFFMC", StringComparison.Ordinal), sw06RulesAt = sw06.IndexOf("internal static class _Sw06Rules", StringComparison.Ordinal), sw06WeekAt = sw06.IndexOf("internal sealed class _Sw06Week", StringComparison.Ordinal),
			sw06ClassAt = sw06.IndexOf("public class _SW_06_WeeklyIBMon", StringComparison.Ordinal);
		Check(sw06If > 0 && sw06RulesAt > 0 && sw06RulesAt < sw06If && sw06WeekAt > 0 && sw06WeekAt < sw06If && sw06ClassAt > sw06If && sw06.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"SW_06 the internal _Sw06Rules / _Sw06Week sit outside #if !SW06_OFFMC and the strategy class inside it (tests/Sw06Tests)");
		Check(Regex.IsMatch(sw06, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(sw06, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(sw06, @"\$"""), "SW_06 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(sw06raw.Contains("// Rules version: specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md Rev 1.3") && !sw06raw.Contains("rewritten 2026-11-15") && sw06raw.Contains("// Chart: Data1 = 1-minute.\n") && sw06raw.Contains("// Data2 = 1-day (daily ATR20d and ADV20)")
			&& sw06raw.Contains("MaxHoldDays is 2 (Wednesday entry) or 1 (Thursday entry)."), "SW_06 header names spec 33 Rev 1.3, the Data1 / daily Data2 lines and the G8 exit line (no stale port lines)");
		foreach (string inp in new[] { "Side", "NarrowIbFilter", "NarrowLookbackWeeks", "Delta60AtrLong", "Delta60AtrShort", "EntryValidBarsLong", "EntryValidBarsShort", "TargetRangeLong", "TargetRangeShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(sw06raw, @"// Input: " + inp + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : sw06raw.Substring(hi, Math.Min(1600, sw06raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"SW_06 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// A2-32 full-spec rebuild (spec 37 Rev 1.2, Batch 12 PR 2 of 3): rebuilt in place (file and class kept), nested ESide (no Gate / EGxPreset ExitMode /
		// hostGate / entryCutoff / sandboxBook / RestingEntry / sized() / host backstop exits) and the StopAtr / MinTargetR Long / Short pairs, PortfolioFamily = A2,
		// the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), A232LE / A232SE market entries through entryOpen(), GX exits only (A232LS / LT / LX;
		// no host exit orders) with SingleTarget in points at the next component centre, FlatBy -1, component edges from mix.sd, the roll latch of rollResetOn(1)
		// before the tracker feed, the daily series on Data2 (NeedsDaily, DailyConfig.dataStream = 2), the RTH test by ET close (IsRthValueBarEt, not IsRth()),
		// the unfilled-entry disarm after exitBar before any early return, GxInvalidate cleared when flat, the event calendar on in Create, the roll gate.
		string a232raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_32_", StringComparison.Ordinal)));
		string a232f = Regex.Replace(a232raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(a232f, @"public class _A2_32_SigmaMixture : _VolumeProfileFuturesBase\b") && a232f.Contains("public _A2_32_SigmaMixture(object _ctx) : base(_ctx)") && a232f.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_32 rebuilt in place: class _A2_32_SigmaMixture on _VolumeProfileFuturesBase, IOG disabled (spec 37 section 14 item 9)");
		Check(a232f.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "A2_32 sets PortfolioFamily = A2 (m-port pm.family, spec 37 section 6)");
		Check(a232f.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a232f, @"\boptionalCostFloor\(").Count == 1 && !a232f.Contains("requireCostFloor(")
			&& a232f.Contains("m_floorResolved = false;") && Regex.IsMatch(a232f, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_32 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(a232f, @"\[Input\]\s*public\s+ESide\s+Side\b") && a232f.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(a232f, @"\bETradeSide\b") && !a232f.Contains("sideAllows(")
			&& a232f.Contains("Side = ESide.Both;") && a232f.Contains("StopAtrLong = 0.3; StopAtrShort = 0.3;") && a232f.Contains("MinTargetRLong = 1.2; MinTargetRShort = 1.2;") && a232f.Contains("NewsExitMinutes = 0;") && a232f.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"A2_32 nested ESide (default Both) and the locked defaults: stop 0.3 x ATR(14, 30m), MinTargetR 1.2, NewsExitMinutes 0, cut-off 25 (spec 37 section 8.1)");
		foreach (string pair in new[] { "StopAtr", "MinTargetR" })
			Check(Regex.IsMatch(a232f, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(a232f, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "A2_32 " + pair + " is a Long / Short input pair (spec 37 section 8.2)");
		Check(!a232f.Contains("hostGate(") && !a232f.Contains("entryCutoff(") && !a232f.Contains("sandboxBook(") && !a232f.Contains("RestingEntry") && !a232f.Contains("m_resting") && !a232f.Contains("entryGateNeeds(")
			&& !a232f.Contains("EGxPreset") && !a232f.Contains("EEntryGate") && !a232f.Contains("honorExit(") && !a232f.Contains("sized(") && !a232f.Contains("m_lxFlat") && !a232f.Contains("m_sxFlat") && !a232f.Contains("A232FLX") && !a232f.Contains("A232FSX"),
			"A2_32 drops the port's Gate / ExitMode / hostGate / entryCutoff / sandboxBook / RestingEntry / sized() and the host backstop exits A232FLX / A232FSX (spec 37 section 12)");
		Check(a232f.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"A232LE\", EOrderAction.Buy))") && a232f.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"A232SE\", EOrderAction.SellShort))")
			&& a232f.Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && a232f.Contains("(entryOpen() ? m_se : null)?.Send(m_q);") && a232f.Contains("bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }")
			&& a232f.Contains("GxOrderPrefix = \"A232\"; createGxOrders();") && Regex.Matches(a232f, @"OrderCreator\.").Count == 2 && !Regex.IsMatch(a232f, @"""A232[LS][SXTF]1?"""),
			"A2_32 orders: A232LE / A232SE market entries (UserSpecified) through entryOpen(); exits are GX's (A232LS / LT / LX), the host creates no exit order");
		Check(a232f.Contains("m_q = proposeSize(side, entry, structural, widened);") && a232f.Contains("exitPlan(side > 0, entry, structural, m_q, mkt, name)"),
			"A2_32 sizes with the 4-argument proposeSize(side, entry, structuralStop, widenedStop) and plans the q lots (spec 37 section 6, Rev 1.1 B2)");
		Check(a232f.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && a232f.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && a232f.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& a232f.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);") && a232f.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a232f.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& a232f.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && a232f.Contains("GxConfig.FlatByHHMM = -1;") && a232f.Contains("GxConfig.MaxHoldDays = 0;")
			&& a232f.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && a232f.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && a232f.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& a232f.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && !a232f.Contains("ScaleOutThenRunner") && !a232f.Contains("EBreakEven.AfterT1"),
			"A2_32 GX: EntryProvided, SingleTarget in points at the next component centre, no BE / trail, FlatBy -1 (15:55 ET), time stops 0, ExitAtT1, Data1 bar minutes (spec 37 section 5)");
		Check(Regex.Matches(a232f, @"NeedsDaily = true; DailyConfig\.dataStream = 2;").Count == 2 && Regex.IsMatch(a232f, @"NeedsDaily = true; DailyConfig\.dataStream = 2;[^\n]*\n(\s*ProfileStats\.enabled = true;\n)?[^\n]*base\.StartCalc\(\);")
			&& a232f.Contains("ProfileStats.enabled = true;") && a232f.Contains("m_gmm = new _GmmProfileTracker(tickSize());") && !a232f.Contains("logMissingData(") && !a232f.Contains("HtfStreams"),
			"A2_32 daily series on Data2: NeedsDaily = true, DailyConfig.dataStream = 2 in Create and re-applied before base.StartCalc; ProfileStats on; tracker created in StartCalc (spec 37 section 2, G11)");
		Check(a232f.Contains("priorVwap + (mu[i] + sd[i]) * sigmaHat") && a232f.Contains("priorVwap + (mu[i] - sd[i]) * sigmaHat") && a232f.Contains("Centres[i] = priorVwap + mu[i] * sigmaHat;") && a232f.Contains("r.mix.sd"),
			"A2_32 component edges priorVwap + (mu_k +/- sd_k) x sigmaHat from LastSigma.mix, centres priorVwap + mu_k x sigmaHat (spec 37 section 3, section 14 item 1)");
		string a232calc = MethodBody(a232f, @"void\s+CalcBar\s*\(\s*\)");
		int a232Day = a232calc.IndexOf("m_day.Roll(day)", StringComparison.Ordinal), a232Latch = a232calc.IndexOf("m_rollLatch.Observe(rollResetOn(1));", StringComparison.Ordinal),
			a232Feed = a232calc.IndexOf("feedTracker(day);", StringComparison.Ordinal), a232Inv = a232calc.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal),
			a232News = a232calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), a232Ex = a232calc.IndexOf("exitBar();", StringComparison.Ordinal),
			a232Unf = a232calc.IndexOf("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip(\"unfilled\"", StringComparison.Ordinal),
			a232Early = a232calc.IndexOf("if (!counted15 || m_invalid) return;", StringComparison.Ordinal), a232Setup = a232calc.IndexOf("fifteenClose(day, closeEt, Bars.Close[0], pos);", StringComparison.Ordinal);
		Check(a232Day >= 0 && a232Latch > a232Day && a232Feed > a232Latch && a232Inv > a232Feed && a232News > a232Inv && a232Ex > a232News && a232Unf > a232Ex && a232Early > a232Unf && a232Setup > a232Early && !a232calc.Contains("GxInvalidate = true"),
			"A2_32 intra-bar order: day reset, the roll latch (0a), the tracker feed, GxInvalidate cleared when flat, GxMinutesToNews, exitBar, the unfilled-entry disarm before any early return, then the 15-minute setup (spec 37 section 4, Rev 1.2 R1)");
		string a232feed = MethodBody(a232f, @"void\s+feedTracker\s*\(\s*DateTime\s+day\s*\)");
		Check(a232feed.Contains("!s.rthComplete || m_day.Fed") && a232feed.Contains("bool roll = m_rollLatch.TakeForFeed();") && a232feed.Contains("m_gmm.OnSessionClose(day, bars, roll);") && a232feed.Contains("SessionBars(day, true)")
			&& !a232f.Contains("rollOn(1));") && a232feed.IndexOf("bars.Count == 0) return;", StringComparison.Ordinal) < a232feed.IndexOf("TakeForFeed()", StringComparison.Ordinal),
			"A2_32 feeds the tracker at the RTH value end with the latched rollResetOn(1) flag (cleared by the feed), not rollOn(1) (spec 37 section 3, Rev 1.1 B3)");
		Check(a232f.Contains("bool rthBar = IsRthValueBarEt(et);") && !Regex.IsMatch(a232f, @"\bIsRth\(\)") && a232f.Contains("_A232Rules.RthBar(rthBar, closeEt, m_rthStart, _A232Rules.FifteenMinutes)") && a232f.Contains("return rthValueEnd && endEt - TimeSpan.FromMinutes(minutes) >= rthStart;"),
			"A2_32 RTH test by ET close time (IsRthValueBarEt) and the 15-minute start at or after the RTH start, never IsRth() (spec 37 section 2)");
		Check(a232f.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& a232f.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);") && a232f.Contains("return IsRollWindow(day) || rollOn(1);") && a232f.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;")
			&& !a232f.Contains("portfolioArm(") && !Regex.IsMatch(a232f, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"A2_32 event calendar on in Create (T1 -2/+10, no flatten), the NewsExitMinutes window, the roll gate IsRollWindow(day) || rollOn(1), RollDetection Table; no position-size cap");
		foreach (string key in new[] { "warmup", "insufficient-window", "fit-failed", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(a232f.Contains("\"" + key + "\""), "A2_32 logs the " + key + " skip key (spec 37 section 9)");
		Check(a232f.Contains("ID + \" CFG v(\"") && a232f.Contains("floorTicks(") && a232f.Contains("roll(\" + RollDetection") && a232f.Contains("side(\" + Side") && a232f.Contains("ID + \" LEVELS day(\"") && a232f.Contains(" none(\"")
			&& a232f.Contains("ID + \" EXIT side(\"") && a232f.Contains("logSignal(ID, side,") && a232f.Contains("journalArm(name, entry, widened, target, ctx);"),
			"A2_32 logging: CFG (floorTicks, roll, Side), LEVELS (or none(reason)), EXIT and logSignal / journalArm (spec 37 section 9)");
		int a232If = a232f.IndexOf("#if !A232_OFFMC", StringComparison.Ordinal), a232RulesAt = a232f.IndexOf("internal static class _A232Rules", StringComparison.Ordinal), a232LevAt = a232f.IndexOf("internal sealed class _A232Levels", StringComparison.Ordinal),
			a232DayAt = a232f.IndexOf("internal sealed class _A232Day", StringComparison.Ordinal), a232AtrAt = a232f.IndexOf("internal sealed class _A232Atr", StringComparison.Ordinal), a232LatAt = a232f.IndexOf("internal sealed class _A232RollLatch", StringComparison.Ordinal),
			a232ClassAt = a232f.IndexOf("public class _A2_32_SigmaMixture", StringComparison.Ordinal);
		Check(a232If > 0 && a232RulesAt > 0 && a232RulesAt < a232If && a232LevAt > 0 && a232LevAt < a232If && a232DayAt > 0 && a232DayAt < a232If && a232AtrAt > 0 && a232AtrAt < a232If && a232LatAt > 0 && a232LatAt < a232If
			&& a232ClassAt > a232If && a232f.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "A2_32 the internal _A232Rules / _A232Levels / _A232Day / _A232Atr / _A232RollLatch sit outside #if !A232_OFFMC and the strategy class inside it (tests/A232Tests)");
		Check(Regex.IsMatch(a232f, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a232f, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(a232f, @"\$"""), "A2_32 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(a232raw.Contains("// Rules version: specs/strategies/37-a2-32-sigma-mixture-composite-levels.md Rev 1.2") && a232raw.Contains("// Further series: Data2 = 1-day (AdvDataStream).") && !a232raw.Contains("// Further series: Not applicable")
			&& !a232raw.Contains("ScaleOutThenRunner"), "A2_32 header names spec 37 Rev 1.2 and section 8 says Data2 = 1-day (AdvDataStream) (no stale port lines)");
		foreach (string inp in new[] { "Side", "StopAtrLong / StopAtrShort", "MinTargetRLong / MinTargetRShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(a232raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : a232raw.Substring(hi, Math.Min(1600, a232raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"A2_32 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-22 full-spec rebuild (spec 15 Rev 1.2, Batch 5 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide (no ETradeSide Side) and
		// Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS22LE / PS22SE market entries
		// through entryOpen() (no Gate / ExitMode / Cfg / hostGate / entryCutoff), GX exits only (PS22LS / LT / LX; no host exit orders) with SingleTarget in
		// R multiples, FlatByHHMM -1, TimeStopMinutes / MaxHoldDays 0, the event calendar on in Create (I1), the composite warm-up count before Composite() (I2),
		// the roll gate, GxMinutesToNews = minutesToNews() before exitBar, the side-off skip honouring Side, _Ps22Rules / _Ps22Attempt outside #if !PS22_OFFMC.
		string ps22raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_22_", StringComparison.Ordinal)));
		string ps22 = Regex.Replace(ps22raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps22, @"public class _PS_22_LvnEdgeRejection : _VolumeProfileFuturesBase\b") && ps22.Contains("public _PS_22_LvnEdgeRejection(object _ctx) : base(_ctx)") && ps22.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_22 rebuilt in place: class _PS_22_LvnEdgeRejection on _VolumeProfileFuturesBase, IOG disabled (spec 15 section 14 item 7)");
		Check(ps22.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_22 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps22.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps22, @"\boptionalCostFloor\(").Count == 1 && !ps22.Contains("requireCostFloor(")
			&& ps22.Contains("m_floorResolved = false;") && Regex.IsMatch(ps22, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_22 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps22, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps22.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps22, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !ps22.Contains("sideAllows("),
			"PS_22 uses the nested ESide input (no [Input] ETradeSide Side, no sideAllows; spec 15 Rev 1.1 B1)");
		Check(ps22.Contains("if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip(\"side-off\""), "PS_22 honours Side with a side-off skip");
		Check(ps22.Contains("Side = ESide.Both; CompositeSessions = 20; HvnVeto = false;") && ps22.Contains("DeltaTicksLong = 1; DeltaTicksShort = 1;") && ps22.Contains("CloseHalfFracLong = 0.5; CloseHalfFracShort = 0.5;")
			&& ps22.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ps22.Contains("TargetRLong = 1.0; TargetRShort = 1.0;") && ps22.Contains("WindowStartHHMM = 945; WindowEndHHMM = 1500;"),
			"PS_22 typed inputs with the locked defaults: Both, 20 sessions, HvnVeto off, delta 1 tick, upper / lower half, stop buffer 1 tick, TargetR 1.0, window 09:45-15:00");
		foreach (string pair in new[] { "DeltaTicks", "CloseHalfFrac", "StopBufferTicks", "TargetR" })
			Check(Regex.IsMatch(ps22, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps22, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_22 " + pair + " is a Long / Short input pair (spec 15 section 8.2)");
		Check(!Regex.IsMatch(ps22, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(") && !ps22.Contains("Cfg.") && !ps22.Contains("class Ps22Config") && !Regex.IsMatch(ps22, @"\bFlatBy\s*=|\bMaxTradesPerDay\s*="),
			"PS_22 drops the port's Cfg, Gate, ExitMode, FlatBy and MaxTradesPerDay (no hostGate / entryCutoff)");
		Check(ps22.Contains("\"PS22LE\", EOrderAction.Buy") && ps22.Contains("\"PS22SE\", EOrderAction.SellShort") && Regex.Matches(ps22, @"OrderCreator\.").Count == 2 && ps22.Contains("GxOrderPrefix = \"PS22\"; createGxOrders();")
			&& !Regex.IsMatch(ps22, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ps22, @"""PS22(LX|SX|LS|SS|LT|ST)""") && ps22.Contains("(entryOpen() ? m_le : null)?.Send(q);") && ps22.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& ps22.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_22 orders: PS22LE / PS22SE market through entryOpen(); exits are GX's (PS22LS / PS22LT / PS22LX), the host creates no exit order");
		Check(ps22.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps22.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps22.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;") && ps22.Contains("GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;")
			&& ps22.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps22.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps22.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps22.Contains("GxConfig.FlatByHHMM = -1;")
			&& ps22.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && ps22.Contains("GxConfig.MaxHoldDays = 0;") && ps22.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps22.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);")
			&& !ps22.Contains("GxInvalidate"),
			"PS_22 GX: EntryProvided, SingleTarget, FinalTargetUnit RMultiple = TargetRLong / TargetRShort, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStop / MaxHoldDays 0, Data1 bar minutes, GxInvalidate unused");
		string ps22entry = Regex.Match(ps22, @"private void marketEntry\([\s\S]*?private void configureGx\(").Value;
		int ps22Prop = ps22entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), ps22Open = ps22entry.IndexOf("!entryOpen()", StringComparison.Ordinal), ps22Plan = ps22entry.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), ps22Send = ps22entry.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(ps22Prop > 0 && ps22Open > ps22Prop && ps22Plan > ps22Open && ps22Send > ps22Plan && Regex.Matches(ps22entry, @"exitDisarm\(\);").Count >= 2 && ps22.Contains("double entry = m_c5;"),
			"PS_22 checks the sizer (q > 0) and entryOpen() before exitPlan, plans from the qualifying 5-minute close, then sends in the same CalcBar; an entry not sent drops the GX arm (I3)");
		Check(Regex.IsMatch(ps22, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !ps22.Contains("GxMinutesToNews = double.NaN") && ps22.Contains("if (NewsExitMinutes <= 0) return double.NaN;")
			&& ps22.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "PS_22 sets GxMinutesToNews = minutesToNews() before exitBar and tests the NewsExitMinutes window with newsWindow() (PS-25:1069-1074)");
		Check(ps22.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"PS_22 enables the event calendar in Create (tier-1 -2/+10, no flatten; spec 15 Rev 1.1 I1)");
		Check(ps22.Contains("m_completed = migrationProfiles(1, CompositeSessions).Count;") && ps22.Contains("if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); }") && ps22.Contains("comp.crossesRoll")
			&& ps22.Contains("if (completed < sessions) return \"warmup\";") && ps22.Contains("\"no-composite\"") && ps22.Contains("\"composite-crosses-roll\""),
			"PS_22 reads Composite(1, CompositeSessions) only after CompositeSessions completed non-partial Own RTH profiles exist (warmup, no-composite, composite-crosses-roll; spec 15 Rev 1.1 I2)");
		Check(ps22.Contains("return IsRollWindow(day) || rollOn(1);") && ps22.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !ps22.Contains("sandboxBook(") && !ps22.Contains("portfolioArm(") && !Regex.IsMatch(ps22, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"PS_22 roll gate IsRollWindow(day) || rollOn(1); no sandboxBook, no portfolioArm, no position-size cap");
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "hvn-veto", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used" })
			Check(ps22.Contains("\"" + key + "\""), "PS_22 logs the " + key + " skip key (spec 15 section 9)");
		Check(ps22.Contains("ID + \" CFG v(\"") && ps22.Contains("floorTicks(\" + m_floorTicks") && ps22.Contains("roll(\" + RollDetection") && ps22.Contains("compositeSessions(\" + CompositeSessions") && ps22.Contains("hvnVeto(\" + HvnVeto")
			&& ps22.Contains("ID + \" LEVEL day(\"") && ps22.Contains("ID + \" SIGNAL side(\"") && ps22.Contains("ID + \" EXIT side(\"") && ps22.Contains("logSignal(ID, side,"), "PS_22 logging: CFG (floorTicks, roll, CompositeSessions, HvnVeto, Side), LEVEL, SIGNAL, EXIT and logSignal lines");
		int ps22If = ps22.IndexOf("#if !PS22_OFFMC", StringComparison.Ordinal), ps22RulesAt = ps22.IndexOf("internal static class _Ps22Rules", StringComparison.Ordinal), ps22AttAt = ps22.IndexOf("internal sealed class _Ps22Attempt", StringComparison.Ordinal), ps22ClassAt = ps22.IndexOf("public class _PS_22_LvnEdgeRejection", StringComparison.Ordinal);
		Check(ps22If > 0 && ps22RulesAt > 0 && ps22RulesAt < ps22If && ps22AttAt > 0 && ps22AttAt < ps22If && ps22ClassAt > ps22If && ps22.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_22 the internal _Ps22Rules / _Ps22Attempt sit outside #if !PS22_OFFMC and the strategy class inside it (tests/Ps22Tests)");
		Check(Regex.IsMatch(ps22, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps22, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps22, @"\$"""), "PS_22 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(!ps22raw.Contains("GX is not built") && !ps22raw.Contains("GX is specified and not yet in the build") && ps22raw.Contains("// Rules version: specs/strategies/15-ps-22-composite-lvn-edge-rejection.md Rev 1.2"), "PS_22 header names spec 15 Rev 1.2 (no stale 'GX is not built' lines)");
		// A2-46 full-spec rebuild (spec 25 Rev 1.2, Batch 8): rebuilt in place, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1)
		// resolved once per run), A246LE / A246SE market entries through entryOpen(), GX ScaleOutThenRunner (T1 50%, no runner target) held overnight with
		// MaxHoldDays 1, the runner exit through GxInvalidate before exitBar, the Data2 guard after exitBar, the RTH test without IsRth(), ATR5 through HtfClosedBar(2,.
		string a246raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_46_", StringComparison.Ordinal)));
		string a246 = Regex.Replace(a246raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(a246, @"public class _A2_46_VolumeGapCommitment : _VolumeProfileFuturesBase\b") && a246.Contains("public _A2_46_VolumeGapCommitment(object _ctx) : base(_ctx)") && a246.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_46 rebuilt in place: class _A2_46_VolumeGapCommitment on _VolumeProfileFuturesBase, IOG disabled (spec 25 section 14 item 9)");
		Check(a246.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "A2_46 sets PortfolioFamily = PS (spec 25 section 14 item 8)");
		Check(a246.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a246, @"\boptionalCostFloor\(").Count == 1 && !a246.Contains("requireCostFloor(")
			&& a246.Contains("m_floorResolved = false;") && Regex.IsMatch(a246, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && !a246.Contains("floorTicks()"), "A2_46 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw), not on every widen");
		Check(Regex.IsMatch(a246, @"\[Input\]\s*public\s+ESide\s+Side\b") && a246.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(a246, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !a246.Contains("sideAllows(")
			&& a246.Contains("if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip(\"side-off\""), "A2_46 uses the nested ESide input with a side-off skip (spec 25 section 4 step 8)");
		Check(a246.Contains("Side = ESide.Both; CompositeSessions = 10;") && a246.Contains("CommitDepthLong = 0.15; CommitDepthShort = 0.15;") && a246.Contains("GapFloorFracLong = 0.35; GapFloorFracShort = 0.35;") && a246.Contains("GapMinAtrLong = 1.0; GapMinAtrShort = 1.0;")
			&& a246.Contains("StopAtrLong = 0.25; StopAtrShort = 0.25;") && a246.Contains("TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;") && a246.Contains("T1ScalePct = 0.50;") && a246.Contains("WindowStartHHMM = 945; WindowEndHHMM = 1430;") && a246.Contains("NewsExitMinutes = 0;"),
			"A2_46 typed inputs with the locked defaults: Both, 10 sessions, commit 0.15, gap floor 0.35, gap >= 1.0 x ATR30, stop 0.25 x ATR5, T1 offset 1 tick, T1 50%, window 09:45-14:30");
		foreach (string pair in new[] { "CommitDepth", "GapFloorFrac", "GapMinAtr", "StopAtr", "TargetOffsetTicks" })
			Check(Regex.IsMatch(a246, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(a246, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "A2_46 " + pair + " is a Long / Short input pair (spec 25 section 8.2)");
		Check(!Regex.IsMatch(a246, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bMaxHoldSessions\b|\brequireRing\(") && !Regex.IsMatch(a246, @"\[Obsolete"),
			"A2_46 drops the port's Gate, ExitMode, hostGate / entryCutoff, the resting book and the Data1 ring; no MaxHoldSessions input (I12)");
		Check(a246.Contains("\"A246LE\", EOrderAction.Buy") && a246.Contains("\"A246SE\", EOrderAction.SellShort") && Regex.Matches(a246, @"OrderCreator\.").Count == 2 && a246.Contains("GxOrderPrefix = \"A246\"; createGxOrders();")
			&& !Regex.IsMatch(a246, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(a246, @"""A246(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""") && a246.Contains("(entryOpen() ? m_le : null)?.Send(q);") && a246.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& a246.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && Regex.IsMatch(a246, @"\[Input\] public int NoEntryMinutesBeforeFlat \{ get; set; \}") && a246raw.Contains("// Input: NoEntryMinutesBeforeFlat"),
			"A2_46 orders: A246LE / A246SE market through entryOpen() with NoEntryMinutesBeforeFlat declared; exits are GX's (A246LS / A246LT1 / A246LX), the host creates no exit order");
		Check(a246.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && a246.Contains("GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;") && a246.Contains("GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = Math.Abs(t1 - entry);")
			&& a246.Contains("GxConfig.T1ScalePct = T1ScalePct;") && a246.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = 0;") && a246.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;")
			&& a246.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a246.Contains("GxConfig.TrailMode = ETrailMode.None;") && a246.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && !a246.Contains("ESessionExit.FlatBy")
			&& a246.Contains("GxConfig.FlatByHHMM = -1;") && a246.Contains("GxConfig.MaxHoldDays = _A246Rules.MaxHoldDays;") && a246.Contains("public const int MaxHoldDays = 1;") && a246.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& a246.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && a246.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"A2_46 GX: EntryProvided, ScaleOutThenRunner (T1 Points at the far gap edge, T1ScalePct, no final target), ExitAtT1, no BE / trail, HoldOvernight with MaxHoldDays 1 (fixed), FlatByHHMM -1, Data1 bar minutes (spec 25 section 5)");
		Check(a246raw.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).") && a246raw.Contains("// Rules version: specs/strategies/25-a2-46-volume-gap-commitment.md Rev 1.2") && !a246raw.Contains("rewritten 2026-11-15")
			&& Regex.IsMatch(a246raw, @"^// Exit orders:[^\n]*MaxHoldDays is 1\.[^\n]*MaxHoldDays 1 closes it at the next trading session's flat-by cutoff[^\n]*owner decision 2026-11-22: keep holding overnight", RegexOptions.Multiline),
			"A2_46 header: spec 25 Rev 1.2, Data2 = 5-minute, Data3 = 1-day, and the overnight hold (MaxHoldDays 1, owner 2026-11-22) on the // Exit orders: line");
		string a246calc = MethodBody(a246, @"void\s+CalcBar\s*\(\s*\)");
		int aTouch = a246calc.IndexOf("runnerTouch();", StringComparison.Ordinal), aRun = a246calc.IndexOf("if (IsExist(2)) runnerBackInGap();", StringComparison.Ordinal), aNews = a246calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal);
		int aExit = a246calc.IndexOf("exitBar();", StringComparison.Ordinal), aGuard = a246calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), aNew = a246calc.IndexOf("bool new5 = newSignalBar();", StringComparison.Ordinal);
		int aSig = a246calc.IndexOf("signalBar(day);", StringComparison.Ordinal), aHtf = a246calc.IndexOf("HtfClosedBar(2,", StringComparison.Ordinal);
		Check(aTouch > 0 && aRun > aTouch && aNews > aRun && aExit > aNews && aGuard > aExit && aNew > aGuard && aSig > aNew && aHtf < 0 && Regex.Matches(a246calc, @"\bexitBar\(\);").Count == 1 && !a246calc.Contains("Send(") && !a246calc.Contains("exitPlan("),
			"A2_46 intra-bar order (spec 25 section 4, B2 / I3): far-peak touch, runner back-in-gap behind its own IsExist(2), GxMinutesToNews, exitBar, then the Data2 guard, the new 5-minute flag and the signal; exitBar runs before any entry");
		Check(a246.Contains("GxInvalidate = true;") && a246.Contains("else if (GxInvalidate) GxInvalidate = false;") && a246.Contains("RUNNER-BACK-IN-GAP") && a246.Contains("m_run.Freeze(side, g);") && a246.Contains("bool after = TouchTime < data1Time || t5 >= TouchTime;"),
			"A2_46 runner: levels frozen at the entry Send, back-in-gap after the far-peak touch (R3) sets GxInvalidate and logs RUNNER-BACK-IN-GAP; GxInvalidate cleared when flat");
		Check(!Regex.IsMatch(a246, @"\bIsRth\(\)") && a246.Contains("if (!IsRthValueBarEt(et)) return;") && a246.Contains("if (!IsRthValueBarEt(et5full) || !_A246Rules.InWindow(et5, WindowStartHHMM, WindowEndHHMM)) return;"),
			"A2_46 RTH test is IsRthValueBarEt (ET close in (09:30, 16:00]), not IsRth() (spec 25 section 2, Batch 6 B1)");
		Check(Regex.IsMatch(MethodBody(a246, @"double\s+atr5\s*\(\s*\)"), @"HtfClosedBar\(2, k,") && !a246.Contains("averageTrueRange(") && !a246.Contains("blockAtr(") && a246.Contains("time[k] - time[k + 1] == TimeSpan.FromMinutes(Bar5Minutes)") && a246.Contains("m_bars5.Atr30()"),
			"A2_46 ATR5 is the closed-bar HtfClosedBar(2, k) loop with the halt / missing-bar guard and ATR30 comes from clock-aligned 30-minute bars of closed 5-minute bars (spec 25 section 3, I14)");
		Check(a246.Contains("completed = migrationProfiles(1, CompositeSessions).Count;") && a246.Contains("if (completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); }") && a246.Contains("comp.crossesRoll")
			&& a246.Contains("if (completed < sessions) return \"warmup\";") && a246.Contains("\"no-composite\"") && a246.Contains("\"composite-crosses-roll\""),
			"A2_46 reads Composite(1, CompositeSessions) only after CompositeSessions completed non-partial Own RTH profiles exist (warmup, no-composite, composite-crosses-roll; spec 25 section 14 item 1)");
		Check(a246.Contains("_VpHistogram.denseRowsFromLevels(comp.levels, tickSize(), out traded);") && a246.Contains("if (rows.Count == 0) rows = _VpHistogram.rowsFromLevels(comp.levels);") && a246.Contains("rowVol = _VpHistogram.smooth(vols, DEFAULT_SMOOTH_TICKS);")
			&& a246.Contains("if (!(p > lo + Eps && p < hi - Eps)) continue;") && a246.Contains("if (!(rowVol[i] < floor)) return false;"),
			"A2_46 gap row test: the composite's dense rows (sparse fallback, R4), 3-tick smoothed like peakVol, only rows strictly inside the gap edges, strictly below the floor (spec 25 section 4 step 2, B3)");
		Check(Regex.IsMatch(a246, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && a246.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);")
			&& a246.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"A2_46 M-EVENT: calendar enabled in Create (tier-1 -2/+10), GxMinutesToNews before exitBar, newsWindow()");
		Check(a246.Contains("return IsRollWindow(day) || rollOn(1);") && a246.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !a246.Contains("rollSkip()") && !a246.Contains("NeedsDaily = true"),
			"A2_46 roll gate IsRollWindow(day) || rollOn(1), RollDetection Table; M-DAILY not used");
		Check(Regex.IsMatch(a246, @"StartCalc\(\)\s*\{\s*sizerNeeds\(SizerInputs\.Of\(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream\)\);") && a246.Contains("int q = proposeSize(side, entry, structural, widened);")
			&& a246.Contains("throw new ArgumentException(\"_A2_46_VolumeGapCommitment: \" + window);"), "A2_46 sizerNeeds first in StartCalc, proposeSize on the entry path, ArgumentException for an invalid HHMM window (spec 25 section 8.1)");
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "no-gap", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(a246.Contains("\"" + key + "\""), "A2_46 logs the " + key + " skip key (spec 25 section 9)");
		Check(a246.Contains("ID + \" CFG v(\"") && a246.Contains("floorTicks(\" + m_floorTicks") && a246.Contains("roll(\" + RollDetection") && a246.Contains("compositeSessions(\" + CompositeSessions") && a246.Contains("commitDepth(\"") && a246.Contains("gapFloorFrac(\"")
			&& a246.Contains("ID + \" GAP side(\"") && a246.Contains("ID + \" SIGNAL side(\"") && a246.Contains("ID + \" EXIT side(\"") && a246.Contains("logSignal(ID, side,") && a246.Contains("journalArm(name, entry, widened, t1, ctx);"),
			"A2_46 logging: CFG (floorTicks, roll, CompositeSessions, CommitDepth, GapFloorFrac, Side), GAP, SIGNAL, EXIT, journalArm and logSignal (spec 25 section 9)");
		int a246If = a246.IndexOf("#if !A246_OFFMC", StringComparison.Ordinal), a246RulesAt = a246.IndexOf("internal static class _A246Rules", StringComparison.Ordinal), a246ClassAt = a246.IndexOf("public class _A2_46_VolumeGapCommitment", StringComparison.Ordinal);
		Check(a246If > 0 && a246RulesAt > 0 && a246RulesAt < a246If && a246ClassAt > a246If && a246.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "A2_46 the internal _A246Rules compile off-MC (A246_OFFMC hides only the strategy class)");
		Check(Regex.IsMatch(a246, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a246, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(a246, @"\$"""), "A2_46 escapes the colon in TimeSpan formats and uses no interpolated strings");
		// PS-15 full-spec rebuild (spec 26 Rev 1.2, Batch 8 PR 3 of 3): rebuilt in place (file and class kept), typed nested ESide and Long / Short pairs,
		// PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS15LE / PS15SE market entries through entryOpen()
		// (no Gate / ExitMode / hostGate / entryCutoff / sandboxBook), GX exits only (PS15LS / LT / LX) with SingleTarget in Points (far edge - 2 ticks),
		// Data2 5-minute closes and ATR5 read through HtfClosedBar(2, (no averageTrueRange), the IsExist(2) guard after exitBar() and before the first
		// HtfClosedBar(2, call, the RTH test by IsRthValueBarEt (not IsRth()), the composite warm-up count, the event calendar on in Create, the roll gate.
		string ps15raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_15_", StringComparison.Ordinal)));
		string ps15 = Regex.Replace(ps15raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps15, @"public class _PS_15_LVNTraverseAfter : _VolumeProfileFuturesBase\b") && ps15.Contains("public _PS_15_LVNTraverseAfter(object _ctx) : base(_ctx)") && ps15.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_15 rebuilt in place: class _PS_15_LVNTraverseAfter on _VolumeProfileFuturesBase, IOG disabled (spec 26 section 14 item 8)");
		Check(ps15.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_15 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps15.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps15, @"\boptionalCostFloor\(").Count == 1 && !ps15.Contains("requireCostFloor(")
			&& ps15.Contains("m_floorResolved = false;") && Regex.IsMatch(ps15, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && ps15.Contains("_Ps15Rules.Widen(side, entry, structural, m_floorTicks * tick)"),
			"PS_15 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw) and widens with the stored m_floorTicks");
		Check(Regex.IsMatch(ps15, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps15.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps15, @"\[Input\]\s*public\s+ETradeSide\s+Side\b") && !ps15.Contains("sideAllows(")
			&& ps15.Contains("if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip(\"side-off\""), "PS_15 uses the nested ESide input and honours it with a side-off skip");
		Check(ps15.Contains("Side = ESide.Both; CompositeSessions = 5;") && ps15.Contains("LvnWidthAtrLong = 0.5; LvnWidthAtrShort = 0.5;") && ps15.Contains("MidBarsLong = 3; MidBarsShort = 3;")
			&& ps15.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ps15.Contains("TargetOffsetTicksLong = 2; TargetOffsetTicksShort = 2;") && ps15.Contains("NewsExitMinutes = 0;") && ps15.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_15 typed inputs with the locked defaults: Both, 5 sessions, width 0.5 x ATR5, 3 midpoint bars, stop buffer 1 tick, target offset 2 ticks, news exit off, cut-off 25 min");
		foreach (string pair in new[] { "LvnWidthAtr", "MidBars", "StopBufferTicks", "TargetOffsetTicks" })
			Check(Regex.IsMatch(ps15, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps15, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_15 " + pair + " is a Long / Short input pair (spec 26 section 8.2)");
		Check(!Regex.IsMatch(ps15, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\brollSkip\(|\bIsRth\(\)") && !Regex.IsMatch(ps15, @"\[Obsolete"),
			"PS_15 drops the port's Gate, ExitMode, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip and IsRth() (no Obsolete members)");
		Check(ps15.Contains("\"PS15LE\", EOrderAction.Buy") && ps15.Contains("\"PS15SE\", EOrderAction.SellShort") && Regex.Matches(ps15, @"OrderCreator\.").Count == 2 && ps15.Contains("GxOrderPrefix = \"PS15\"; createGxOrders();")
			&& !Regex.IsMatch(ps15, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ps15, @"""PS15(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)""") && ps15.Contains("(entryOpen() ? m_le : null)?.Send(q);") && ps15.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& ps15.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_15 orders: PS15LE / PS15SE market through entryOpen(); exits are GX's (PS15LS / PS15LT / PS15LX), the host creates no exit order");
		Check(ps15.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps15.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps15.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps15.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& ps15.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps15.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps15.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps15.Contains("GxConfig.FlatByHHMM = -1;")
			&& ps15.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && ps15.Contains("GxConfig.MaxHoldDays = 0;") && ps15.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && ps15.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& ps15.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && !ps15.Contains("GxInvalidate"),
			"PS_15 GX: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - planned entry|, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStop / MaxHoldDays 0, ExitAtT1, Data1 bar minutes, GxInvalidate unused");
		string ps15entry = Regex.Match(ps15, @"private void marketEntry\([\s\S]*?private void configureGx\(").Value;
		int ps15Prop = ps15entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), ps15Open = ps15entry.IndexOf("!entryOpen()", StringComparison.Ordinal), ps15Plan = ps15entry.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), ps15Send = ps15entry.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(ps15Prop > 0 && ps15Open > ps15Prop && ps15Plan > ps15Open && ps15Send > ps15Plan && Regex.Matches(ps15entry, @"exitDisarm\(\);").Count >= 2 && ps15.Contains("double entry = m_c5, mid = z.Mid;"),
			"PS_15 checks the sizer (q > 0) and entryOpen() before exitPlan, plans from the 5-minute signal close, then sends in the same CalcBar; an entry not sent drops the GX arm");
		string ps15calc = Regex.Match(ps15, @"protected override void CalcBar\(\)[\s\S]*?private void dropUnfilled\(").Value;
		int ps15Exit = ps15calc.IndexOf("exitBar();", StringComparison.Ordinal), ps15Guard = ps15calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ps15New = ps15calc.IndexOf("bool newBar = newSignalBar();", StringComparison.Ordinal);
		Check(Regex.IsMatch(ps15calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && ps15Exit > 0 && ps15Guard > ps15Exit && ps15New > ps15Guard && Regex.Matches(ps15calc, @"HtfClosedBar\(2,").Count == 0,
			"PS_15 intra-bar order: GxMinutesToNews = minutesToNews(), exitBar(), the IsExist(2) guard, then one new 5-minute bar flag (spec 26 section 4)");
		Check(Regex.Matches(ps15, @"HtfClosedBar\(2, ").Count == 2 && ps15.Contains("HtfStreams = new[] { 2 };") && !ps15.Contains("averageTrueRange(") && ps15.Contains("return _Ps15Rules.Atr(t, h, l, c, n, _Ps15Rules.SignalMinutes);")
			&& ps15.Contains("if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;") && ps15.Contains("(time - prevTime) != TimeSpan.FromMinutes(minutes)"),
			"PS_15 reads the 5-minute closes and ATR5 from Data2 through HtfClosedBar(2, (14 closed true ranges, NaN in warm-up, the halt / missing-bar guard), never averageTrueRange");
		Check(ps15.Contains("m_rth5 = IsRthValueBarEt(ToEastern(t5));") && ps15.Contains("if (!m_st.Sampled && IsRthValueBarEt(ToEastern(Bars.Time[0]))) sampleLevels(day);"),
			"PS_15 tests RTH by the ET close (IsRthValueBarEt), not IsRth(), and samples the levels on the first RTH Data1 bar (09:31 ET; spec 26 I2)");
		Check(Regex.IsMatch(ps15, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !ps15.Contains("GxMinutesToNews = double.NaN") && ps15.Contains("if (NewsExitMinutes <= 0) return double.NaN;")
			&& ps15.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "PS_15 sets GxMinutesToNews = minutesToNews() before exitBar and tests the NewsExitMinutes window with newsWindow() (PS-25:1069-1074)");
		Check(ps15.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"PS_15 enables the event calendar in Create (tier-1 -2/+10, no flatten; spec 26 section 3)");
		Check(ps15.Contains("m_completed = migrationProfiles(1, CompositeSessions).Count;") && ps15.Contains("if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); }") && ps15.Contains("comp.crossesRoll")
			&& ps15.Contains("if (completed < sessions) return \"warmup\";") && ps15.Contains("\"no-composite\"") && ps15.Contains("\"composite-crosses-roll\""),
			"PS_15 reads Composite(1, CompositeSessions) only after CompositeSessions completed non-partial Own RTH profiles exist (warmup, no-composite, composite-crosses-roll)");
		Check(ps15.Contains("return IsRollWindow(day) || rollOn(1);") && ps15.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !ps15.Contains("portfolioArm(") && !Regex.IsMatch(ps15, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts")
			&& !ps15.Contains("NeedsDaily = true"), "PS_15 roll gate IsRollWindow(day) || rollOn(1); no portfolioArm, no position-size cap, M-DAILY off");
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "traverse-expired", "traverse-failed", "through-far-edge", "opening-block", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(ps15.Contains("\"" + key + "\""), "PS_15 logs the " + key + " skip key (spec 26 section 9)");
		Check(ps15.Contains("ID + \" CFG v(\"") && ps15.Contains("floorTicks(\" + m_floorTicks") && ps15.Contains("roll(\" + RollDetection") && ps15.Contains("compositeSessions(\" + CompositeSessions") && ps15.Contains("lvnWidthAtr(\"") && ps15.Contains("side(\" + Side")
			&& ps15.Contains("ID + \" LEVEL day(\"") && ps15.Contains("ID + \" STEP1 side(\"") && ps15.Contains("ID + \" SIGNAL side(\"") && ps15.Contains("ID + \" EXIT side(\"") && ps15.Contains("logSignal(ID, side,"), "PS_15 logging: CFG (floorTicks, roll, CompositeSessions, LvnWidthAtr, Side), LEVEL, STEP1, SIGNAL, EXIT and logSignal lines");
		int ps15If = ps15.IndexOf("#if !PS15_OFFMC", StringComparison.Ordinal), ps15RulesAt = ps15.IndexOf("internal static class _Ps15Rules", StringComparison.Ordinal), ps15DayAt = ps15.IndexOf("internal sealed class _Ps15Day", StringComparison.Ordinal), ps15ClassAt = ps15.IndexOf("public class _PS_15_LVNTraverseAfter", StringComparison.Ordinal);
		Check(ps15If > 0 && ps15RulesAt > 0 && ps15RulesAt < ps15If && ps15DayAt > 0 && ps15DayAt < ps15If && ps15ClassAt > ps15If && ps15.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_15 the internal _Ps15Rules / _Ps15Day sit outside #if !PS15_OFFMC and the strategy class inside it (tests/Ps15Tests)");
		Check(Regex.IsMatch(ps15, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps15, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps15, @"\$"""), "PS_15 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps15raw.Contains("// Rules version: specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md Rev 1.2") && !ps15raw.Contains("rewritten 2026-11-15"), "PS_15 header names spec 26 Rev 1.2 (no stale port lines)");
		foreach (string inp in new[] { "Side", "CompositeSessions", "LvnWidthAtrLong / LvnWidthAtrShort", "MidBarsLong / MidBarsShort", "StopBufferTicksLong / StopBufferTicksShort", "TargetOffsetTicksLong / TargetOffsetTicksShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps15raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps15raw.Substring(hi, Math.Min(1600, ps15raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_15 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-16 full-spec rebuild (spec 28 Rev 1.2, Batch 9 PR 2 of 3): rebuilt in place (file and class kept), typed nested ESide and Long / Short pairs,
		// PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS16LE / PS16SE market entries through entryOpen()
		// (no Gate / ExitMode / hostGate / entryCutoff / sandboxBook / RangeProfiles / lbBar), GX exits only (PS16LS / LT / LX; no host exit orders) with
		// SingleTarget in Points at the developing RTH POC, FlatByHHMM -1, the event calendar on in Create, Data2 read through HtfClosedBar(2, ...) after the
		// IsExist(2) guard that follows exitBar(), ATR5 from the closed Data2 loop (no averageTrueRange), M-TOD Volume with 1-minute buckets, RTH by ET close time
		// (no IsRth()), the composite warm-up count before Composite(), the m_sent next-bar exitDisarm guard, _Ps16Rules / _Ps16ZRing / _Ps16Day outside #if !PS16_OFFMC.
		string ps16raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_16_", StringComparison.Ordinal)));
		string ps16 = Regex.Replace(ps16raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps16, @"public class _PS_16_LVNSlowApproach : _VolumeProfileFuturesBase\b") && ps16.Contains("public _PS_16_LVNSlowApproach(object _ctx) : base(_ctx)") && ps16.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_16 rebuilt in place: class _PS_16_LVNSlowApproach on _VolumeProfileFuturesBase, IOG disabled (spec 28 section 14 item 8)");
		Check(ps16.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_16 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps16.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps16, @"\boptionalCostFloor\(").Count == 1 && !ps16.Contains("requireCostFloor(")
			&& ps16.Contains("m_floorResolved = false;") && Regex.IsMatch(ps16, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_16 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps16, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps16.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(ps16, @"\[Input\]\s*public\s+ETradeSide\s+Side\b"), "PS_16 uses the nested ESide input");
		Check(ps16.Contains("if (_Ps16Rules.SideBlocked(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)) { logSkip(\"side-off\""), "PS_16 honours Side with a side-off skip (after the attempt is spent, I6)");
		Check(ps16.Contains("Side = ESide.Both; CompositeSessions = 5;") && ps16.Contains("LvnWidthAtrLong = 0; LvnWidthAtrShort = 0;") && ps16.Contains("ApproachBars = 6;") && ps16.Contains("SlowRangeAtrLong = 0.7; SlowRangeAtrShort = 0.7;")
			&& ps16.Contains("VolZMaxLong = 0; VolZMaxShort = 0;") && ps16.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ps16.Contains("NewsExitMinutes = 0;") && ps16.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"PS_16 typed inputs with the locked defaults: Both, 5 sessions, width 0, 6 approach bars, slowness 0.7 x ATR5, volume z 0, stop buffer 1 tick, news off, cut-off 25");
		foreach (string pair in new[] { "LvnWidthAtr", "SlowRangeAtr", "VolZMax", "StopBufferTicks" })
			Check(Regex.IsMatch(ps16, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(ps16, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b"), "PS_16 " + pair + " is a Long / Short input pair (spec 28 section 8.2)");
		Check(!Regex.IsMatch(ps16, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\brequireRing\(|\blbBar\(|RangeProfiles\.enabled|\bRangeProfileAfter\(") && !Regex.IsMatch(ps16, @"\[Obsolete"),
			"PS_16 drops the port's Gate, ExitMode, hostGate / entryCutoff, sandboxBook / RestingEntry, RangeProfiles, requireRing / lbBar (spec 28 section 12)");
		Check(ps16.Contains("\"PS16LE\", EOrderAction.Buy") && ps16.Contains("\"PS16SE\", EOrderAction.SellShort") && Regex.Matches(ps16, @"OrderCreator\.").Count == 2 && ps16.Contains("GxOrderPrefix = \"PS16\"; createGxOrders();")
			&& !Regex.IsMatch(ps16, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(ps16, @"""PS16(LX|SX|LS|SS|LT|ST)""") && ps16.Contains("(entryOpen() ? m_le : null)?.Send(q);") && ps16.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& ps16.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "PS_16 orders: PS16LE / PS16SE market through entryOpen(); exits are GX's (PS16LS / PS16LT / PS16LX), the host creates no exit order");
		Check(ps16.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && ps16.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps16.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps16.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);")
			&& ps16.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps16.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps16.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps16.Contains("GxConfig.FlatByHHMM = -1;")
			&& ps16.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && ps16.Contains("GxConfig.MaxHoldDays = 0;") && ps16.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && ps16.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& ps16.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && !ps16.Contains("GxInvalidate"),
			"PS_16 GX: EntryProvided, SingleTarget, FinalTargetUnit Points = |POC - entry|, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStop / MaxHoldDays 0, ExitAtT1, Data1 bar minutes, GxInvalidate unused");
		string ps16entry = Regex.Match(ps16, @"private void marketEntry\([\s\S]*?private void configureGx\(").Value;
		int ps16Prop = ps16entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), ps16Open = ps16entry.IndexOf("!entryOpen()", StringComparison.Ordinal), ps16Plan = ps16entry.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), ps16Send = ps16entry.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(ps16Prop > 0 && ps16Open > ps16Prop && ps16Plan > ps16Open && ps16Send > ps16Plan && Regex.Matches(ps16entry, @"exitDisarm\(\);").Count >= 2 && ps16entry.Contains("m_sent = true;") && ps16.Contains("double entry = m_c5;"),
			"PS_16 checks the sizer (q > 0) and entryOpen() before exitPlan, plans from c0, then sends in the same CalcBar; an entry not sent drops the GX arm; m_sent on send");
		string ps16sig = Regex.Match(ps16, @"private void signalBar\([\s\S]*?private void marketEntry\(").Value;
		int ps16Gate = ps16sig.IndexOf("gateKey(day)", StringComparison.Ordinal), ps16Tgt = ps16sig.IndexOf("\"no-target\"", StringComparison.Ordinal), ps16Stop = ps16sig.IndexOf("\"stop-beyond-entry\"", StringComparison.Ordinal), ps16Spend = ps16sig.IndexOf("m_st.Spend();", StringComparison.Ordinal), ps16Mkt = ps16sig.IndexOf("marketEntry(", StringComparison.Ordinal);
		Check(ps16Spend > 0 && ps16Gate > ps16Spend && ps16Tgt > ps16Gate && ps16Stop > ps16Tgt && ps16Mkt > ps16Stop && ps16sig.Contains("dev.poc"),
			"PS_16 spends the day at the qualifying signal, then side-off, the gates, no-target (developing RTH POC) and stop-beyond-entry, all before marketEntry / exitPlan (spec 28 section 4 steps 8-10)");
		Check(ps16.Contains("if (!m_sent) return;") && ps16.Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "PS_16 m_sent next-bar guard: an unfilled market entry drops the GX arm while flat (I1, PS-19:514)");
		string ps16calc = Regex.Match(ps16, @"protected override void CalcBar\(\)[\s\S]*?\n\t\t\}").Value;
		int ps16Ex = ps16calc.IndexOf("exitBar();", StringComparison.Ordinal), ps16Guard = ps16calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), ps16Push = ps16calc.IndexOf("pushZ();", StringComparison.Ordinal), ps16New = ps16calc.IndexOf("newSignalBar()", StringComparison.Ordinal), ps16Sig = ps16calc.IndexOf("signalBar(day)", StringComparison.Ordinal);
		Check(Regex.IsMatch(ps16calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && ps16Ex > 0 && ps16Guard > ps16Ex && ps16Push > ps16Guard && ps16New > ps16Push && ps16Sig > ps16New,
			"PS_16 intra-bar order: GxMinutesToNews and exitBar, then the IsExist(2) guard, then the TOD z push and the one new-bar flag, then the setup (spec 28 section 4)");
		int ps16FirstHtf = ps16.IndexOf("HtfClosedBar(2,", StringComparison.Ordinal);
		Check(ps16FirstHtf > 0 && !ps16.Contains("averageTrueRange(") && Regex.IsMatch(ps16, @"HtfClosedBar\(2, start \+ k, out t") && ps16.Contains("_Ps16Rules.Contiguous(t, t1)") && ps16.Contains("b.Atr5 = atr5(1);"),
			"PS_16 ATR5 from the closed Data2 loop with the gap / halt rule, as of b1 (no averageTrueRange)");
		Check(ps16.Contains("TodMetrics = ETodMetric.Volume; TodBucketMinutes = 0; TodSessions = 20; TodMinSessions = 10;") && ps16.Contains("tod.Z(ETodMetric.Volume)") && ps16.Contains("_Ps16Rules.RingCapacity("),
			"PS_16 M-TOD Volume with 1-minute buckets in Create, the z ring sized ApproachBars x 5 + 6 (I3)");
		Check(!Regex.IsMatch(ps16, @"\bIsRth\(") && ps16.Contains("closeEt > RthOpen && closeEt <= RthClose"), "PS_16 tests RTH bars by ET close time in (09:30, 16:00], never IsRth()");
		Check(ps16.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& ps16.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && ps16.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "PS_16 enables the event calendar in Create (tier-1 -2/+10, no flatten) and tests the NewsExitMinutes window with newsWindow()");
		Check(ps16.Contains("m_completed = migrationProfiles(1, CompositeSessions).Count;") && ps16.Contains("if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); }") && ps16.Contains("comp.crossesRoll")
			&& ps16.Contains("if (completed < sessions) return \"warmup\";") && ps16.Contains("\"no-composite\"") && ps16.Contains("\"composite-crosses-roll\""),
			"PS_16 reads Composite(1, CompositeSessions) only after CompositeSessions completed non-partial Own RTH profiles exist (warmup, no-composite, composite-crosses-roll)");
		Check(ps16.Contains("return IsRollWindow(day) || rollOn(1);") && ps16.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !ps16.Contains("portfolioArm(") && !Regex.IsMatch(ps16, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"PS_16 roll gate IsRollWindow(day) || rollOn(1); no portfolioArm, no position-size cap");
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "approach-short", "approach-not-outside", "fast-approach", "lvn-retired", "unfilled", "high-volume", "tod-warmup", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(ps16.Contains("\"" + key + "\""), "PS_16 logs the " + key + " skip key (spec 28 section 9)");
		Check(ps16.Contains("ID + \" CFG v(\"") && ps16.Contains("floorTicks(\" + m_floorTicks") && ps16.Contains("roll(\" + RollDetection") && ps16.Contains("compositeSessions(\" + CompositeSessions") && ps16.Contains("tod(Volume, sessions ")
			&& ps16.Contains("ID + \" LEVEL day(\"") && ps16.Contains("candidatesLong(") && ps16.Contains("ID + \" TOUCH \"") && ps16.Contains("ID + \" SIGNAL side(\"") && ps16.Contains("ID + \" EXIT side(\"") && ps16.Contains("logSignal(ID, side,"),
			"PS_16 logging: CFG (floorTicks, roll, CompositeSessions, tod), LEVEL (candidates per side), TOUCH, SIGNAL, EXIT and logSignal lines");
		int ps16If = ps16.IndexOf("#if !PS16_OFFMC", StringComparison.Ordinal), ps16RulesAt = ps16.IndexOf("internal static class _Ps16Rules", StringComparison.Ordinal), ps16DayAt = ps16.IndexOf("internal sealed class _Ps16Day", StringComparison.Ordinal), ps16RingAt = ps16.IndexOf("internal sealed class _Ps16ZRing", StringComparison.Ordinal), ps16ClassAt = ps16.IndexOf("public class _PS_16_LVNSlowApproach", StringComparison.Ordinal);
		Check(ps16If > 0 && ps16RulesAt > 0 && ps16RulesAt < ps16If && ps16DayAt > 0 && ps16DayAt < ps16If && ps16RingAt > 0 && ps16RingAt < ps16If && ps16ClassAt > ps16If && ps16.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_16 the internal _Ps16Rules / _Ps16ZRing / _Ps16Day sit outside #if !PS16_OFFMC and the strategy class inside it (tests/Ps16Tests)");
		Check(Regex.IsMatch(ps16, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps16, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(ps16, @"\$"""), "PS_16 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps16raw.Contains("// Rules version: specs/strategies/28-ps-16-lvn-slow-approach-bounce.md Rev 1.2") && ps16.Contains("private const string RulesVersion = \"spec28-rev1.2\";"), "PS_16 header and CFG name spec 28 Rev 1.2");
		foreach (string inp in new[] { "Side", "CompositeSessions", "LvnWidthAtrLong / LvnWidthAtrShort", "ApproachBars", "SlowRangeAtrLong / SlowRangeAtrShort", "VolZMaxLong / VolZMaxShort", "StopBufferTicksLong / StopBufferTicksShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(ps16raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps16raw.Substring(hi, Math.Min(1600, ps16raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_16 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// A2-11 full-spec rebuild (spec 35 Rev 1.3, Batch 11 PR 3 of 3): rebuilt in place (file and class kept), PortfolioFamily = A2, the no-cost-row Warning once
		// (optionalCostFloor(1) resolved once per run), A211LE / A211SE market entries through entryOpen(), GX exits only (A211LS / LT / LX; no host exit orders,
		// no FlatBy field, no Gate / hostGate / entryCutoff), pdVWAP from a local RTH VWAP accumulator latched at the RTH value end (not the Session VWAP slot),
		// the RTH test by ET close (IsRthValueBarEt, never IsRth()), Data2 15-minute closes through HtfClosedBar(2, ...) after exitBar and the unfilled-entry disarm,
		// the event calendar in Create, GxInvalidate cleared when flat, pd-crosses-roll through ResetBars, _A211Rules / _A211Level / _A211Day outside #if !A211_OFFMC.
		string a211raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_11_", StringComparison.Ordinal)));
		string a211 = Regex.Replace(a211raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(a211, @"public class _A2_11_PriorDayVwap : _VolumeProfileFuturesBase\b") && a211.Contains("public _A2_11_PriorDayVwap(object _ctx) : base(_ctx)") && a211.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_11 rebuilt in place: class _A2_11_PriorDayVwap on _VolumeProfileFuturesBase, IOG disabled (spec 35 section 14 item 9)");
		Check(a211.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "A2_11 sets PortfolioFamily = A2 (m-port pm.family, spec 35 section 6)");
		Check(a211raw.Contains("// Rules version: specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md Rev 1.3") && a211raw.Contains("// Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (AdvDataStream).")
			&& !a211raw.Contains("// Further series: Not applicable"), "A2_11 header: spec 35 Rev 1.3, Data2 = 15-minute, Data3 = 1-day (AdvDataStream) (spec 35 section 12, G9)");
		Check(a211.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && a211.Contains("public enum EAcceptBars { Two, Three }") && a211.Contains("Side = ESide.Both; AcceptBars = EAcceptBars.Two;")
			&& a211.Contains("MinTargetRLong = 1.0; MinTargetRShort = 1.0;") && a211.Contains("NoEntryMinutesBeforeFlat = 25;") && a211.Contains("NewsExitMinutes = 0;"),
			"A2_11 typed nested inputs with the locked defaults: Side Both, AcceptBars Two, MinTargetR 1.0 / 1.0, cut-off 25, news exit off (spec 35 section 8)");
		Check(Regex.IsMatch(a211, @"\[Input\]\s*public\s+double\s+MinTargetRLong\b") && Regex.IsMatch(a211, @"\[Input\]\s*public\s+double\s+MinTargetRShort\b"), "A2_11 MinTargetR is a Long / Short input pair (spec 35 section 8.2)");
		Check(!a211.Contains("EEntryGate") && !a211.Contains("entryGateNeeds") && !a211.Contains("hostGate(") && !a211.Contains("entryCutoff(") && !a211.Contains("EGxPreset") && !a211.Contains("honorExit(")
			&& !Regex.IsMatch(a211, @"\bFlatBy\s*=\s*new\s+TimeSpan") && !a211.Contains("Vwap1Type") && !a211.Contains("CurrentVwap1") && !a211.Contains("IsRth()"),
			"A2_11 drops Gate / entryGateNeeds / ExitMode / honorExit / hostGate / entryCutoff, the FlatBy field (N4), the Session VWAP slot and IsRth() (spec 35 section 12)");
		Check(a211.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a211, @"\boptionalCostFloor\(").Count == 1 && !a211.Contains("requireCostFloor(")
			&& a211.Contains("m_floorResolved = false;") && Regex.IsMatch(a211, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_11 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one no-cost-row Warning, Ettienne 2026-12-20)");
		Check(a211.Contains("\"A211LE\", EOrderAction.Buy") && a211.Contains("\"A211SE\", EOrderAction.SellShort") && Regex.Matches(a211, @"OrderCreator\.").Count == 2 && a211.Contains("GxOrderPrefix = \"A211\"; createGxOrders();")
			&& a211.Contains("if (side > 0) (entryOpen() ? m_le : null)?.Send(q);") && a211.Contains("else (entryOpen() ? m_se : null)?.Send(q);") && a211.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }")
			&& !a211.Contains("m_lx") && !a211.Contains("sendExits(") && !a211.Contains("mustFlatten"),
			"A2_11 orders: A211LE / A211SE market through entryOpen(); exits are GX's (A211LS / LT / LX), no host exit orders (spec 35 section 5)");
		Check(a211.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && a211.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && a211.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& a211.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);") && a211.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a211.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& a211.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && a211.Contains("GxConfig.FlatByHHMM = -1;") && a211.Contains("GxConfig.MaxHoldDays = 0;") && a211.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& a211.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && a211.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && a211.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"A2_11 GX: SingleTarget in points, no BE / trail, FlatByHHMM -1 (15:55 ET), time stops 0, ExitAtT1, Data1 bar minutes, all explicit (spec 35 section 5)");
		string a211Calc = MethodBody(a211, @"void\s+CalcBar\s*\(\s*\)");
		int a211Exit = a211Calc.IndexOf("exitBar();", StringComparison.Ordinal), a211Unf = a211Calc.IndexOf("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm();", StringComparison.Ordinal),
			a211D2 = a211Calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), a211Read = a211Calc.IndexOf("bool new15 = readData2();", StringComparison.Ordinal),
			a211Acc = a211Calc.IndexOf("m_day.AddVwapBar(", StringComparison.Ordinal), a211Latch = a211Calc.IndexOf("latchPd(day);", StringComparison.Ordinal), a211Roll = a211Calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal);
		Check(a211Roll > 0 && a211Acc > a211Roll && a211Latch > a211Acc && a211Exit > a211Latch && a211Unf > a211Exit && a211D2 > a211Unf && a211Read > a211D2
			&& Regex.IsMatch(a211Calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && a211Calc.Contains("else if (GxInvalidate) GxInvalidate = false;"),
			"A2_11 intra-bar order: day reset, VWAP accumulator / pdVWAP latch / 5-minute builder, GxInvalidate cleared when flat, GxMinutesToNews before exitBar, the unfilled-entry disarm, then the Data2 guard and the 15-minute flag (spec 35 section 4)");
		Check(a211Calc.Contains("if (rollOn(1) || rollResetOn(1)) m_day.MarkRoll();") && a211Calc.IndexOf("m_day.MarkRoll();", StringComparison.Ordinal) < a211D2 && a211.Contains("return IsRollWindow(day) || rollOn(1) || m_day.RollSeen;")
			&& a211.Contains("_A211Rules.PdCrossesRoll(ResetBars, m_level.FirstBar, Bars.FullSymbolData.Current)") && a211.Contains("prior.crossesRoll || profileCrossesRoll(prior)") && !a211.Contains("sandboxBook(") && !a211.Contains("portfolioArm("),
			"A2_11 roll gate IsRollWindow(day) || rollOn(1) (latched per day before any early return), pd-crosses-roll through ResetBars (G10a, O3), the prior VAH across a roll through profileCrossesRoll; no sandboxBook, no position-size cap");
		Check(a211Calc.Contains("bool rthBar = IsRthValueBarEt(et);") && a211.Contains("_A211Rules.Rth15(IsRthValueBarEt(et15), et15.TimeOfDay, m_rthStart, _A211Rules.Data2Minutes)") && a211.Contains("HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);"),
			"A2_11 RTH bars by ET close time and the 15-minute start test end - 15 min >= the RTH start (Batch 6 B1, G10b)");
		string a211Start = MethodBody(a211, @"void\s+StartCalc\s*\(\s*\)");
		Check(Regex.IsMatch(a211Start, @"StartCalc\s*\(\s*\)\s*\{\s*sizerNeeds\(SizerInputs\.Of\(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream\)\);") && a211Start.IndexOf("NeedsDaily = false;", StringComparison.Ordinal) < a211Start.IndexOf("base.StartCalc();", StringComparison.Ordinal)
			&& a211Start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) < a211Start.IndexOf("base.StartCalc();", StringComparison.Ordinal) && a211Start.Contains("HtfStreams = new[] { 2 };")
			&& a211.Contains("m_level.Clear(); m_day.Reset();"),
			"A2_11 StartCalc: sizerNeeds first, NeedsDaily = false and Own RTH re-applied before base.StartCalc, HtfStreams Data2, the pdVWAP / day state cleared (spec 35 section 12, G9)");
		Check(a211.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;")
			&& a211.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);") && a211.Contains("public static bool ConsumesAttempt(string key) { return key != \"event-blackout\" && key != \"news\""),
			"A2_11 enables the event calendar in Create (tier-1 -2/+10, no flatten), the newsWindow() test, and an event-blackout / news skip keeps the day's attempt (G11)");
		foreach (string key in new[] { "warmup", "open-not-below", "pd-crosses-roll", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(a211.Contains("\"" + key + "\""), "A2_11 logs the " + key + " skip key (spec 35 section 9)");
		Check(a211.Contains("ID + \" CFG v(\"") && a211.Contains("floorTicks(\" + m_floorTicks") && a211.Contains("roll(\" + RollDetection") && a211.Contains("acceptBars(\" + AcceptBars") && a211.Contains("side(\" + Side")
			&& a211.Contains("ID + \" LEVEL day(\"") && a211.Contains("ID + \" ACCEPT side(\"") && a211.Contains("ID + \" HL side(\"") && a211.Contains("ID + \" SIGNAL side(\"") && a211.Contains("ID + \" EXIT side(\"") && a211.Contains("logSignal(ID, side,"),
			"A2_11 logging: CFG (floorTicks, roll, AcceptBars, Side), LEVEL, ACCEPT, HL, SIGNAL, EXIT and logSignal (spec 35 section 9)");
		int a211If = a211.IndexOf("#if !A211_OFFMC", StringComparison.Ordinal), a211RulesAt = a211.IndexOf("internal static class _A211Rules", StringComparison.Ordinal), a211LevelAt = a211.IndexOf("internal sealed class _A211Level", StringComparison.Ordinal),
			a211DayAt = a211.IndexOf("internal sealed class _A211Day", StringComparison.Ordinal), a211ClassAt = a211.IndexOf("public class _A2_11_PriorDayVwap", StringComparison.Ordinal);
		Check(a211If > 0 && a211RulesAt > 0 && a211RulesAt < a211If && a211LevelAt > 0 && a211LevelAt < a211If && a211DayAt > 0 && a211DayAt < a211If && a211ClassAt > a211If && a211.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"A2_11 the internal _A211Rules / _A211Level / _A211Day compile off-MC (A211_OFFMC hides only the strategy class)");
		Check(Regex.IsMatch(a211, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a211, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(a211, @"\$"""), "A2_11 escapes the colon in TimeSpan hh:mm formats and uses no C# 6 interpolation");
		// A2-30 full-spec rebuild (spec 36 Rev 1.2, Batch 12 PR 1 of 3): rebuilt in place (file and class kept), typed nested ESide and Long / Short pairs,
		// PortfolioFamily = A2, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), A230LE / A230SE market entries through entryOpen(),
		// GX exits only (A230LS / SS, LT1 / ST1, LT / ST, LX / SX, LF / SF; no host exit orders, sendExits, mustFlatten or FlatBy), ScaleOutThenRunner with T1
		// and the final target in Points, FlatByHHMM -1, the back-inside exit through GxInvalidate (cleared when flat), M-DAILY from Data3 (atrLength 14),
		// the event calendar on in Create, Data2 read through HtfClosedBar(2, ...) after the IsExist(2) guard that follows exitBar() and the unfilled-entry
		// disarm, m_slopes.Clear() in StartCalc, the no-RTH keying, RTH by ET close time (no IsRth()), and _A230Rules / _A230Entropy / _A230Atr30 / _A230Day
		// outside #if !A230_OFFMC.
		string a230raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_30_", StringComparison.Ordinal)));
		string a230 = Regex.Replace(a230raw, @"//[^\n]*", "");
		int a230If = a230.IndexOf("#if !A230_OFFMC", StringComparison.Ordinal), a230ClassAt = a230.IndexOf("public class _A2_30_RisingEntropy", StringComparison.Ordinal);
		bool a230Pure = true;
		foreach (string pc in new[] { "internal static class _A230Rules", "internal sealed class _A230Entropy", "internal sealed class _A230Atr30", "internal sealed class _A230Day" })
		{ int at = a230.IndexOf(pc, StringComparison.Ordinal); if (at < 0 || at > a230If) a230Pure = false; }
		Check(a230If > 0 && a230Pure && a230ClassAt > a230If && a230.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"A2_30 the internal _A230Rules / _A230Entropy / _A230Atr30 / _A230Day sit outside #if !A230_OFFMC and the strategy class inside it (tests/A230Tests)");
		Check(Regex.IsMatch(a230, @"public class _A2_30_RisingEntropy : _VolumeProfileFuturesBase\b") && a230.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_30 rebuilt in place: class _A2_30_RisingEntropy on _VolumeProfileFuturesBase, IOG disabled (spec 36 section 14 item 9)");
		Check(a230.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "A2_30 sets PortfolioFamily = A2 (m-port pm.family)");
		Check(a230.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a230, @"\boptionalCostFloor\(").Count == 1 && !a230.Contains("requireCostFloor(")
			&& a230.Contains("m_floorResolved = false;") && Regex.IsMatch(a230, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_30 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(a230, @"\[Input\]\s*public\s+ESide\s+Side\b") && a230.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && a230.Contains("Side = ESide.Both;"), "A2_30 uses the nested ESide input, default Both");
		foreach (string pair in new[] { "StopInsideFrac", "StopCapAtr", "T1RangeFrac", "TargetRange" })
			Check(Regex.IsMatch(a230, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(a230, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "A2_30 " + pair + " is a Long / Short input pair (spec 36 section 8.2)");
		Check(a230.Contains("BalanceAtrMult = 1.2; AlertWindowMinutes = 60;") && a230.Contains("StopInsideFracLong = 0.25; StopInsideFracShort = 0.25;") && a230.Contains("StopCapAtrLong = 1.0; StopCapAtrShort = 1.0;")
			&& a230.Contains("T1RangeFracLong = 0.5; T1RangeFracShort = 0.5;") && a230.Contains("TargetRangeLong = 1.0; TargetRangeShort = 1.0;") && a230.Contains("NewsExitMinutes = 0;") && a230.Contains("NoEntryMinutesBeforeFlat = 25;"),
			"A2_30 typed inputs with the locked defaults: Both, 1.2, 60, 0.25, 1.0, 0.5, 1.0, news off, cut-off 25");
		Check(a230.Contains("\"A230LE\"") && a230.Contains("\"A230SE\"") && a230.Contains("GxOrderPrefix = \"A230\"; createGxOrders();") && a230.Contains("(entryOpen() ? m_le : null)?.Send(q)") && a230.Contains("(entryOpen() ? m_se : null)?.Send(q)")
			&& a230.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !a230.Contains("sendExits") && !a230.Contains("mustFlatten()") && !a230.Contains("flatByEarlyCloseDue")
			&& !Regex.IsMatch(a230, @"\bFlatBy\s*=") && !Regex.IsMatch(a230, @"\bm_lx\b|\bm_sx\b|\bm_lxStp\b|\bm_sxStp\b|\bm_lxLmt\b|\bm_sxLmt\b|\bm_rest"),
			"A2_30 orders: A230LE / A230SE market through entryOpen(); exits are GX's (A230LS / LT1 / LT / LX / LF), no host exit orders, sendExits, mustFlatten, flatByEarlyCloseDue, FlatBy or m_rest* fields");
		Check(a230.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && a230.Contains("GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;")
			&& a230.Contains("GxConfig.T1Unit = ETriggerUnit.Points;") && a230.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && a230.Contains("GxConfig.T1ScalePct = _A230Rules.T1Scale;")
			&& a230.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a230.Contains("GxConfig.TrailMode = ETrailMode.None;") && a230.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && a230.Contains("GxConfig.FlatByHHMM = -1;")
			&& a230.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && a230.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && a230.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"A2_30 GX: EntryProvided, ScaleOutThenRunner (SingleTarget fallback, G8), T1 / final target in Points, T1ScalePct 0.5, no BE / trail, FlatByHHMM -1 (15:55 ET), ExitAtT1, Data1 bar minutes");
		string a230Calc = MethodBody(a230, @"void\s+CalcBar\s*\(\s*\)");
		int a230Back = a230Calc.IndexOf("backInside(", StringComparison.Ordinal), a230Clear = a230Calc.IndexOf("if (pos == 0 && GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal), a230News = a230Calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			a230Exit = a230Calc.IndexOf("exitBar();", StringComparison.Ordinal), a230Drop = a230Calc.IndexOf("dropUnfilled();", StringComparison.Ordinal), a230Guard = a230Calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal),
			a230Fresh = a230Calc.IndexOf("bool fresh = newSignalBar();", StringComparison.Ordinal), a230Sig = a230Calc.IndexOf("signalBar(day, rthEnd)", StringComparison.Ordinal), a230Sample = a230Calc.IndexOf("sample(day, et)", StringComparison.Ordinal);
		Check(a230Sample >= 0 && a230Sample < a230Back && a230Back < a230Clear && a230Clear < a230News && a230News < a230Exit && a230Exit < a230Drop && a230Drop < a230Guard && a230Guard < a230Fresh && a230Fresh < a230Sig,
			"A2_30 intra-bar order: entropy sample, back-inside check, GxInvalidate cleared when flat, GxMinutesToNews, exitBar, unfilled disarm, the IsExist(2) guard, the new 5-minute bar, the setup (spec 36 section 4)");
		Check(a230.Contains("if (!m_sent) return;") && a230.Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "A2_30 m_sent next-bar guard: an unfilled market entry drops the GX arm while flat");
		Check(a230.Contains("HtfClosedBar(2,") && a230.Contains("GxInvalidate = true;"), "A2_30 reads closed Data2 bars (HtfClosedBar(2, ...)) and exits on a 5-minute close back inside through GxInvalidate");
		Check(a230.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 14; DailyConfig.atrRestartOnRoll = false;") && a230.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrRestartOnRoll = false; DailyConfig.atrLength = 14;")
			&& a230.Contains("DailyContext.Atr20d"), "A2_30 M-DAILY from Data3, atrLength 14, atrRestartOnRoll false, in Create and re-applied in StartCalc");
		Check(a230.Contains("EventConfig.enabled = true;") && a230.Contains("EventConfig.blackoutTier = EEventTier.T1;") && a230.Contains("private bool newsWindow()"), "A2_30 enables the event calendar in Create (tier-1 -2/+10) and tests the NewsExitMinutes window with newsWindow()");
		Check(!Regex.IsMatch(a230, @"\bIsRth\(") && a230.Contains("closeEt > RthOpen && closeEt <= rthEnd"), "A2_30 tests RTH bars by ET close time, never IsRth()");
		Check(a230.Contains("IsRollWindow(day) || rollOn(1)") && a230.Contains("_A230Rules.CrossesRoll(m_balFirstBar, Bars.FullSymbolData.Current, ResetBars)"), "A2_30 roll gate IsRollWindow(day) || rollOn(1); balance-crosses-roll through ResetBars");
		string a230Start = MethodBody(a230, @"void\s+StartCalc\s*\(\s*\)").Trim(); int a230Brace = a230Start.IndexOf('{'); if (a230Brace >= 0) a230Start = a230Start.Substring(a230Brace + 1).TrimStart();
		Check(a230Start.StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "A2_30 StartCalc: sizerNeeds is the first statement");
		Check(Regex.IsMatch(a230, @"if \(IsNoRthDay\(day\)\) m_hi = m_lo = double\.NaN; else remember\(\);"), "A2_30 keeps the no-RTH keying (a no-RTH Globex date clears the balance)");
		Check(Regex.IsMatch(a230, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a230, @"\$""") && !a230.Contains("[Obsolete") && !a230.Contains("Enum.Parse"), "A2_30 escapes the colon in TimeSpan formats; no interpolated strings, Obsolete members or Enum.Parse");
		Check(a230raw.Contains("// Rules version: specs/strategies/36-a2-30-rising-entropy-balance-break.md Rev 1.2") && a230.Contains("private const string RulesVersion = \"spec36-rev1.2\";")
			&& a230raw.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (daily ATR14 and ADV20, AdvDataStream)."), "A2_30 header and CFG name spec 36 Rev 1.2; header section 8 names Data3");
		foreach (string key in new[] { "warmup", "not-balance", "not-inside-1030", "balance-crosses-roll", "stop-beyond-entry", "target-passed", "no-target", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(a230.Contains("\"" + key + "\""), "A2_30 logs the " + key + " skip key (spec 36 section 9)");
		foreach (string inp in new[] { "Side", "BalanceAtrMult", "AlertWindowMinutes", "StopInsideFracLong / StopInsideFracShort", "StopCapAtrLong / StopCapAtrShort", "T1RangeFracLong / T1RangeFracShort", "TargetRangeLong / TargetRangeShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(a230raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : a230raw.Substring(hi, Math.Min(1600, a230raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"A2_30 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-07 full-spec rebuild (spec 10 Rev 1.4, Batch 3): typed nested inputs and Long / Short pairs, PortfolioFamily = PS, the no-cost-row Warning once
		// (optionalCostFloor(1) resolved once per run), distinct stop entry order names, GX SingleTarget in R multiples / EX-05 trail with BreakEven Off in every
		// cell, the 11:30 time stop through GxInvalidate (no host PS07LX / PS07SX, FlatByHHMM never 1130), the pending-stop lifecycle, the 20-session ring,
		// the roll gate IsRollWindow(day) || rollOn(1), GxMinutesToNews = minutesToNews() before exitBar, and _Ps07Rules outside #if !PS07_OFFMC.
		string ps07 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_07_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(ps07.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_07 sets PortfolioFamily = PS (m-port pm.family)");
		Check(ps07.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps07, @"\boptionalCostFloor\(").Count == 1 && !ps07.Contains("requireCostFloor(")
			&& ps07.Contains("m_floorResolved = false;") && Regex.IsMatch(ps07, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_07 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(ps07, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(ps07, @"\[Input\]\s*public\s+EPs07Exit\s+ExitMode\b")
			&& ps07.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && ps07.Contains("public enum EPs07Exit { R1, R15, Trail }")
			&& ps07.Contains("Side = ESide.Both; ExitMode = EPs07Exit.R15;") && ps07.Contains("EntryValidUntilHHMM = 1130; TimeStopHHMM = 1130;") && !Regex.IsMatch(ps07, @"\bTargetMode\s*\{"),
			"PS_07 uses the spec's typed nested inputs; defaults Both, ExitMode R15, entry valid until and time stop 11:30 ET");
		foreach (string pair in new[] { "DriveMult", "OpenExtremePct", "PullbackPct" })
			Check(Regex.IsMatch(ps07, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(ps07, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b") && Regex.IsMatch(ps07, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "PS_07 " + pair + " is a Long / Short input pair with equal defaults (spec 10 section 8.2)");
		Check(ps07.Contains("\"PS07LE\", EOrderAction.Buy") && ps07.Contains("\"PS07SE\", EOrderAction.SellShort") && ps07.Contains("m_leStp = OrderCreator.Stop(") && ps07.Contains("GxOrderPrefix = \"PS07\"; createGxOrders();")
			&& !Regex.IsMatch(ps07, @"EOrderAction\.(Sell|BuyToCover)\b") && !ps07.Contains("\"PS07LX\"") && !ps07.Contains("\"PS07SX\"") && !ps07.Contains("OrderCreator.MarketNextBar("),
			"PS_07 order names: PS07LE / PS07SE stop entries only; exits are GX's (PS07LS / LT / LX), the host creates no exit order");
		Check(ps07.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps07.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;") && ps07.Contains("GxConfig.FinalTargetValue = targetR();")
			&& ps07.Contains("ExitMode == EPs07Exit.R1 ? _Ps07Rules.TargetR1 : ExitMode == EPs07Exit.R15 ? _Ps07Rules.TargetR15 : double.NaN") && Regex.Matches(ps07, @"GxConfig\.BreakEven = EBreakEven\.Off;").Count == 1 && !Regex.IsMatch(ps07, @"GxConfig\.BreakEven = EBreakEven\.(?!Off)")
			&& ps07.Contains("GxConfig.TargetMode = ETargetMode.None;") && ps07.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;")
			&& ps07.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps07.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);") && !Regex.IsMatch(ps07, @"FlatByHHMM\s*=\s*1130")
			&& ps07.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && ps07.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"PS_07 GX: R1 / R15 SingleTarget in R multiples, Trail = no target + BarExtreme, BreakEven Off in every cell, flat by 15:55 ET (never 1130), Data1 bar minutes");
		Check(ps07.Contains("GxInvalidate = true; m_timeStopped = true;") && ps07.Contains("_Ps07Rules.TimeStopDue(et, TimeStopHHMM)") && ps07.Contains("else if (GxInvalidate) GxInvalidate = false;"), "PS_07 11:30 ET time stop: GxInvalidate = true on the first closed Data1 bar at or after TimeStopHHMM, cleared when flat (B1)");
		Check(ps07.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;") && ps07.Contains("if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }")
			&& ps07.Contains("_Ps07Rules.Ex05Pivot(m_side, !pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)") && ps07.Contains("GxTrailLow = lo; GxTrailHigh = hi;"), "PS_07 EX-05 trail: +/- infinity at exitPlan, NaN guard in position, raw pivot price only after the fill (I5)");
		Check(Regex.IsMatch(ps07, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !ps07.Contains("GxMinutesToNews = double.NaN") && ps07.Contains("if (NewsExitMinutes <= 0) return double.NaN;"), "PS_07 sets GxMinutesToNews = minutesToNews() before exitBar (R2)");
		Check(ps07.Contains("return IsRollWindow(day) || rollOn(1);") && !ps07.Contains("sandboxBook(") && !ps07.Contains("RestingEntry") && !ps07.Contains("sendExits") && !ps07.Contains("TodMetrics"), "PS_07 roll gate IsRollWindow(day) || rollOn(1); no sandboxBook / RestingEntry, no local sendExits, no M-TOD");
		Check(ps07.Contains("if (m_armed && !GxArmed) {") && ps07.Contains("if (q != m_restQty || !GxArmed)") && ps07.Contains("if (GxArmed) exitDisarm();") && ps07.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ps07.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& ps07.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal) < ps07.IndexOf("pendingBar(day, et);", StringComparison.Ordinal), "PS_07 pending stop: armed && !GxArmed fill check first, exitPlan again when q != m_restQty || !GxArmed (R1), exitDisarm on cancel");
		Check(ps07.Contains("private readonly _Ps07RangeRing m_ring = new _Ps07RangeRing();") && ps07.Contains("public const int RingSessions = 20;") && Regex.IsMatch(ps07, @"_Ps07Rules\.Classify\([^;]*\);\s*m_ring\.Add\(range\);"), "PS_07 20-session 09:30-09:45 high-low ring: today's range stored after the test (section 14 item 4)");
		Check(ps07.Contains("PriceActionConfig.dataStream = 2;") && !ps07.Contains("portfolioArm(") && !Regex.IsMatch(ps07, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"), "PS_07 5-minute Data2 pivots; no portfolioArm, no position-size cap");
		int ps07If = ps07.IndexOf("#if !PS07_OFFMC", StringComparison.Ordinal), ps07RulesAt = ps07.IndexOf("internal static class _Ps07Rules", StringComparison.Ordinal), ps07DayAt = ps07.IndexOf("internal sealed class _Ps07Day", StringComparison.Ordinal), ps07ClassAt = ps07.IndexOf("public class _PS_07_OpenDrive", StringComparison.Ordinal);
		Check(ps07If > 0 && ps07RulesAt > 0 && ps07RulesAt < ps07If && ps07DayAt > 0 && ps07DayAt < ps07If && ps07ClassAt > ps07If && ps07.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_07 the internal _Ps07Rules / _Ps07RangeRing / _Ps07Day sit outside #if !PS07_OFFMC and the strategy class inside it");
		Check(Regex.IsMatch(ps07, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps07, @"\.ToString\(\s*""[hH]{2}:mm"), "PS_07 escapes the colon in TimeSpan formats");
		// A2-12 full-spec rebuild (spec 12 Rev 1.4, Batch 4 PR 1 of 3): in place; typed nested ESide / EA212VwapAnchor and Long / Short pairs, PortfolioFamily = VW,
		// the no-cost-row Warning once, market entries A212LE / A212SE only (GX owns A212LS / SS / LX / SX), the VWAP-cross exit through GxInvalidate,
		// flat by 15:55 ET, the RTH sVWAP / sTWAP / RTH-only ATR30 in _A212Rules outside #if !A212_OFFMC, no Data2 requirement.
		string a212 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_12_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(a212.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "A2_12 sets PortfolioFamily = VW (m-port pm.family; catalogue family VW)");
		Check(a212.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a212, @"optionalCostFloor\(").Count == 1 && !a212.Contains("requireCostFloor(")
			&& a212.Contains("m_floorResolved = false;") && Regex.IsMatch(a212, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_12 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(a212, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(a212, @"\[Input\]\s*public\s+EA212VwapAnchor\s+VwapAnchor\b") && Regex.IsMatch(a212, @"\[Input\]\s*public\s+bool\s+VwapCrossExit\b")
			&& a212.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && a212.Contains("public enum EA212VwapAnchor { RthLocal, ChartSession }")
			&& a212.Contains("Side = ESide.Both; VwapAnchor = EA212VwapAnchor.RthLocal; VwapCrossExit = true;") && a212.Contains("DecisionHHMM = 1100; AtrLength = 14;") && !a212.Contains("EDeltaMin"),
			"A2_12 uses the spec's typed nested inputs; defaults Both, RthLocal, VWAP-cross exit on, decision 11:00 ET, AtrLength 14 (the port's EDeltaMin is gone)");
		foreach (string pair in new[] { "DeltaMin", "StopAtr" })
			Check(Regex.IsMatch(a212, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(a212, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b") && Regex.IsMatch(a212, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "A2_12 " + pair + " is a Long / Short input pair with equal defaults (spec 12 section 8.2)");
		Check(a212.Contains("\"A212LE\", EOrderAction.Buy") && a212.Contains("\"A212SE\", EOrderAction.SellShort") && Regex.Matches(a212, @"OrderCreator\.").Count == 2 && Regex.Matches(a212, @"Contracts\.UserSpecified").Count == 2
			&& !a212.Contains("\"A212LX\"") && !a212.Contains("\"A212SX\"") && !a212.Contains("\"A212LS\"") && !a212.Contains("\"A212SS\"") && !Regex.IsMatch(a212, @"EOrderAction\.(Sell|BuyToCover)\b")
			&& a212.Contains("GxOrderPrefix = \"A212\"; createGxOrders();") && !a212.Contains("sendExits") && !a212.Contains("mustFlatten()"),
			"A2_12 order names: A212LE / A212SE market entries only; exits are GX's (A212LS / SS / LX / SX), the host creates no exit order and has no local sendExits / mustFlatten");
		string a212Gx = a212.Substring(Math.Max(0, a212.IndexOf("private void configureGx()", StringComparison.Ordinal)));
		Check(a212Gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && a212Gx.Contains("GxConfig.TargetMode = ETargetMode.None;") && a212Gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;")
			&& a212Gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a212Gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && a212Gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;")
			&& a212Gx.Contains("GxConfig.TimeStopBars = 0;") && a212Gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && !Regex.IsMatch(a212, @"GxConfig\.FlatByHHMM\s*=") && a212.Contains("mkt.BarMinutes = barMinutes(1);"),
			"A2_12 GX: EntryProvided stop, no target, BreakEven Off, no trail, flat by 15:55 ET (FlatByHHMM default), NewsExitMinutes, BarMinutes = Data1");
		Check(a212.Contains("GxInvalidate = true; m_crossed = true;") && a212.Contains("_A212Rules.VwapCrossDue(m_side, close, vw, _A212Rules.InRth(et) && _A212Rules.BucketEnd(etClose))") && a212.Contains("else if (GxInvalidate) GxInvalidate = false;")
			&& a212.Contains("return gxReason == \"INVALIDATE\" ? \"VWAP-CROSS\" : gxReason;"), "A2_12 VWAP-cross exit: GxInvalidate on a bucket-ending RTH bar whose close is across sVWAP, cleared when flat, logged as VWAP-CROSS");
		Check(Regex.IsMatch(a212, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && !a212.Contains("GxMinutesToNews = double.NaN") && a212.Contains("if (NewsExitMinutes <= 0) return double.NaN;"), "A2_12 sets GxMinutesToNews = minutesToNews() before exitBar (R2)");
		Check(a212.Contains("return IsRollWindow(day) || rollOn(1);") && !a212.Contains("sandboxBook(") && !a212.Contains("RestingEntry") && !a212.Contains("portfolioArm(") && !Regex.IsMatch(a212, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"),
			"A2_12 roll gate IsRollWindow(day) || rollOn(1); no sandboxBook / RestingEntry / portfolioArm, no position-size cap");
		Check(!a212.Contains("IsExist(2)") && !a212.Contains("logMissingData(") && !a212.Contains("BarsOfData(2)") && !a212.Contains("Vw01RthVwapAccumulator") && a212.Contains("internal sealed class A212RthVwapAccumulator"),
			"A2_12 needs no Data2 (locked item 6) and keeps its own A212RthVwapAccumulator (no VW-01 reference, I4)");
		Check(a212.Contains("double w = volume > 0 ? volume : ticks > 0 ? ticks : 0;") && a212.Contains("_A212Rules.Accumulate(m_st, m_atr30, etClose, Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.VolumeValue, Bars.TicksValue);") && a212.Contains("return closeEt > RthFrom && closeEt <= RthEnd;")
			&& a212.Contains("return !decided && InRth(closeEt);") && a212.Contains("day.Bar(et, high, low, close, volume, ticks);") && a212.Contains("atr30.Add(closeEt, high, low, close);") && a212.Contains("DateTime t = closeEt.AddMinutes(-1);"),
			"A2_12 sVWAP (Ticks fallback) through 16:00 ET and sTWAP through the decision bar on ET close time > 09:30; ATR30 buckets on RTH-only bars keyed on close time - 1 minute (I1-I3, R1, item 8)");
		Check(a212.Contains("public bool Roll(DateTime day)") && a212.Contains("public void Reset() { Day = DateTime.MinValue; Vwap.Reset(); TwapSum = 0; TwapN = 0; Decided = false; }") && Regex.Matches(a212, @"m_atr30\.Clear\(").Count == 1
			&& a212.Contains("m_st.Reset(); m_atr30.Clear(AtrLength);"), "A2_12 resets only sVWAP / sTWAP / the decision daily; the ATR30 buckets are cleared once per run in StartCalc (carried across sessions, B2)");
		int a212If = a212.IndexOf("#if !A212_OFFMC", StringComparison.Ordinal), a212RulesAt = a212.IndexOf("internal static class _A212Rules", StringComparison.Ordinal), a212DayAt = a212.IndexOf("internal sealed class _A212Day", StringComparison.Ordinal), a212ClassAt = a212.IndexOf("public class _A2_12_VwapTwapDivergence", StringComparison.Ordinal);
		Check(a212If > 0 && a212RulesAt > 0 && a212RulesAt < a212If && a212DayAt > 0 && a212DayAt < a212If && a212ClassAt > a212If && a212.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "A2_12 the internal _A212Rules / A212RthVwapAccumulator / A212Atr30 / _A212Day sit outside #if !A212_OFFMC and the strategy class inside it (tests/A212Tests)");
		Check(Regex.IsMatch(a212, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a212, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(a212, @"\$""") && a212.Contains("[IOGMode(IOGMode.Disabled)]"), "A2_12 escapes the colon in TimeSpan formats; no interpolated strings; IOG disabled");
		string of01 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_OF_01_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(Regex.IsMatch(of01, @"\[Input\]\s*public\s+ESide\s+Side\b") && of01.Contains("public enum ESide { Both, LongOnly, ShortOnly }")
			&& of01.Contains("if ((Side == ESide.LongOnly && z.Side < 0) || (Side == ESide.ShortOnly && z.Side > 0))") && of01.Contains("skip(\"side-off\""), "OF_01 honours its nested ESide Side with a SKIP side-off line");
		Check(of01.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && of01.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(FlatHHMM);") && of01.Contains("private const int FlatHHMM = 1555;") && !of01.Contains("ESessionExit.HoldOvernight"), "OF_01 is intraday: GX FlatBy at 15:55 ET");
		Check(of01.Contains("m_floorTicks = optionalCostFloor(1); m_floorResolved = true;") && !of01.Contains("requireCostFloor("), "OF_01 resolves the cost floor once per run through optionalCostFloor(1)");
		Check(ps02.Contains("GxInvalidate = true") && ps02.Contains("GxTrailLow = level") && ps02.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme") && ps02.Contains("GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner") && ps02.Contains("GxConfig.T1ScalePct = 0.5"),
			"PS_02 exits: GX ScaleOutThenRunner 50%, failed break through GxInvalidate, EX-05 trail through GxTrailLow / GxTrailHigh");
		Check(ps02.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !ps02.Contains("requireCostFloor(") && !ps02.Contains("m_floorTicks <= 0") && !ps02.Contains("skip(\"no-cost-floor\")") && !Regex.IsMatch(ps02, @"costFloorTicks\s*=\s*14"), "PS_02 reads the profile cost floor once per run through optionalCostFloor(1) (Ettienne 2026-12-20, all signals: no cost row = one Warning, stop unchanged; any other unknown floor Error + throw unknown-field:cost; no 14-tick fallback)");
		Check(!Regex.IsMatch(ps02, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "PS_02 has no arbitrary position-size cap (owner rule)");
		Check(!Regex.IsMatch(ps02, @"\[Input\]\s*public\s+int\s+Contracts\b") && !ps02.Contains("MaxRiskPct") && !ps02.Contains("OverBudget") && !ps02.Contains("stopLossBasedPositionSize(") && !ps02.Contains("sizeForRisk(")
			&& ps02.Contains("int q = proposeSize(side, c, structural, widened);") && ps02.Contains("private const string SizeZeroReason = \"size 0 (sizer)\";"), "PS_02 sizes through the #159 shared sizer (S7: RiskFractionPct is its RiskPct; percent of equity, percent risk and percent of volume only): no fixed Contracts, no max-risk skip, qR on the widened stop, size 0 skips with its reason");
		Check(ps02.Contains("sizing(sizer \" + SizingMode + \" risk \" + _Ps02Rules.Num(RiskFractionPct * 100) + \"% of equity, allocation and ADV caps") && !ps02.Contains("sizeForRisk \" +") && ps02.Contains("overlapText(n)") && ps02.Contains("tier1Blind("), "PS_02 CFG says the same sizing on the chart and in Portfolio Trader; no-balance reports the pair overlaps; the coverage warning names the tier-1 kinds it is blind to");
		Check(ps02.Contains("EntropyFilter = _Ps02Rules.DefaultEntropyFilter") && ps02.Contains("public const bool DefaultEntropyFilter = false") && ps02.Contains(@"entropy("" + (EntropyFilter ? ""on"" : ""off"")"), "PS_02 EntropyFilter default is off (Ettienne 2026-12-06); the input is kept and the CFG line prints entropy(off|on)");
		// PS-01 full-spec rebuild (spec 02 Rev 1.7, batch-1 plan): typed nested inputs, GX ScaleOutThenRunner / SingleTarget / TrailEx05, optionalCostFloor(1), shared sizer
		string ps01 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_01_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(!Regex.IsMatch(ps01, @"\[Input\]\s*public\s+ESandbox(Gate|Exit|Side)\b") && Regex.IsMatch(ps01, @"\[Input\]\s*public\s+ESide\s+Side\b")
			&& Regex.IsMatch(ps01, @"\[Input\]\s*public\s+EStopMode\s+StopMode\b") && Regex.IsMatch(ps01, @"\[Input\]\s*public\s+ETargetMode\s+TargetMode\b")
			&& Regex.IsMatch(ps01, @"\[Input\]\s*public\s+ERunnerTarget\s+RunnerTarget\b") && Regex.IsMatch(ps01, @"\[Input\]\s*public\s+ESingleLotMode\s+SingleLotMode\b")
			&& ps01.Contains("public enum ESide { Both, LongOnly, ShortOnly }"), "PS_01 uses the spec's typed nested inputs (no ESandbox* inputs)");
		Check(ps01.Contains("skip(\"side-off\""), "PS_01 honours Side with a SKIP side-off line");
		Check(ps01.Contains("GxInvalidate = true") && ps01.Contains("GxTrailLow = level") && ps01.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme")
			&& ps01.Contains("GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner") && ps01.Contains("GxConfig.T1ScalePct = 0.5")
			&& ps01.Contains("GxConfig.BreakEven = EBreakEven.AtTrigger"), "PS_01 exits: GX ScaleOutThenRunner 50%, BE AtTrigger, failed break through GxInvalidate, EX-05 trail through GxTrailLow / GxTrailHigh");
		Check(ps01.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !ps01.Contains("requireCostFloor(")
			&& !ps01.Contains("m_floorTicks <= 0") && !Regex.IsMatch(ps01, @"costFloorTicks\s*=\s*14"), "PS_01 resolves the profile cost floor once per run through optionalCostFloor(1)");
		Check(!Regex.IsMatch(ps01, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "PS_01 has no arbitrary position-size cap (owner rule)");
		Check(ps01.Contains("int q = proposeSize(m_side, m_trigger, m_structuralStop, m_widened);") && ps01.Contains("private const string SizeZeroReason = \"size 0 (sizer)\";"),
			"PS_01 sizes through the #159 shared sizer on every pending bar");
		Check(ps02.Contains("EventConfig.allowPartialCoverage = true") && ps02.Contains("coverageWarn(day);") && !ps02.Contains("earlyCloseBlocks") && !ps02.Contains("EarlyCloseEntryMinutes"), "PS_02 trades through calendar coverage gaps with a once-per-day Warning, and has no private early-close entry window (NoEntryMinutesBeforeFlat only)");
		Check(ps02.Contains("PriceActionConfig.dataStream = m_sig;") && ps02.IndexOf("PriceActionConfig.dataStream = m_sig;", StringComparison.Ordinal) < ps02.IndexOf("base.StartCalc();", StringComparison.Ordinal), "PS_02 points PRICEACTION at the 5m signal stream before base.StartCalc");
		// VW-01 full-spec rebuild (spec 03 Rev 1.8, batch-1 plan): typed nested inputs, RTH VWAP accumulator, GX ScaleOutThenRunner / Trail, optionalCostFloor(1), shared sizer
		string vw01 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_VW_01_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(!Regex.IsMatch(vw01, @"\[Input\]\s*public\s+ESandbox(Gate|Exit|Side)\b") && Regex.IsMatch(vw01, @"\[Input\]\s*public\s+ESide\s+Side\b")
			&& Regex.IsMatch(vw01, @"\[Input\]\s*public\s+ETouchMode\s+TouchMode\b") && Regex.IsMatch(vw01, @"\[Input\]\s*public\s+ETargetMode\s+TargetMode\b")
			&& Regex.IsMatch(vw01, @"\[Input\]\s*public\s+EVwapAnchor\s+VwapAnchor\b") && Regex.IsMatch(vw01, @"\[Input\]\s*public\s+EAddMode\s+AddMode\b")
			&& Regex.IsMatch(vw01, @"\[Input\]\s*public\s+ESingleLotMode\s+SingleLotMode\b") && vw01.Contains("public enum ESide { Both, LongOnly, ShortOnly }"), "VW_01 uses the spec's typed nested inputs (no ESandbox* inputs)");
		Check(vw01.Contains("skip(\"side-off\""), "VW_01 honours Side with a SKIP side-off line");
		Check(vw01.Contains("GxInvalidate = true") && vw01.Contains("GxTrailLow = hostLvl") && vw01.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme")
			&& vw01.Contains("GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner") && vw01.Contains("GxConfig.T1ScalePct = 0.5")
			&& vw01.Contains("GxConfig.BreakEven = EBreakEven.Off"), "VW_01 exits: GX ScaleOutThenRunner 50%, BE Off, accept-across through GxInvalidate, EX-04 VWAP trail through GxTrailLow / GxTrailHigh");
		Check(vw01.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !vw01.Contains("requireCostFloor(")
			&& !vw01.Contains("m_floorTicks <= 0") && !Regex.IsMatch(vw01, @"costFloorTicks\s*=\s*14"), "VW_01 resolves the profile cost floor once per run through optionalCostFloor(1)");
		Check(!Regex.IsMatch(vw01, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "VW_01 has no arbitrary position-size cap (owner rule)");
		Check(vw01.Contains("int q = proposeSize(m_side, m_trigger, m_structuralStop, m_widened);") && vw01.Contains("private const string SizeZeroReason = \"size 0 (sizer)\";"),
			"VW_01 sizes through the #159 shared sizer");
		Check(vw01.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "VW_01 sets PortfolioFamily = VW");
		Check(vw01.Contains("PriceActionConfig.dataStream = m_sig;") && vw01.IndexOf("PriceActionConfig.dataStream = m_sig;", StringComparison.Ordinal) < vw01.IndexOf("base.StartCalc();", StringComparison.Ordinal), "VW_01 points PRICEACTION at the 5m signal stream before base.StartCalc");
		// AV-01 full-spec rebuild (spec 05, batch-1 plan): typed nested inputs, 60m zigzag anchor AVWAP, 15m HL trigger, GX ScaleOutThenRunner + impulse-AVWAP trail, swing hold, optionalCostFloor(1), shared sizer
		string av01 = Regex.Replace(File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_AV_01_", StringComparison.Ordinal))), @"//[^\n]*", "");
		Check(!Regex.IsMatch(av01, @"\[Input\]\s*public\s+ESandbox(Gate|Exit|Side)\b") && Regex.IsMatch(av01, @"\[Input\]\s*public\s+ESide\s+Side\b")
			&& Regex.IsMatch(av01, @"\[Input\]\s*public\s+ETargetMode\s+TargetMode\b") && Regex.IsMatch(av01, @"\[Input\]\s*public\s+ESignalTf\s+SignalTf\b")
			&& Regex.IsMatch(av01, @"\[Input\]\s*public\s+EAddMode\s+AddMode\b") && av01.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !av01.Contains("sandboxBook"), "AV_01 uses the spec's typed nested inputs (no ESandbox* inputs, no sandboxBook)");
		Check(av01.Contains("skip(\"side-off\""), "AV_01 honours Side with a SKIP side-off line");
		Check(av01.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && av01.Contains("GxConfig.MaxHoldDays = MaxHoldSessions;") && !av01.Contains("ESessionExit.FlatBy"), "AV_01 is a swing hold: GX HoldOvernight, MaxHoldDays = MaxHoldSessions");
		Check(av01.Contains("GxInvalidate = true") && av01.Contains("GxTrailLow = hostLvl") && av01.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme")
			&& av01.Contains("GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner") && av01.Contains("GxConfig.T1ScalePct = 0.5")
			&& av01.Contains("GxConfig.BreakEven = EBreakEven.Off") && av01.Contains("m_hostExit = \"ROLL\""), "AV_01 exits: GX ScaleOutThenRunner 50%, BE Off, invalidation / trail-close / roll through GxInvalidate, EX-04 impulse AVWAP trail through GxTrailLow / GxTrailHigh");
		Check(av01.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !av01.Contains("requireCostFloor("), "AV_01 resolves the cost floor once per run through optionalCostFloor(1)");
		Check(!Regex.IsMatch(av01, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "AV_01 has no arbitrary position-size cap (owner rule)");
		Check(av01.Contains("int q = proposeSize(a.Side, a.Trigger, a.Structural, a.Widened);"), "AV_01 sizes through the #159 shared sizer");
		Check(av01.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }") && av01.Contains("RollDetection = ERollDetection.Table;"), "AV_01 sets PortfolioFamily = AV and Table roll detection");
		// A2-14 full-spec rebuild (spec 41 Rev 1.1, Batch 13 PR 3 of 3): rebuilt in place (file and class kept), exits moved from the host orders to GX,
		// PortfolioFamily = AV, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), A214LE market entry at the RTH open, GX exits only
		// (A214LS / LT / LX / LF; no host exit orders), DailyConfig.dataStream = 2, HoldOvernight with MaxHoldDays = MaxHoldSessions (6), the week VWAP reset at a roll,
		// the AV-01 pre-splice roll flatten, the event calendar enabled in Create, _A214Rules / _A214Setup outside #if !A214_OFFMC.
		string a214raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_14_", StringComparison.Ordinal)));
		string a214 = Regex.Replace(a214raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(a214, @"public class _A2_14_WeeklyAvwapReclaim : _VolumeProfileFuturesBase\b") && a214.Contains("public _A2_14_WeeklyAvwapReclaim(object _ctx) : base(_ctx)") && a214.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_14 rebuilt in place: class _A2_14_WeeklyAvwapReclaim on _VolumeProfileFuturesBase, IOG disabled (spec 41 section 14 item 10)");
		Check(a214.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "A2_14 sets PortfolioFamily = AV (Rev 1.1 G10, AVWAP family as A2-13)");
		Check(a214.Contains("public enum EDaysBelow { Two, Three }") && a214.Contains("DaysBelow = EDaysBelow.Two; StopAtrBuffer = 0.1; TargetR = 2.0; MaxHoldSessions = 6;")
			&& Regex.IsMatch(a214, @"\[Input\]\s*public\s+double\s+StopAtrBuffer\b") && Regex.IsMatch(a214, @"\[Input\]\s*public\s+double\s+TargetR\b") && Regex.IsMatch(a214, @"\[Input\]\s*public\s+int\s+MaxHoldSessions\b")
			&& !Regex.IsMatch(a214, @"\[Input\]\s*public\s+\w+\s+Side\b"), "A2_14 typed inputs with the locked defaults: DaysBelow Two, StopAtrBuffer 0.1, TargetR 2.0, MaxHoldSessions 6; long only, no Side input (spec 41 section 8.1)");
		Check(a214.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a214, @"\boptionalCostFloor\(").Count == 1 && !a214.Contains("requireCostFloor(")
			&& a214.Contains("m_floorResolved = false;") && Regex.IsMatch(a214, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_14 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(a214.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"A214LE\", EOrderAction.Buy))") && Regex.Matches(a214, @"OrderCreator\.").Count == 1
			&& a214.Contains("GxOrderPrefix = \"A214\"; createGxOrders();") && !Regex.IsMatch(a214, @"""A214L[XTF]1?""|""A214LS""|m_lx\b|sendExits"),
			"A2_14 orders: A214LE market only; exits are GX's (A214LS / LT / LX / LF), no host exit orders or sendExits (spec 41 section 14 item 10)");
		Check(a214.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;") && Regex.Matches(a214, @"DailyConfig\.dataStream = 2;").Count == 2
			&& a214.Contains("Vwap1Type = EVwapType.Week; Vwap1DataStream = 1;") && Regex.Matches(a214, @"VwapConfig\.resetPeriodSlotsOnRoll = true;").Count == 2
			&& a214.IndexOf("VwapConfig.resetPeriodSlotsOnRoll = true; Vwap1DataStream", StringComparison.Ordinal) < 0,
			"A2_14 M-DAILY from Data2 (DailyConfig.dataStream = 2, atrLength 20) and the week VWAP reset at a roll, set in Create and re-applied before base.StartCalc (Rev 1.1 G7, G15)");
		Check(a214.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"A2_14 enables the tier-1 event calendar in Create (PS-24:650)");
		Check(a214.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && a214.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && a214.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPoints;")
			&& a214.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a214.Contains("GxConfig.TrailMode = ETrailMode.None;") && a214.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && a214.Contains("GxConfig.FlatByHHMM = -1;")
			&& a214.Contains("GxConfig.MaxHoldDays = MaxHoldSessions;") && a214.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && a214.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && a214.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& a214.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"A2_14 GX: EntryProvided, SingleTarget Points, no BE / trail, HoldOvernight, FlatByHHMM -1, MaxHoldDays = MaxHoldSessions (6), time stops 0, ExitAtT1, Data1 bar minutes (spec 41 section 5)");
		Check(a214raw.Contains("// Exit orders: GX only (prefix A214)") && a214raw.Contains("Hold up to 7 sessions (MaxHoldDays is 6") && a214raw.Contains("// Chart: Data1 = 1-minute (owner rule). The daily swing builds its daily bars")
			&& a214raw.Contains("Data2 = 1-day.") && a214raw.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table") && a214.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;")
			&& a214.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"),
			"A2_14 header: hold approval on the Exit orders line (Rev 1.1 B4), the pinned chart line plus Data2 = 1-day, the Table roll engine line and the non-futures Off line (G11)");
		string a214Calc = MethodBody(a214, @"void\s+CalcBar\s*\(\s*\)");
		int a214Daily = a214Calc.IndexOf("dailyClose(pos)", StringComparison.Ordinal), a214Roll = a214Calc.IndexOf("rollFlatten(day, et, pos)", StringComparison.Ordinal), a214News = a214Calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			a214Exit = a214Calc.IndexOf("exitBar();", StringComparison.Ordinal), a214Unfilled = a214Calc.IndexOf("exitDisarm()", StringComparison.Ordinal), a214Open = a214Calc.IndexOf("openEntry(day)", StringComparison.Ordinal);
		Check(a214Daily > 0 && a214Roll > a214Daily && a214News > a214Roll && a214Exit > a214News && a214Unfilled > a214Exit && a214Open > a214Unfilled && a214Calc.Contains("else if (GxInvalidate) GxInvalidate = false;")
			&& a214Calc.Contains("else if (m_backBelow) GxInvalidate = true;"),
			"A2_14 intra-bar order: date change / dailyClose, roll flatten, GxInvalidate cleared when flat or set for the back-below exit, GxMinutesToNews, exitBar, the unfilled disarm, the RTH-open entry (spec 41 section 4)");
		Check(a214.Contains("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "A2_14 unfilled market entry disarms GX (unfilled)");
		string a214OpenBody = MethodBody(a214, @"void\s+openEntry\s*\(\s*DateTime\s+day\s*\)");
		Check(a214OpenBody.Contains("double widened = roundPx(EPriceRole.Stop, true, _A214Rules.Widen(px, m_structural, m_floorTicks * tick));") && a214OpenBody.Contains("if (!_A214Rules.StopOk(1, px, m_structural, tick) || !_A214Rules.StopOk(1, px, widened, tick))")
			&& a214OpenBody.Contains("IsRollWindow(day) || rollOn(1)") && a214OpenBody.Contains("_A214Rules.RollLead(sessionsToRoll, _A214Rules.RollFlattenSessions)") && a214OpenBody.Contains("if (EventBlackout)")
			&& a214OpenBody.Contains("int q = proposeSize(1, px, m_structural, widened);") && a214OpenBody.Contains("exitPlan(true, px, widened, q, market(widened), \"A214LE\")") && a214OpenBody.Contains("m_le.Send(q);")
			&& a214OpenBody.IndexOf("proposeSize(", StringComparison.Ordinal) < a214OpenBody.IndexOf("exitPlan(", StringComparison.Ordinal) && a214OpenBody.IndexOf("exitPlan(", StringComparison.Ordinal) < a214OpenBody.IndexOf("m_le.Send(q);", StringComparison.Ordinal),
			"A2_14 RTH-open entry: stop widened from the planned entry, stop-beyond-entry re-checked, roll-window / roll lead, event-blackout, proposeSize, exitPlan, then A214LE (Rev 1.1 G8)");
		Check(a214.Contains("_A214Rules.RollFlattenDue(sessionsToRoll, _A214Rules.RollFlattenSessions, etMin, _A214Rules.RollFlattenEtHHMM)") && a214.Contains("public const int RollFlattenEtHHMM = 1545;")
			&& a214.Contains("bool fallback = rollResetOn(1);") && a214.Contains("if (rollResetOn(1)) m_dRoll = true;"),
			"A2_14 pre-splice roll flatten at the 15:45 ET bar of the last session before the Table roll date, rollResetOn(1) fallback; a completed roll date gives no signal (Rev 1.1 B3)");
		Check(a214.Contains("_A214Rules.CrossesRoll(m_setup.FirstBelowBar, Bars.FullSymbolData.Current, ResetBars)") && a214.Contains("logSkip(\"setup-crosses-roll\""), "A2_14 skips a setup whose below days span a splice (setup-crosses-roll, ResetBars)");
		foreach (string key in new[] { "warmup", "trend-down", "stop-beyond-entry", "no-rth-open", "roll-window", "roll-flatten", "setup-crosses-roll", "event-blackout", "size-0", "position-open", "unfilled" })
			Check(a214.Contains("logSkip(\"" + key + "\""), "A2_14 logs the " + key + " skip (spec 41 section 9)");
		int a214If = a214.IndexOf("#if !A214_OFFMC", StringComparison.Ordinal), a214RulesAt = a214.IndexOf("internal static class _A214Rules", StringComparison.Ordinal), a214SetupAt = a214.IndexOf("internal sealed class _A214Setup", StringComparison.Ordinal), a214ClassAt = a214.IndexOf("public class _A2_14_WeeklyAvwapReclaim", StringComparison.Ordinal);
		Check(a214If > 0 && a214RulesAt > 0 && a214RulesAt < a214If && a214SetupAt > 0 && a214SetupAt < a214If && a214ClassAt > a214If && a214.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "A2_14 the internal _A214Rules / _A214Setup sit outside #if !A214_OFFMC and the strategy class inside it (tests/A214Tests)");
		Check(Regex.IsMatch(a214, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a214, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(a214, @"\$""") && !a214.Contains("[Obsolete") && !a214.Contains("Enum.Parse"),
			"A2_14 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style), no Obsolete members, no Enum.Parse");
		Check(!Regex.IsMatch(a214, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min") && !a214.Contains("sandboxBook(") && !a214.Contains("hostGate("), "A2_14 has no arbitrary position-size cap and no sandboxBook / hostGate");
		// A2-27 full-spec rebuild (spec 42 Rev 1.2, Batch 14 PR 1 of 3): rebuilt in place (file and class kept), nested ESide and EAcceptCloses, Long / Short pairs,
		// PortfolioFamily = A2, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), A227LE / A227SE market entries through entryOpen(),
		// GX exits only (prefix A227; no host exit orders, sendExits, mustFlatten or FlatBy), ScaleOutThenRunner with T1 at the far edge and the final target at the
		// far mu in Points, TimeStopMinutes, FlatByHHMM -1, the event calendar on in Create, 5-minute / 30-minute bars built from Data1 (no logMissingData, no
		// NeedsDaily), RTH by ET close time (no IsRth()), rollResetOn(1) before the first early return, the sent-entry check after exitBar() splitting unfilled
		// (GxArmed) from a same-bar fill and stop-out (!GxArmed), the opened-in-void skip, and the pure classes outside #if !A227_OFFMC.
		string a227raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_A2_27_", StringComparison.Ordinal)));
		string a227 = Regex.Replace(a227raw, @"//[^\n]*", "");
		int a227If = a227.IndexOf("#if !A227_OFFMC", StringComparison.Ordinal), a227ClassAt = a227.IndexOf("public class _A2_27_BimodalVoidTraverse", StringComparison.Ordinal);
		bool a227Pure = true;
		foreach (string pc in new[] { "internal static class _A227Rules", "internal sealed class _A227Five", "internal sealed class _A227Atr5", "internal sealed class _A227Atr30", "internal sealed class _A227Day" })
		{ int at = a227.IndexOf(pc, StringComparison.Ordinal); if (at < 0 || at > a227If) a227Pure = false; }
		Check(a227If > 0 && a227Pure && a227ClassAt > a227If && a227.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"A2_27 the internal _A227Rules / _A227Five / _A227Atr5 / _A227Atr30 / _A227Day sit outside #if !A227_OFFMC and the strategy class inside it (tests/A227Tests)");
		Check(Regex.IsMatch(a227, @"public class _A2_27_BimodalVoidTraverse : _VolumeProfileFuturesBase\b") && a227.Contains("[IOGMode(IOGMode.Disabled)]"),
			"A2_27 rebuilt in place: class _A2_27_BimodalVoidTraverse on _VolumeProfileFuturesBase, IOG disabled (spec 42 section 14 item 12)");
		Check(a227.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "A2_27 sets PortfolioFamily = A2 (m-port pm.family)");
		Check(a227.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(a227, @"\boptionalCostFloor\(").Count == 1 && !a227.Contains("requireCostFloor(")
			&& a227.Contains("m_floorResolved = false;") && Regex.IsMatch(a227, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "A2_27 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(Regex.IsMatch(a227, @"\[Input\]\s*public\s+ESide\s+Side\b") && a227.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && a227.Contains("public enum EAcceptCloses { One, Two }") && !a227.Contains("ETradeSide"),
			"A2_27 uses the nested ESide input (default Both) and EAcceptCloses, not ETradeSide");
		foreach (string pair in new[] { "EdgeSigma", "StopCapAtr", "MinTargetR" })
			Check(Regex.IsMatch(a227, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(a227, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), "A2_27 " + pair + " is a Long / Short input pair (spec 42 section 8.2)");
		Check(a227.Contains("\"A227LE\"") && a227.Contains("\"A227SE\"") && a227.Contains("GxOrderPrefix = \"A227\"; createGxOrders();") && a227.Contains("(entryOpen() ? m_le : null)?.Send(q)") && a227.Contains("(entryOpen() ? m_se : null)?.Send(q)")
			&& a227.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && a227.Contains("proposeSize(side, entry, structural, widened)")
			&& !a227.Contains("sendExits") && !a227.Contains("mustFlatten()") && !a227.Contains("flatByEarlyCloseDue") && !Regex.IsMatch(a227, @"\bFlatBy\s=") && !Regex.IsMatch(a227, @"OrderCreator\.(Stop|Limit)\(")
			&& !a227.Contains("A227Config") && !a227.Contains("takeNative") && !Regex.IsMatch(a227, @"\bm_rest"),
			"A2_27 orders: A227LE / A227SE market through entryOpen(); exits are GX's (prefix A227), no host exit orders, sendExits, mustFlatten, flatByEarlyCloseDue, FlatBy, A227Config, takeNative or m_rest* fields");
		Check(a227.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && a227.Contains("GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;")
			&& a227.Contains("GxConfig.T1Unit = ETriggerUnit.Points;") && a227.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && a227.Contains("GxConfig.T1ScalePct = _A227Rules.T1Scale;")
			&& a227.Contains("GxConfig.BreakEven = EBreakEven.Off;") && a227.Contains("GxConfig.TrailMode = ETrailMode.None;") && a227.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && a227.Contains("GxConfig.FlatByHHMM = -1;")
			&& a227.Contains("GxConfig.TimeStopMinutes = TimeStopMinutes;") && a227.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && a227.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& a227.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"),
			"A2_27 GX: EntryProvided, ScaleOutThenRunner (SingleTarget fallback, G8), T1 / final target in Points, T1ScalePct 0.5, no BE / trail, FlatByHHMM -1 (15:55 ET), TimeStopMinutes, ExitAtT1, Data1 bar minutes");
		Check(!a227.Contains("NeedsDaily") && !a227.Contains("logMissingData(") && !a227.Contains("BarsOfData(2)") && !a227.Contains("BarsOfData(3)"), "A2_27 builds the 5-minute and 30-minute bars from Data1: no NeedsDaily, no Data2 / Data3 reads, no logMissingData (spec 42 section 14 item 10)");
		Check(a227.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && a227.Contains("prior.crossesRoll || profileCrossesRoll(prior) || ringRoll"),
			"A2_27 F-PROF Own / Rth for the roll check; prior-crosses-roll through the prior profile");
		Check(a227.Contains("EventConfig.enabled = true;") && a227.Contains("EventConfig.blackoutTier = EEventTier.T1;") && a227.Contains("private bool newsWindow()"), "A2_27 enables the event calendar in Create (tier-1 -2/+10) and tests the NewsExitMinutes window with newsWindow()");
		Check(!Regex.IsMatch(a227, @"\bIsRth\(") && a227.Contains("closeEt > RthOpen && closeEt <= rthEnd"), "A2_27 tests RTH bars by ET close time, never IsRth()");
		Check(a227.Contains("IsRollWindow(day) || rollOn(1)"), "A2_27 roll gate IsRollWindow(day) || rollOn(1)");
		string a227Calc = MethodBody(a227, @"void\s+CalcBar\s*\(\s*\)");
		int a227Closed = a227Calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), a227Roll = a227Calc.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal),
			a227Day = a227Calc.IndexOf("if (m_st.Roll(day))", StringComparison.Ordinal), a227News = a227Calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), a227Exit = a227Calc.IndexOf("exitBar();", StringComparison.Ordinal),
			a227Sent = a227Calc.IndexOf("int outcome = _A227Rules.SentOutcome(m_sent, pos, GxArmed);", StringComparison.Ordinal), a227Sig = a227Calc.IndexOf("signalBar(day, m_five.End.TimeOfDay, m_five.Close)", StringComparison.Ordinal);
		Check(a227Closed >= 0 && a227Roll > a227Closed && !a227Calc.Substring(a227Closed + 44, Math.Max(0, a227Roll - a227Closed - 44)).Contains("return;")
			&& a227Roll < a227Day && a227Day < a227News && a227News < a227Exit && a227Exit < a227Sent && a227Sent < a227Sig,
			"A2_27 intra-bar order: rollResetOn(1) before any early return, day reset and setup, GxMinutesToNews, exitBar, sent-entry check, built bars, signal (spec 42 section 4)");
		Check(a227.Contains("if (outcome == 1) { exitDisarm(); logSkip(\"unfilled\"") && a227.Contains("return gxArmed ? 1 : 2;"), "A2_27 sent-entry check after exitBar(): GxArmed = unfilled (disarm, unfilled); !GxArmed = filled and closed on the fill bar (completed trade)");
		Check(a227.Contains("\"opened-in-void\"") && a227.Contains("e1 < rthOpen && rthOpen < e2"), "A2_27 opened-in-void skip present (RTH open strictly inside (E1, E2))");
		string a227Start = MethodBody(a227, @"void\s+StartCalc\s*\(\s*\)").Trim(); int a227Brace = a227Start.IndexOf('{'); if (a227Brace >= 0) a227Start = a227Start.Substring(a227Brace + 1).TrimStart();
		Check(a227Start.StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "A2_27 StartCalc: sizerNeeds is the first statement");
		Check(a227.Contains("throw new ArgumentException(\"_A2_27_BimodalVoidTraverse: invalid inputs: "), "A2_27 invalid inputs log an Error and throw ArgumentException");
		Check(Regex.IsMatch(a227, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(a227, @"\$""") && !a227.Contains("[Obsolete") && !a227.Contains("Enum.Parse"), "A2_27 escapes the colon in TimeSpan formats; no interpolated strings, Obsolete members or Enum.Parse");
		Check(a227raw.Contains("// Rules version: specs/strategies/42-a2-27-bimodal-void-traverse.md Rev 1.2") && a227.Contains("private const string RulesVersion = \"spec42-rev1.2\";")
			&& a227raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "A2_27 header and CFG name spec 42 Rev 1.2; header section 8 names Data2 = 1-day");
		foreach (string key in new[] { "warmup", "prior-crosses-roll", "not-bimodal", "pi-low", "void-shallow", "too-close", "no-void-gap", "opened-in-void", "outside-window", "roll-window", "event-blackout", "news", "entry-cutoff", "position-open", "attempt-used", "side-off", "stop-beyond-entry", "no-target", "size-0", "unfilled" })
			Check(a227.Contains("\"" + key + "\""), "A2_27 logs the " + key + " skip key (spec 42 section 9)");
		foreach (string inp in new[] { "Side", "AcceptCloses", "MinComponentPi", "MinVoidDepth", "MinSepAtr30", "EdgeSigmaLong / EdgeSigmaShort", "StopCapAtrLong / StopCapAtrShort", "MinTargetRLong / MinTargetRShort", "TimeStopMinutes", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(a227raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : a227raw.Substring(hi, Math.Min(1600, a227raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"A2_27 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		Check(!a227.Contains("ringBarOf(") && a227.Contains("Ring(1)") && a227.Contains("AgoOrNaN("), "A2-27 walks Ring(1) via AgoOrNaN instead of ringBarOf (avoids MaxBarsBack)");

		// PS-11 full-spec rebuild (spec 43 Rev 1.2, Batch 14 PR 2 of 3): rebuilt in place (file and class kept), typed nested ESide / EStallWindow / EControlArm and
		// ExtensionAtrLong / ExtensionAtrShort, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS11SE / PS11LE stops
		// (Contracts.UserSpecified) through entryOpen(), GX exits only with SingleTarget in Points and FlatByHHMM -1, the developing Own RTH profile RthProfile(),
		// Data1-built 5-minute bars (no Data2 guard, no ring), the direct pending-stop lifecycle after exitBar() with the same-bar fill-and-exit check, exitDisarm in the
		// cancel path, the event calendar enabled, no Gate / hostGate / sandboxBook / RestingEntry / RangeProfileAfter, _Ps11Rules / _Ps11Book outside #if !PS11_OFFMC.
		string ps11raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_11_", StringComparison.Ordinal)));
		string ps11 = Regex.Replace(ps11raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps11, @"public class _PS_11_UnratifiedNewExtreme : _VolumeProfileFuturesBase\b") && ps11.Contains("[IOGMode(IOGMode.Disabled)]"),
			"PS_11 rebuilt in place: class _PS_11_UnratifiedNewExtreme on _VolumeProfileFuturesBase, IOG disabled (spec 43 section 14 item 11)");
		Check(ps11.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_11 sets PortfolioFamily = PS");
		Check(ps11.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(ps11, @"\boptionalCostFloor\(").Count == 1 && !ps11.Contains("requireCostFloor(")
			&& ps11.Contains("m_floorResolved = false;") && Regex.IsMatch(ps11, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_11 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(ps11.Contains("\"PS11SE\", EOrderAction.SellShort") && ps11.Contains("\"PS11LE\", EOrderAction.Buy") && Regex.Matches(ps11, @"OrderCreator\.").Count == 2
			&& Regex.Matches(ps11, @"Contracts\.UserSpecified").Count == 2 && ps11.Contains("GxOrderPrefix = \"PS11\"; createGxOrders();") && !ps11.Contains("sendExits"),
			"PS_11 orders: PS11SE sell-stop and PS11LE buy-stop, Contracts.UserSpecified; exits are GX's");
		Check(ps11.Contains("(entryOpen() ? m_le : null)?.Send(m_book.Trigger, q);") && ps11.Contains("(entryOpen() ? m_se : null)?.Send(m_book.Trigger, q);")
			&& ps11.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && ps11.Contains("proposeSize(side, trigger, structural, widened)"),
			"PS_11 entries sent only through entryOpen(); 4-argument proposeSize");
		Check(!Regex.IsMatch(ps11, @"\bsandboxBook\(|\bRestingEntry\b|\bhostGate\(|\bentryCutoff\(\)|\bhonorExit\(|RangeProfileAfter\(|averageTrueRange\(|logMissingData\(|requireRing\(|\blbBar\(|RangeProfiles\.enabled")
			&& !Regex.IsMatch(ps11, @"\[Input\]\s*public\s+E(EntryGate|SandboxGate|GxPreset)\s+(Gate|ExitMode)\b") && !ps11.Contains("[Obsolete") && !ps11.Contains("Enum.Parse") && !ps11.Contains("IsRth()") && !ps11.Contains("NeedsDaily"),
			"PS_11 drops Gate / ExitMode / hostGate / entryCutoff / honorExit / sandboxBook / RestingEntry / RangeProfileAfter / the 1-minute ATR / the Data2 guard / the ring; no IsRth(), no NeedsDaily");
		Check(ps11.Contains("RthProfile()") && ps11.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;"), "PS_11 reads the developing Own RTH profile through RthProfile()");
		{
			string cb = MethodBody(ps11, @"void\s+CalcBar\s*\(\s*\)");
			int roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), nd = cb.IndexOf("m_book.NewDay(day);", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal);
			int pend = cb.IndexOf("m_book.Pending(b);", StringComparison.Ordinal), setup = cb.IndexOf("m_book.SetupWithSize(b, sizeFor);", StringComparison.Ordinal);
			int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal);
			Check(roll >= 0 && nd > roll && xb > nd && news >= 0 && news < xb && pend > xb && setup > pend, "PS_11 intra-bar order: rollResetOn(1), day reset, exitBar(), pending-stop lifecycle, setup");
			Check(cb.Contains("if (rollResetOn(1)) m_book.RollReset();") && cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal) < roll && roll < cb.IndexOf("if (pos != 0)", StringComparison.Ordinal), "PS_11 checks rollResetOn(1) before any early return");
		}
		Check(ps11.Contains("public static bool SameBarFillExit(bool armed, bool gxArmed, int position) { return position == 0 && armed && !gxArmed; }")
			&& ps11.Contains("if (_Ps11Rules.SameBarFillExit(Armed, b.GxArmed, b.Position))"), "PS_11 same-bar fill and stop-out (flat, armed, !GxArmed) is judged in the pending lifecycle after exitBar()");
		{
			string dis = MethodBody(ps11, @"void\s+applyDisarm\s*\(\s*\)");
			Check(dis.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && ps11.Contains("Act |= _Ps11Act.Disarm;"), "PS_11 cancel paths disarm GX while flat (exitDisarm)");
		}
		Check(ps11.Contains("if (!b.EntryOpen) { cancel(\"entry-expired\"") && ps11.Contains("if (!_Ps11Rules.ResendWindow(b.RthValueBar, b.CloseEt)) return;"), "PS_11 pending stop cancelled at the entry cut-off and resent only on RTH bars at or after 09:45 ET");
		Check(ps11.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "PS_11 enables the event calendar in Create()");
		Check(ps11.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps11.Contains("GxConfig.FlatByHHMM = -1;") && ps11.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && ps11.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& ps11.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps11.Contains("mkt.BarMinutes = barMinutes(1);"), "PS_11 GX: SingleTarget in Points, FlatBy -1, BreakEven Off, Data1 bar minutes");
		Check(ps11.Contains("rollResetOn(1)") && ps11.Contains("IsRollWindow(day) || rollOn(1)") && ps11.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "PS_11 rolls: rollResetOn(1), roll gate IsRollWindow(day) || rollOn(1), Table from the profile");
		Check(Regex.IsMatch(ps11, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps11.Contains("public enum EStallWindow { Thirty, Sixty }") && ps11.Contains("public enum EControlArm { Off, PlainLh }"),
			"PS_11 uses the nested ESide, EStallWindow and EControlArm inputs (spec 43 section 8.1)");
		int ps11If = ps11.IndexOf("#if !PS11_OFFMC", StringComparison.Ordinal), ps11RulesAt = ps11.IndexOf("internal static class _Ps11Rules", StringComparison.Ordinal), ps11BookAt = ps11.IndexOf("internal sealed class _Ps11Book", StringComparison.Ordinal), ps11ClassAt = ps11.IndexOf("public class _PS_11_UnratifiedNewExtreme", StringComparison.Ordinal);
		Check(ps11If > 0 && ps11RulesAt > 0 && ps11RulesAt < ps11If && ps11BookAt > 0 && ps11BookAt < ps11If && ps11ClassAt > ps11If && ps11.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"PS_11 the internal _Ps11Rules / _Ps11Book sit outside #if !PS11_OFFMC and the strategy class inside it (tests/Ps11Tests)");
		Check(Regex.IsMatch(ps11, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(ps11, @"\$"""), "PS_11 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		Check(ps11raw.Contains("// Rules version: specs/strategies/43-ps-11-unratified-new-extreme-fade.md Rev 1.2") && ps11.Contains("private const string RulesVersion = \"spec43-rev1.2\";")
			&& ps11raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "PS_11 header and CFG name spec 43 Rev 1.2; header section 8 chart line");
		foreach (string inp in new[] { "Side", "StallWindow", "ControlArm", "ExtensionAtrLong / ExtensionAtrShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(ps11raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : ps11raw.Substring(hi, Math.Min(1600, ps11raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"PS_11 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}

		// AV-07 full-spec rebuild (spec 44 Rev 1.2, Batch 14 PR 3 of 3): rebuilt in place (file and class kept), nested ESide and Long / Short pairs,
		// PortfolioFamily = AV, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), AV07LE / AV07SE stop entries (Contracts.UserSpecified)
		// through entryOpen(), GX exits only, no hostGate / sandboxBook / RestingEntry, no NeedsDaily / TodMetrics / AvwapEvents, no Data2 guard, the same-bar
		// fill-and-exit check after exitBar(), exitDisarm() in the cancel helper, the pending stop cancelled at the cut-off, the event calendar enabled,
		// RTH tested by ET close time (no IsRth()), _Av07Rules / _Av07Setup outside #if !AV07_OFFMC.
		string av07raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_AV_07_", StringComparison.Ordinal)));
		string av07 = Regex.Replace(av07raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(av07, @"public class _AV_07_ClimaxVolumeBar : _VolumeProfileFuturesBase\b") && av07.Contains("[IOGMode(IOGMode.Disabled)]"), "AV_07 rebuilt in place: class _AV_07_ClimaxVolumeBar on _VolumeProfileFuturesBase, IOG disabled (spec 44 section 14 item 13)");
		Check(av07.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "AV_07 sets PortfolioFamily = AV");
		Check(av07.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(av07, @"\boptionalCostFloor\(").Count == 1 && !av07.Contains("requireCostFloor(")
			&& av07.Contains("m_floorResolved = false;") && Regex.IsMatch(av07, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "AV_07 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(av07.Contains("\"AV07LE\", EOrderAction.Buy") && av07.Contains("\"AV07SE\", EOrderAction.SellShort") && Regex.Matches(av07, @"OrderCreator\.Stop\(").Count == 2 && Regex.Matches(av07, @"OrderCreator\.").Count == 2
			&& av07.Contains("GxOrderPrefix = \"AV07\"; createGxOrders();") && !av07.Contains("sendExits"), "AV_07 orders: AV07LE / AV07SE stop entries; exits are GX's");
		Check(Regex.Matches(av07, @"Contracts\.UserSpecified").Count == 2 && av07.Contains("(entryOpen() ? m_le : null)?.Send(m_pTrigger, q);") && av07.Contains("(entryOpen() ? m_se : null)?.Send(m_pTrigger, q);")
			&& av07.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && av07.Contains("proposeSize(side, trigger, structural, widened)"), "AV_07 entries: Contracts.UserSpecified, sent only through entryOpen(), sized by the 4-argument proposeSize");
		Check(!Regex.IsMatch(av07, @"\bsandboxBook\(|\bRestingEntry\b|hostGate|entryCutoff\(\)|\bsized\(|\bwiden\(|\blbBar\b|requireRing|logMissingData\(") && !av07.Contains("[Obsolete") && !av07.Contains("Enum.Parse") && !av07.Contains("IsRth()")
			&& av07.Contains("IsRthValueBarEt("), "AV_07 direct pending-stop lifecycle: no sandboxBook / RestingEntry / hostGate, no Data2 guard, no IsRth() (RTH by ET close time)");
		Check(!av07.Contains("NeedsDaily") && !av07.Contains("TodMetrics") && !av07.Contains("AvwapEvents"), "AV_07 does not set NeedsDaily / TodMetrics / AvwapEvents");
		{
			string cb = MethodBody(av07, @"void\s+CalcBar\s*\(\s*\)");
			int roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), day = cb.IndexOf("m_st.BeginDay(", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal);
			int same = cb.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal), pend = cb.IndexOf("pendingBar(day, rth, closeEt, cancel);", StringComparison.Ordinal), news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal);
			Check(roll >= 0 && day > roll && xb > day && news >= 0 && news < xb, "AV_07 intra-bar order: rollResetOn(1) before the day reset, both before exitBar(); GxMinutesToNews before exitBar()");
			Check(same > xb && pend > same, "AV_07 same-bar fill-and-exit check (m_armed && !GxArmed) and the pending-stop lifecycle run after exitBar()");
			string cancel = MethodBody(av07, @"void\s+cancelPending\s*\(\s*string\s+key\s*,\s*string\s+detail\s*\)");
			Check(cancel.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "AV_07 cancel helper disarms GX while flat");
			Check(av07.Contains("cancelPending(\"entry-expired\""), "AV_07 pending stop cancelled at the entry cut-off (entry-expired)");
		}
		Check(av07.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "AV_07 enables the event calendar in Create()");
		Check(av07.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && av07.Contains("GxConfig.FlatByHHMM = -1;") && av07.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && av07.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& av07.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && av07.Contains("mkt.BarMinutes = barMinutes(1);"), "AV_07 GX: SingleTarget in Points, FlatBy -1, BreakEven Off, Data1 bar minutes");
		Check(av07.Contains("rollResetOn(1)") && av07.Contains("IsRollWindow(day) || rollOn(1)") && av07.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "AV_07 rolls: rollResetOn(1), roll gate IsRollWindow(day) || rollOn(1), Table");
		Check(Regex.IsMatch(av07, @"\[Input\]\s*public\s+ESide\s+Side\b") && av07.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && av07.Contains("throw new ArgumentException(\"_AV_07_ClimaxVolumeBar: invalid inputs"), "AV_07 nested ESide; invalid inputs throw");
		int av07If = av07.IndexOf("#if !AV07_OFFMC", StringComparison.Ordinal), av07RulesAt = av07.IndexOf("internal static class _Av07Rules", StringComparison.Ordinal), av07SetupAt = av07.IndexOf("internal sealed class _Av07Setup", StringComparison.Ordinal), av07ClassAt = av07.IndexOf("public class _AV_07_ClimaxVolumeBar", StringComparison.Ordinal);
		Check(av07If > 0 && av07RulesAt > 0 && av07RulesAt < av07If && av07SetupAt > 0 && av07SetupAt < av07If && av07ClassAt > av07If && av07.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "AV_07 the internal _Av07Rules / _Av07Setup sit outside #if !AV07_OFFMC and the strategy class inside it (tests/Av07Tests)");
		Check(av07raw.Contains("// Rules version: specs/strategies/44-av-07-climax-volume-bar-avwap.md Rev 1.2") && av07.Contains("private const string RulesVersion = \"spec44-rev1.2\";")
			&& av07raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "AV_07 header names spec 44 Rev 1.2; header section 8 chart line");
		// AV-03 full-spec rebuild (spec 46 Rev 1.2, Batch 15): rebuilt in place (file and class kept), nested ESide / EDirection and Long / Short pairs,
		// PortfolioFamily = AV, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), AV03LE / AV03SE market entries (Contracts.UserSpecified)
		// through entryOpen() with NoEntryMinutesBeforeFlat, GX exits only, no hostGate / sandboxBook / AvwapEvents, PRICEACTION AtrZigZag on Data2, M-DAILY on Data3
		// (smaLength 20), HtfClosedBar(2 with the Data2 guard kept, HoldOvernight only with MaxHoldDays = MaxHoldSessions, the market-entry unfilled / same-bar check
		// after exitBar(), the pre-splice roll flatten via GxInvalidate, break 2 an RTH value bar (IsRthValueBarEt), the event calendar enabled, _Av03Rules / _Av03Setup
		// outside #if !AV03_OFFMC.
		string av03raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_AV_03_", StringComparison.Ordinal)));
		string av03 = Regex.Replace(av03raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(av03, @"public class _AV_03_AVWAPPinchBreakout : _VolumeProfileFuturesBase\b") && av03.Contains("[IOGMode(IOGMode.Disabled)]"), "AV_03 rebuilt in place: class _AV_03_AVWAPPinchBreakout on _VolumeProfileFuturesBase, IOG disabled (spec 46 section 14 item 14)");
		Check(av03.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "AV_03 sets PortfolioFamily = AV");
		Check(av03.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(av03, @"\boptionalCostFloor\(").Count == 1 && !av03.Contains("requireCostFloor(")
			&& av03.Contains("m_floorResolved = false;") && Regex.IsMatch(av03, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "AV_03 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(av03.Contains("\"AV03LE\", EOrderAction.Buy") && av03.Contains("\"AV03SE\", EOrderAction.SellShort") && Regex.Matches(av03, @"OrderCreator\.MarketNextBar\(").Count == 2 && Regex.Matches(av03, @"OrderCreator\.").Count == 2
			&& av03.Contains("GxOrderPrefix = \"AV03\"; createGxOrders();") && !av03.Contains("sendExits"), "AV_03 orders: AV03LE / AV03SE market entries; exits are GX's");
		Check(Regex.Matches(av03, @"Contracts\.UserSpecified").Count == 2 && av03.Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && av03.Contains("(entryOpen() ? m_se : null)?.Send(m_q);")
			&& av03.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && av03.Contains("proposeSize(side, planned, structural, widened)"), "AV_03 entries: Contracts.UserSpecified, sent only through entryOpen(), sized by the 4-argument proposeSize");
		Check(!Regex.IsMatch(av03, @"\bsandboxBook\(|\bRestingEntry\b|m_resting|hostGate|entryCutoff\(\)|\bsized\(|\bwiden\(|\blbBar\b|requireRing|AvwapEvents|\bESandboxGate\b|\bExitMode\b") && !av03.Contains("[Obsolete") && !av03.Contains("Enum.Parse"),
			"AV_03 drops Gate, ExitMode, hostGate, entryCutoff, sandboxBook, m_resting, sized, widen, lbBar / requireRing and AvwapEvents (spec 46 section 12)");
		Check(av03.Contains("PriceActionConfig.dataStream = 2;") && av03.Contains("PriceActionConfig.pivotMode = EPivotMode.AtrZigZag;") && av03.Contains("PriceActionConfig.atrMultiple = AnchorK > 0 ? AnchorK : 3.0;")
			&& av03.Contains("HtfClosedBar(2, 0,") && av03.Contains("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }"), "AV_03 anchors: PRICEACTION AtrZigZag on Data2 (AnchorK), closed 60-minute bars through HtfClosedBar(2 with the Data2 guard");
		Check(Regex.Matches(av03, @"NeedsDaily = true; DailyConfig\.dataStream = 3; DailyConfig\.smaLength = _Av03Rules\.SmaLength;").Count == 2 && av03.Contains("public const int SmaLength = 20;"), "AV_03 M-DAILY on Data3 with smaLength 20, in Create() and before base.StartCalc()");
		Check(Regex.Matches(av03, @"GxConfig\.SessionExit = ([^;]*);").Count == 1 && av03.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && !av03.Contains("ESessionExit.FlatBy") && av03.Contains("GxConfig.MaxHoldDays = MaxHoldSessions;")
			&& av03.Contains("GxConfig.FlatByHHMM = -1;") && av03.Contains("MaxHoldSessions = 9;"), "AV_03 swing hold: HoldOvernight only, no FlatBy literal, MaxHoldDays = MaxHoldSessions (9), FlatByHHMM -1");
		Check(av03raw.Contains("// Exit orders: GX only (prefix AV03)") && av03raw.Contains("Hold up to 10 sessions (MaxHoldDays is 9 sessions after the entry session)"), "AV_03 header exit line keeps the approved hold (Hold up to 10 sessions)");
		{
			string cb = MethodBody(av03, @"void\s+CalcBar\s*\(\s*\)");
			int status = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), flat = cb.IndexOf("rollFlatten(day, et, pos, rollReset);", StringComparison.Ordinal);
			int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), sent = cb.IndexOf("_Av03Rules.SentOutcome(m_sent, pos, GxArmed)", StringComparison.Ordinal);
			int d2 = cb.IndexOf("if (!IsExist(2))", StringComparison.Ordinal), h60 = cb.IndexOf("takeH60()", StringComparison.Ordinal);
			int firstReturn = status < 0 ? -1 : cb.IndexOf("return;", status + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
			Check(status >= 0 && roll > status && (firstReturn < 0 || roll < firstReturn), "AV_03 rollResetOn(1) on every closed Data1 bar before any early return");
			Check(flat > roll && news > flat && xb > news && sent > xb && d2 > sent && h60 > d2, "AV_03 intra-bar order: roll reset, roll flatten, GxMinutesToNews, exitBar, the market-entry check, the Data2 guard, the new 60-minute bar");
			Check(cb.Contains("if (outcome == 1) { exitDisarm(); logSkip(\"unfilled\"") && cb.Contains("else if (GxInvalidate) GxInvalidate = false;"), "AV_03 unfilled market entry disarms GX after exitBar(); GxInvalidate cleared when flat");
			string rf = MethodBody(av03, @"void\s+rollFlatten\s*\(\s*DateTime\s+day\s*,\s*DateTime\s+et\s*,\s*int\s+pos\s*,\s*bool\s+rollReset\s*\)");
			Check(rf.Contains("_Av03Rules.RollFlattenDue(sessionsToRoll, _Av03Rules.RollFlattenSessions, etMin, _Av03Rules.RollFlattenEtHHMM)") && rf.Contains("GxInvalidate = true;"), "AV_03 pre-splice roll flatten via GxInvalidate (AV-01 rule)");
			string sig = MethodBody(av03, @"void\s+onSignal\s*\(\s*_Av03Signal\s+s\s*,\s*DateTime\s+day\s*,\s*DateTime\s+et\s*\)");
			Check(sig.Contains("bool rthBar = IsRthValueBarEt(et), open = entryOpen();") && sig.Contains("_Av03Rules.InEntryWindow(rthBar, (int)et.TimeOfDay.TotalMinutes, open)") && sig.Contains("logSkip(\"outside-window\""),
				"AV_03 entry window: break 2 an RTH value bar (IsRthValueBarEt) with ET close in [10:00, 16:00] and entryOpen() (spec 46 Rev 1.1 blocker: gxPastFlatCutoff is false in the evening session)");
			Check(sig.Contains("IsRollWindow(day) || rollOn(1)") && sig.Contains("_Av03Rules.RollLead(sessionsToRoll, _Av03Rules.RollFlattenSessions)") && sig.Contains("if (EventBlackout)") && sig.Contains("if (newsWindow())"), "AV_03 gates: roll-window, roll lead, event blackout, news");
			int av03St = sig.IndexOf("!_Av03Rules.StopBeyond(side, planned, structural, tick)", StringComparison.Ordinal), av03Wd = sig.IndexOf("!_Av03Rules.StopBeyond(side, planned, widened, tick)", StringComparison.Ordinal), av03Prop = sig.IndexOf("proposeSize(side, planned, structural, widened)", StringComparison.Ordinal);
			Check(av03St >= 0 && av03Wd >= 0 && av03Prop > av03St && av03Prop > av03Wd, "AV_03 stop-beyond-entry: the structural stop (lower - delta60, short upper + delta60) and the widened stop are both tested against the planned entry Bars.Close[0] before proposeSize (AV-07 / VW-04 bug class)");
		}
		Check(av03.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "AV_03 enables the event calendar in Create()");
		Check(av03.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && av03.Contains("GxConfig.BreakEven = EBreakEven.Off;") && av03.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& av03.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && av03.Contains("mkt.BarMinutes = barMinutes(1);"), "AV_03 GX: SingleTarget in Points, BreakEven Off, no trail, Data1 bar minutes");
		Check(av03.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && av03.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;")
			&& av03raw.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table"), "AV_03 rolls: Table, Off on a non-futures symbol, header engine-settings line");
		Check(Regex.IsMatch(av03, @"\[Input\]\s*public\s+ESide\s+Side\b") && av03.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(av03, @"\[Input\]\s*public\s+EDirection\s+Direction\b") && av03.Contains("public enum EDirection { WithTrend, Both }")
			&& av03.Contains("throw new ArgumentException(\"_AV_03_AVWAPPinchBreakout: invalid inputs"), "AV_03 nested ESide / EDirection; invalid inputs throw");
		int av03If = av03.IndexOf("#if !AV03_OFFMC", StringComparison.Ordinal), av03RulesAt = av03.IndexOf("internal static class _Av03Rules", StringComparison.Ordinal), av03SetupAt = av03.IndexOf("internal sealed class _Av03Setup", StringComparison.Ordinal), av03ClassAt = av03.IndexOf("public class _AV_03_AVWAPPinchBreakout", StringComparison.Ordinal);
		Check(av03If > 0 && av03RulesAt > 0 && av03RulesAt < av03If && av03SetupAt > 0 && av03SetupAt < av03If && av03ClassAt > av03If && av03.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "AV_03 the internal _Av03Rules / _Av03Setup sit outside #if !AV03_OFFMC and the strategy class inside it (tests/Av03Tests)");
		Check(av03raw.Contains("// Rules version: specs/strategies/46-av-03-avwap-pinch-breakout.md Rev 1.3") && av03.Contains("private const string RulesVersion = \"spec46-rev1.3\";")
			&& av03raw.Contains("// Chart: Data1 = 1-minute. Data2 = 60-minute (anchors, AVWAPs, pinch). Data3 = 1-day (SMA20, ADV20, AdvDataStream)."), "AV_03 header names spec 46 Rev 1.3 (pinch overlap); header section 8 chart line");
		foreach (string inp in new[] { "Side", "Direction", "AnchorK", "PinchAtr", "PinchBars", "DeltaMinTicksLong", "DeltaMinTicksShort", "DeltaAtrLong", "DeltaAtrShort", "TargetRangeMultLong", "TargetRangeMultShort", "MaxHoldSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
		{
			int hi = av03raw.IndexOf("// Input: ", StringComparison.Ordinal);
			string blk = "";
			foreach (Match m in Regex.Matches(av03raw, @"// Input: [^\n]*\n((?://[^\n]*\n){7})"))
				if (Regex.IsMatch(m.Value.Substring(0, m.Value.IndexOf('\n')), @"\b" + inp + @"\b")) { blk = m.Groups[1].Value; break; }
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("\u2014"),
				"AV_03 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// PS-14 full-spec rebuild (spec 50 Rev 1.2, Batch 16): rebuilt in place (file and class kept), nested ESide / ESpeedFilter / EPs14Target, PortfolioFamily = PS,
		// the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS14LE / PS14SE market next-bar entries (Contracts.UserSpecified) through entryOpen(),
		// GX exits only (SingleTarget in Points, FlatBy -1, BreakEven Off), no hostGate / sandboxBook / Data2 guard, RTH 5-minute bars built from Data1 by ET clock
		// bucket (RthFiveBar against RthValueEndEt, never IsRth()), StopOk on the structural and the widened stop before proposeSize, the event calendar in Create(),
		// the developing Own RTH profile (RthProfile) for the target, _Ps14Rules / _Ps14Setup outside #if !PS14_OFFMC.
		string ps14raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_14_", StringComparison.Ordinal)));
		string ps14 = Regex.Replace(ps14raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps14, @"public class _PS_14_RejectionLedgeRevisit : _VolumeProfileFuturesBase\b") && ps14.Contains("[IOGMode(IOGMode.Disabled)]"), "PS_14 rebuilt in place: class _PS_14_RejectionLedgeRevisit on _VolumeProfileFuturesBase, IOG disabled (spec 50 section 14 item 13)");
		Check(ps14.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_14 sets PortfolioFamily = PS");
		Check(Regex.Matches(ps14, @"optionalCostFloor\(").Count == 1 && ps14.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }")
			&& ps14.Contains("m_floorResolved = false;") && Regex.IsMatch(ps14, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_14 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost-row symbol)");
		Check(ps14.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"PS14LE\", EOrderAction.Buy))") && ps14.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"PS14SE\", EOrderAction.SellShort))")
			&& ps14.Contains("GxOrderPrefix = \"PS14\"; createGxOrders();") && !ps14.Contains("sendExits"), "PS_14 orders: PS14LE / PS14SE market next-bar entries on both sides; exits are GX's");
		Check(ps14.Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && ps14.Contains("(entryOpen() ? m_se : null)?.Send(m_q);")
			&& ps14.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && ps14.Contains("proposeSize(side, entry, structural, widened)"), "PS_14 entries: Contracts.UserSpecified, sent only through entryOpen(), sized by the 4-argument proposeSize");
		Check(!Regex.IsMatch(ps14, @"\bGate\b|ExitMode|hostGate|entryGateNeeds|entryCutoff\(\)|honorExit|sandboxBook\(|m_resting|\bsized\(|\bwiden\(|\bvolZ\(|\bblockVolume\(|\blbBar\b|requireRing|logMissingData\("),
			"PS_14 drops Gate, ExitMode, entryGateNeeds, hostGate, entryCutoff, honorExit, sandboxBook, m_resting, sized, widen, volZ, blockVolume and the unread Data2 guard (spec 50 section 12)");
		Check(ps14.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "PS_14 enables the event calendar in Create()");
		Check(!ps14.Contains("IsRth()") && ps14.Contains("_Ps14Rules.RthFiveBar(bucket, rthStartMinute, valueEndMinute)") && ps14.Contains("RthValueEndEt(GlobexDate(Bars.Time[0]))"), "PS_14 RTH 5-minute bars by ET clock bucket against the RTH value end, never IsRth()");
		Check(Regex.Matches(ps14, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;").Count == 2 && ps14.Contains("dev = RthProfile();"), "PS_14 developing Own RTH profile in Create() and StartCalc(); RthProfile() POC target");
		{
			string sig = MethodBody(ps14, @"void\s+onSignal\s*\(\s*_Ps14Signal\s+s\s*,\s*DateTime\s+day\s*,\s*DateTime\s+et\s*\)");
			int pre = sig.IndexOf("_Ps14Rules.PreSizeCheck(side, entry, s.Level, tick, m_floorTicks,", StringComparison.Ordinal), skip = sig.IndexOf("logSkip(\"stop-beyond-entry\"", StringComparison.Ordinal), prop = sig.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal);
			string rules = ps14.Substring(ps14.IndexOf("public static string PreSizeCheck(", StringComparison.Ordinal));
			rules = rules.Substring(0, rules.IndexOf("public static int SentOutcome(", StringComparison.Ordinal));
			Check(pre >= 0 && skip > pre && prop > skip && rules.Contains("!StopOk(side, entry, structural, tick) || !StopOk(side, entry, widened, tick)"),
				"PS_14 stop-beyond-entry: the structural stop (level +/- 1 tick) and the widened stop (level +/- max(1 tick, floor)) are both tested against the planned entry before proposeSize (AV-07 / VW-04 / AV-03 bug class)");
			Check(sig.Contains("if (rollDay(day))") && ps14.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && sig.Contains("if (EventBlackout)") && sig.Contains("if (newsWindow())"), "PS_14 gates: roll-window, event blackout, news");
		}
		{
			string cb = MethodBody(ps14, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
			int status = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal);
			int firstReturn = status < 0 ? -1 : cb.IndexOf("return;", status + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
			int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), five = cb.IndexOf("m_st.EvaluateFive(", StringComparison.Ordinal);
			Check(status >= 0 && roll > status && (firstReturn < 0 || roll < firstReturn) && news > roll && xb > news && five > xb, "PS_14 intra-bar order: rollResetOn(1) before any early return, GxMinutesToNews, exitBar, then the 5-minute setup");
		}
		Check(Regex.IsMatch(ps14, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps14.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && ps14.Contains("public enum ESpeedFilter { On, Off }") && ps14.Contains("public enum EPs14Target { PocElseR, OneR }")
			&& ps14.Contains("throw new ArgumentException(\"_PS_14_RejectionLedgeRevisit: invalid inputs"), "PS_14 nested ESide / ESpeedFilter / EPs14Target; invalid inputs throw");
		int ps14If = ps14.IndexOf("#if !PS14_OFFMC", StringComparison.Ordinal), ps14RulesAt = ps14.IndexOf("internal static class _Ps14Rules", StringComparison.Ordinal), ps14SetupAt = ps14.IndexOf("internal sealed class _Ps14Setup", StringComparison.Ordinal), ps14ClassAt = ps14.IndexOf("public class _PS_14_RejectionLedgeRevisit", StringComparison.Ordinal);
		Check(ps14If > 0 && ps14RulesAt > 0 && ps14RulesAt < ps14If && ps14SetupAt > 0 && ps14SetupAt < ps14If && ps14ClassAt > ps14If && ps14.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_14 the internal _Ps14Rules / _Ps14Setup sit outside #if !PS14_OFFMC and the strategy class inside it (tests/Ps14Tests)");
		Check(ps14raw.Contains("// Rules version: specs/strategies/50-ps-14-rejection-ledge-revisit-fade.md Rev 1.2") && ps14.Contains("private const string RulesVersion = \"spec50-rev1.2\";")
			&& ps14raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).") && ps14raw.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table"), "PS_14 header names spec 50 Rev 1.2; header section 8 chart line; header roll line");
		foreach (string inp in new[] { "Side", "SpeedFilter", "TargetMode", "LedgeZ", "CloseFrac", "DepartureBars", "DepartureAtr", "RevisitBars", "SlowRangeFrac", "LevelTolTicks", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
		{
			string blk = "";
			foreach (Match m in Regex.Matches(ps14raw, @"// Input: [^\n]*\n((?://[^\n]*\n){7})"))
				if (Regex.IsMatch(m.Value.Substring(0, m.Value.IndexOf('\n')), @"\b" + inp + @"\b")) { blk = m.Groups[1].Value; break; }
			Check(blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("\u2014"),
				"PS_14 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// VW-04 full-spec rebuild (spec 45 Rev 1.2, Batch 15 PR 1 of 3): rebuilt in place (file and class kept), nested ESide and EVw04Target, Long / Short pairs,
		// PortfolioFamily = VW, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), VW04SE / VW04LE stops (Contracts.UserSpecified) through entryOpen(),
		// GX exits only with SingleTarget in Points and FlatByHHMM -1, the local RTH VWAP (no CurrentVwap1 / Vwap1Type), Data1-built 5-minute bars (no Data2 guard, no ring),
		// the direct pending-stop lifecycle after exitBar() with the same-bar fill-and-exit check, exitDisarm in the cancel path and at the day reset, the event calendar
		// enabled, RTH by ET close time (no IsRth()), no Gate / hostGate / entryCutoff / sandboxBook / m_resting, _Vw04Rules / _Vw04Book outside #if !VW04_OFFMC.
		string vw04raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_VW_04_", StringComparison.Ordinal)));
		string vw04 = Regex.Replace(vw04raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(vw04, @"public class _VW_04_FailedVWAPDefence : _VolumeProfileFuturesBase\b") && vw04.Contains("[IOGMode(IOGMode.Disabled)]"),
			"VW_04 rebuilt in place: class _VW_04_FailedVWAPDefence on _VolumeProfileFuturesBase, IOG disabled (spec 45 section 14 item 12)");
		Check(vw04.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "VW_04 sets PortfolioFamily = VW");
		Check(vw04.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Regex.Matches(vw04, @"\boptionalCostFloor\(").Count == 1 && !vw04.Contains("requireCostFloor(")
			&& vw04.Contains("m_floorResolved = false;") && Regex.IsMatch(vw04, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "VW_04 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(vw04.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"VW04SE\", EOrderAction.SellShort))") && vw04.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"VW04LE\", EOrderAction.Buy))")
			&& Regex.Matches(vw04, @"OrderCreator\.").Count == 2 && vw04.Contains("GxOrderPrefix = \"VW04\"; createGxOrders();") && !vw04.Contains("sendExits"),
			"VW_04 orders: VW04SE sell-stop and VW04LE buy-stop, Contracts.UserSpecified; exits are GX's");
		Check(vw04.Contains("(entryOpen() ? m_le : null)?.Send(") && vw04.Contains("(entryOpen() ? m_se : null)?.Send(") && vw04.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "VW_04 sends both entries through entryOpen()");
		Check(!Regex.IsMatch(vw04, @"\bhostGate\(|\bentryCutoff\(|\bhonorExit\(|\bsandboxBook\(|\bm_resting\b|\bentryGateNeeds\b|\blbBar\(|\brequireRing\(|logMissingData\(") && !vw04.Contains("EEntryGate Gate") && !vw04.Contains("ExitMode"),
			"VW_04 drops Gate / ExitMode / hostGate / entryCutoff / honorExit / sandboxBook / m_resting / the ring / the Data2 guard");
		Check(!vw04.Contains("CurrentVwap1") && !vw04.Contains("CurrentVwapSigma1") && !vw04.Contains("Vwap1Type") && !vw04.Contains("NeedsDaily") && !vw04.Contains("IsRth()") && vw04.Contains("IsRthValueBarEt(et)"),
			"VW_04 uses the local RTH VWAP (no CurrentVwap1 / Vwap1Type), no NeedsDaily, RTH by ET close time (IsRthValueBarEt, not IsRth())");
		{
			string cb = MethodBody(vw04, @"void\s+CalcBar\s*\(\s*\)");
			int roll = cb.IndexOf("if (rollResetOn(1)) m_book.RollReset();", StringComparison.Ordinal), nd = cb.IndexOf("if (m_book.NewDay(day)) m_vwap.Reset();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal);
			int pend = cb.IndexOf("m_book.Pending(b);", StringComparison.Ordinal), setup = cb.IndexOf("m_book.Setup(b, sizeFor);", StringComparison.Ordinal), news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal);
			Check(roll >= 0 && nd > roll && xb > nd && news >= 0 && news < xb && pend > xb && setup > pend, "VW_04 intra-bar order: rollResetOn(1), day reset, exitBar(), pending-stop lifecycle, setup");
			Check(cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal) < roll && roll < cb.IndexOf("if (pos != 0)", StringComparison.Ordinal), "VW_04 checks rollResetOn(1) before any early return");
		}
		Check(vw04.Contains("public static bool SameBarFillExit(bool armed, bool gxArmed, int position) { return position == 0 && armed && !gxArmed; }")
			&& vw04.Contains("if (_Vw04Rules.SameBarFillExit(Armed, b.GxArmed, b.Position))"), "VW_04 same-bar fill and stop-out (flat, armed, !GxArmed) is judged in the pending lifecycle after exitBar()");
		{
			string dis = MethodBody(vw04, @"void\s+applyDisarm\s*\(\s*\)");
			string cancel = MethodBody(vw04, @"void\s+cancel\s*\(\s*string\s+key\s*,\s*string\s+detail\s*\)");
			string newDay = MethodBody(vw04, @"bool\s+NewDay\s*\(\s*DateTime\s+day\s*\)");
			Check(dis.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && cancel.Contains("Act |= _Vw04Act.Disarm;") && cancel.Contains("ClearPending();"), "VW_04 cancel helper clears the pending stop and disarms GX while flat (exitDisarm)");
			Check(newDay.Contains("if (Armed) { Act |= _Vw04Act.Disarm;") && newDay.Contains("ClearPending();") && newDay.Contains("ClearDay();"), "VW_04 day reset cancels the pending stop (disarm) and clears the day state");
		}
		Check(vw04.Contains("if (!b.EntryOpen) { cancel(\"entry-expired\"") && vw04.Contains("if (!_Vw04Rules.ResendWindow(b.RthValueBar)) return;"), "VW_04 pending stop cancelled at the entry cut-off and resent only on RTH value bars");
		Check(vw04.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "VW_04 enables the event calendar in Create()");
		Check(vw04.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && vw04.Contains("GxConfig.FlatByHHMM = -1;") && vw04.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && vw04.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& vw04.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && vw04.Contains("mkt.BarMinutes = barMinutes(1);"), "VW_04 GX: SingleTarget in Points, FlatBy -1, BreakEven Off, Data1 bar minutes");
		Check(vw04.Contains("rollResetOn(1)") && vw04.Contains("IsRollWindow(day) || rollOn(1)") && vw04.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "VW_04 rolls: rollResetOn(1), roll gate IsRollWindow(day) || rollOn(1), Table from the profile");
		Check(Regex.IsMatch(vw04, @"\[Input\]\s*public\s+ESide\s+Side\b") && vw04.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && vw04.Contains("public enum EVw04Target { IbExtreme, OneSigma }")
			&& vw04.Contains("throw new ArgumentException(\"_VW_04_FailedVWAPDefence: invalid inputs"), "VW_04 nested ESide and EVw04Target (spec 45 section 8.1); invalid inputs throw");
		int vw04If = vw04.IndexOf("#if !VW04_OFFMC", StringComparison.Ordinal), vw04RulesAt = vw04.IndexOf("internal static class _Vw04Rules", StringComparison.Ordinal), vw04BookAt = vw04.IndexOf("internal sealed class _Vw04Book", StringComparison.Ordinal), vw04ClassAt = vw04.IndexOf("public class _VW_04_FailedVWAPDefence", StringComparison.Ordinal);
		Check(vw04If > 0 && vw04RulesAt > 0 && vw04RulesAt < vw04If && vw04BookAt > 0 && vw04BookAt < vw04If && vw04ClassAt > vw04If && vw04.TrimEnd().EndsWith("#endif", StringComparison.Ordinal),
			"VW_04 the internal _Vw04Rules / _Vw04Book sit outside #if !VW04_OFFMC and the strategy class inside it (tests/Vw04Tests)");
		Check(Regex.IsMatch(vw04, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(vw04, @"\$"""), "VW_04 escapes the colon in TimeSpan formats; no interpolated strings (C# 7.3 style)");
		{
			string vw04Arm = MethodBody(vw04, @"void\s+tryArm\s*\([^)]*\)");
			int vw04St = vw04Arm.IndexOf("StopOk(side, trigger, structural, tick)", StringComparison.Ordinal), vw04Wd = vw04Arm.IndexOf("StopOk(side, trigger, widened, tick)", StringComparison.Ordinal), vw04Sz = vw04Arm.IndexOf("size(side, trigger, structural, widened)", StringComparison.Ordinal);
			Check(vw04St >= 0 && vw04Wd > vw04St && vw04Sz > vw04Wd, "VW_04 tryArm checks StopOk on both the structural and the widened stop before proposeSize");
		}
		Check(vw04raw.Contains("// Rules version: specs/strategies/45-vw-04-failed-vwap-defence-reversal.md Rev 1.2") && vw04.Contains("private const string RulesVersion = \"spec45-rev1.2\";")
			&& vw04raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "VW_04 header names spec 45 Rev 1.2; header section 8 chart line");
		foreach (string inp in new[] { "Side", "AcceptClosesLong / AcceptClosesShort", "AcceptSigmaLong / AcceptSigmaShort", "StopSigmaLong / StopSigmaShort", "TargetLong / TargetShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(vw04raw, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : vw04raw.Substring(hi, Math.Min(1600, vw04raw.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"VW_04 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		// AV-04 full-spec rebuild (spec 47 Rev 1.2, Batch 15): rebuilt in place (file and class kept), nested ESide and Long / Short pairs, PortfolioFamily = AV,
		// the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), market AV04LE / AV04SE entries (Contracts.UserSpecified) through entryOpen(),
		// no hostGate / Gate / ExitMode / host exit orders, GX createGxOrders() / exitBar() with HoldOvernight only and MaxHoldDays = MaxHoldSessions, ScaleOutThenRunner
		// with T1ScalePct = 0.5, no AvwapEvents, PRICEACTION Fractal on Data2, HtfClosedBar(2, the unfilled / same-bar check after exitBar(), the runner exit and
		// pre-splice flatten through GxInvalidate (both before exitBar()), the event calendar enabled, RTH by ET close time (no IsRth()), _Av04Rules outside #if !AV04_OFFMC.
		string av04raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_AV_04_", StringComparison.Ordinal)));
		string av04 = Regex.Replace(av04raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(av04, @"public class _AV_04_AVWAPHandoffContinuation : _VolumeProfileFuturesBase\b") && av04.Contains("[IOGMode(IOGMode.Disabled)]"), "AV_04 rebuilt in place: class _AV_04_AVWAPHandoffContinuation on _VolumeProfileFuturesBase, IOG disabled (spec 47 section 14 item 15)");
		Check(av04.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "AV_04 sets PortfolioFamily = AV");
		Check(Regex.Matches(av04, @"optionalCostFloor\(").Count == 1 && av04.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }")
			&& av04.Contains("m_floorResolved = false;") && Regex.IsMatch(av04, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "AV_04 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(av04.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"AV04LE\", EOrderAction.Buy))") && av04.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"AV04SE\", EOrderAction.SellShort))")
			&& av04.Contains("GxOrderPrefix = \"AV04\"; createGxOrders();") && !Regex.IsMatch(av04, @"OrderCreator\.(Stop|Limit|MarketThisBar)\(") && Regex.Matches(av04, @"OrderCreator\.").Count == 2 && !av04.Contains("sendExits"), "AV_04 orders: AV04LE / AV04SE market entries only; exits are GX's (no host exit orders)");
		Check(av04.Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && av04.Contains("(entryOpen() ? m_se : null)?.Send(m_q);") && Regex.Matches(av04, @"\.Send\(").Count == 2
			&& av04.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && av04.Contains("proposeSize(side, entry, structural, widened)"), "AV_04 entries: Contracts.UserSpecified, sent only through entryOpen(), sized by the 4-argument proposeSize");
		Check(!Regex.IsMatch(av04, @"\bhostGate\b|\bGate\b|ExitMode|entryGateNeeds|honorExit|\bsized\(|\bwiden\(|\blbBar\b|requireRing|sandboxBook|RestingEntry|AvwapEvents|AvwapManager|NeedsDaily") && !av04.Contains("IsRth()") && av04.Contains("IsRthValueBarEt("), "AV_04 port gate / exit helpers dropped; no AvwapEvents / NeedsDaily; RTH by ET close time (no IsRth())");
		Check(av04.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && !av04.Contains("ESessionExit.FlatBy") && !av04.Contains("mustFlatten") && av04.Contains("GxConfig.MaxHoldDays = MaxHoldSessions;") && av04.Contains("GxConfig.FlatByHHMM = -1;")
			&& av04.Contains("MaxHoldSessions = 4;"), "AV_04 swing hold: GX HoldOvernight only, MaxHoldDays = MaxHoldSessions (4), FlatByHHMM -1, no own flat-by path");
		Check(av04.Contains("GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;") && av04.Contains("GxConfig.T1ScalePct = 0.5;") && av04.Contains("GxConfig.T1Mode = ET1Mode.Trigger;") && av04.Contains("GxConfig.T1Unit = ETriggerUnit.Points;")
			&& av04.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && av04.Contains("GxConfig.FinalTargetValue = 0;") && av04.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && av04.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& av04.Contains("GxConfig.TrailMode = ETrailMode.None;") && av04.Contains("mkt.BarMinutes = barMinutes(1);"), "AV_04 GX: ScaleOutThenRunner T1 50% in Points, no final target, 1 lot ExitAtT1, BreakEven Off, no trail, Data1 bar minutes");
		Check(av04.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2; PriceActionConfig.pivotMode = EPivotMode.Fractal; PriceActionConfig.strength = PivotN;") && av04.Contains("HtfClosedBar(2, 0,")
			&& av04.Contains("if (!IsExist(2)) { logMissingData(\"Data2\"); return false; }"), "AV_04 60-minute swings from PRICEACTION Fractal on Data2; closed 60-minute bars through HtfClosedBar(2; Data2 guard");
		{
			string cb = MethodBody(av04, @"void\s+CalcBar\s*\(\s*\)");
			int roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), day = cb.IndexOf("m_s.DayReset();", StringComparison.Ordinal), flat = cb.IndexOf("rollFlatten(et);", StringComparison.Ordinal), h60 = cb.IndexOf("takeH60();", StringComparison.Ordinal),
				run = cb.IndexOf("runnerExit();", StringComparison.Ordinal), news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), sent = cb.IndexOf("sentCheck(pos);", StringComparison.Ordinal),
				step = cb.IndexOf("m_s.Step();", StringComparison.Ordinal), five = cb.IndexOf("m_s.OnFive(", StringComparison.Ordinal), trig = cb.IndexOf("tryTrigger(", StringComparison.Ordinal);
			Check(roll >= 0 && day > roll && flat > day && h60 > flat && run > h60 && news > run && xb > news && sent > xb && step > sent && five > step && trig > five, "AV_04 intra-bar order: rollResetOn(1), day reset, roll flatten, new 60-minute bar and runner exit, GxMinutesToNews, exitBar(), unfilled / same-bar check, 60-minute step, 5-minute pullback, trigger");
			int ret1 = cb.IndexOf("return;", StringComparison.Ordinal), ret2 = ret1 < 0 ? -1 : cb.IndexOf("return;", ret1 + 1, StringComparison.Ordinal);
			Check(roll >= 0 && ret1 < roll && (ret2 < 0 || roll < ret2), "AV_04 rollResetOn(1) runs on every closed Data1 bar, before any early return after the closed-bar test");
		}
		{
			string av04Arm = MethodBody(av04, @"void\s+arm\s*\(\s*_Av04Side\s+s\s*,\s*DateTime\s+et\s*\)");
			int av04St = av04Arm.IndexOf("!_Av04Rules.StopBeyond(side, entry, structural, tick)", StringComparison.Ordinal), av04Wd = av04Arm.IndexOf("!_Av04Rules.StopBeyond(side, entry, widened, tick)", StringComparison.Ordinal), av04Ps = av04Arm.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal);
			Check(av04St >= 0 && av04Wd > av04St && av04Ps > av04Wd && av04Arm.Substring(av04St, av04Ps - av04St).Contains("logSkip(\"stop-beyond-entry\"") && av04Arm.Substring(av04St, av04Ps - av04St).Contains("return;"),
				"AV_04 regression (AV-07 / VW-04 bug class): arm checks StopBeyond on the structural stop and the widened stop, and skips stop-beyond-entry, before proposeSize");
		}
		Check(av04.Contains("int outcome = _Av04Rules.SentOutcome(m_sent, pos, GxArmed);") && Regex.IsMatch(MethodBody(av04, @"void\s+sentCheck\s*\(\s*int\s+pos\s*\)"), @"exitDisarm\(\);[\s\S]*""unfilled"""), "AV_04 market-entry check after exitBar(): unfilled (GxArmed while flat) -> exitDisarm() and unfilled; filled and closed on the fill bar -> a completed trade");
		Check(Regex.IsMatch(MethodBody(av04, @"void\s+runnerExit\s*\(\s*\)"), @"GxInvalidate = true;") && Regex.IsMatch(MethodBody(av04, @"void\s+rollFlatten\s*\(\s*DateTime\s+et\s*\)"), @"_Av04Rules\.RollFlattenDue\([\s\S]*GxInvalidate = true;"), "AV_04 runner exit and pre-splice roll flatten through GxInvalidate");
		Check(av04.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;") && av04.Contains("IsRollWindow(day) || rollOn(1)") && av04.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "AV_04 event calendar enabled in Create(); roll gate IsRollWindow(day) || rollOn(1); Table rolls");
		Check(Regex.IsMatch(av04, @"\[Input\]\s*public\s+ESide\s+Side\b") && av04.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && av04.Contains("throw new ArgumentException(\"_AV_04_AVWAPHandoffContinuation: invalid inputs"), "AV_04 nested ESide; invalid inputs throw");
		int av04If = av04.IndexOf("#if !AV04_OFFMC", StringComparison.Ordinal), av04RulesAt = av04.IndexOf("internal static class _Av04Rules", StringComparison.Ordinal), av04ClassAt = av04.IndexOf("public class _AV_04_AVWAPHandoffContinuation", StringComparison.Ordinal);
		Check(av04If > 0 && av04RulesAt > 0 && av04RulesAt < av04If && av04ClassAt > av04If && av04.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "AV_04 the internal _Av04Rules sits outside #if !AV04_OFFMC and the strategy class inside it (tests/Av04Tests)");
		Check(av04raw.Contains("// Rules version: specs/strategies/47-av-04-avwap-handoff-continuation.md Rev 1.2") && av04.Contains("private const string RulesVersion = \"spec47-rev1.2\";")
			&& av04raw.Contains("// Chart: Data1 = 1-minute. Data2 = 60-minute (swings, AV1 / AV2, ATR60). Data3 = 1-day (ADV20, AdvDataStream).") && av04raw.Contains("Hold up to 5 sessions (MaxHoldDays is 4 sessions after the entry session)"), "AV_04 header names spec 47 Rev 1.2; header section 8 chart line; exit-orders hold line");
		// DV-06 full-spec rebuild (spec 48 Rev 1.2, Batch 16): rebuilt in place (file and class kept), nested ESide and Long / Short pairs, PortfolioFamily = DV,
		// the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), limit DV06LE / DV06SE entries (Contracts.UserSpecified) through entryOpen(),
		// no Gate / hostGate / entryCutoff / sandboxBook / m_resting, the structural and the widened stop checked (StopOk) before proposeSize, the limit resent only on
		// RTH value bars (IsRthValueBarEt, no IsRth()), exitDisarm through the book's cancel path, M-DAILY on Data2, the event calendar enabled, _Dv06Rules / _Dv06Book
		// outside #if !DV06_OFFMC.
		string dv06raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_DV_06_", StringComparison.Ordinal)));
		string dv06 = Regex.Replace(dv06raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(dv06, @"public class _DV_06_EndOfTrend : _VolumeProfileFuturesBase\b") && dv06.Contains("[IOGMode(IOGMode.Disabled)]"), "DV_06 rebuilt in place: class _DV_06_EndOfTrend on _VolumeProfileFuturesBase, IOG disabled (spec 48 section 14 item 11)");
		Check(dv06.Contains("protected override string PortfolioFamily { get { return \"DV\"; } }"), "DV_06 sets PortfolioFamily = DV");
		Check(Regex.Matches(dv06, @"optionalCostFloor\(").Count == 1 && dv06.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !dv06.Contains("requireCostFloor(")
			&& dv06.Contains("m_floorResolved = false;") && Regex.IsMatch(dv06, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "DV_06 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(dv06.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, \"DV06LE\", EOrderAction.Buy))") && dv06.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, \"DV06SE\", EOrderAction.SellShort))")
			&& Regex.Matches(dv06, @"OrderCreator\.").Count == 2 && dv06.Contains("GxOrderPrefix = \"DV06\"; createGxOrders();") && !dv06.Contains("sendExits"), "DV_06 orders: DV06LE / DV06SE limits on both sides; exits are GX's");
		Check(dv06.Contains("(entryOpen() ? m_le : null)?.Send(m_bk.Edge, m_bk.Q);") && dv06.Contains("(entryOpen() ? m_se : null)?.Send(m_bk.Edge, m_bk.Q);") && Regex.Matches(dv06, @"\.Send\(").Count == 2
			&& dv06.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && dv06.Contains("proposeSize(side, entry, structural, widened)"), "DV_06 entries sent only through entryOpen(), sized by the 4-argument proposeSize");
		Check(!Regex.IsMatch(dv06, @"\bhostGate\b|\bGate\b|ExitMode|entryGateNeeds|entryCutoff|honorExit|\bsized\(|\bwiden\(|sandboxBook|RestingEntry|m_resting") && !dv06.Contains("IsRth()") && dv06.Contains("IsRthValueBarEt(et)"),
			"DV_06 port gate / book / exit helpers dropped; RTH by ET close time (IsRthValueBarEt), never IsRth()");
		string dv06Arm = MethodBody(dv06, @"void\s+tryArm\s*\(\s*_Dv06Bar\s+b\s*,[^)]*\)");
		int dv06St = dv06Arm.IndexOf("!_Dv06Rules.StopOk(side, Edge, Structural, Tick)", StringComparison.Ordinal), dv06Wd = dv06Arm.IndexOf("!_Dv06Rules.StopOk(side, Edge, Stop, Tick)", StringComparison.Ordinal), dv06Ps = dv06Arm.IndexOf("size(side, Edge, Structural, Stop)", StringComparison.Ordinal);
		Check(dv06St >= 0 && dv06Wd > dv06St && dv06Ps > dv06Wd && dv06Arm.Substring(dv06St, dv06Ps - dv06St).Contains("ev(\"stop-beyond-entry\""),
			"DV_06 regression (AV-07 / VW-04 bug class): the arm checks StopOk on the structural stop and the widened stop, and skips stop-beyond-entry, before proposeSize");
		string dv06Life = MethodBody(dv06, @"void\s+Lifecycle\s*\(\s*_Dv06Bar\s+b\s*,[^)]*\)");
		int dv06Pause = dv06Life.IndexOf("if (b.Blackout || b.News || !b.Rth)", StringComparison.Ordinal), dv06Send = dv06Life.IndexOf("Act |= _Dv06Act.SendLimit;", StringComparison.Ordinal);
		Check(dv06Pause >= 0 && dv06Send > dv06Pause && dv06Life.IndexOf("if (!b.EntryOpen) { cancel(\"entry-expired\"", StringComparison.Ordinal) >= 0 && dv06Life.IndexOf("cancel(\"size-0\"", StringComparison.Ordinal) > dv06Pause,
			"DV_06 the pending limit is resent only on RTH value bars inside the entry window (paused otherwise), cancelled at the cut-off and on size-0");
		Check(MethodBody(dv06, @"void\s+cancel\s*\(\s*string\s+key\s*,\s*string\s+detail\s*\)").Contains("Act |= _Dv06Act.Disarm;") && Regex.IsMatch(MethodBody(dv06, @"void\s+act\s*\(\s*_Dv06Bar\s+b\s*\)"), @"_Dv06Act\.Disarm\) != 0 && GxArmed && StrategyInfo\.MarketPosition == 0\) exitDisarm\(\);"),
			"DV_06 every cancel path disarms GX while flat (exitDisarm)");
		Check(dv06.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;") && dv06.Contains("IsRollWindow(day) || rollOn(1)") && dv06.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;")
			&& dv06.Contains("RangeProfiles.enabled = true;") && dv06.Contains("DailyConfig.dataStream = 2; DailyConfig.atrLength = _Dv06Rules.AtrLength;"), "DV_06 event calendar, roll gate and Table, range profiles, M-DAILY on Data2");
		string dv06Cb = MethodBody(dv06, @"void\s+CalcBar\s*\(\s*\)");
		Check(dv06Cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal) >= 0 && dv06Cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal) < dv06Cb.IndexOf("if (!m_cfgLogged)", StringComparison.Ordinal)
			&& dv06Cb.IndexOf("m_bk.Lifecycle(b, sizeFor)", StringComparison.Ordinal) < dv06Cb.IndexOf("exitBar();", StringComparison.Ordinal) && dv06Cb.IndexOf("m_bk.SetupStep(b, sizeFor)", StringComparison.Ordinal) > dv06Cb.IndexOf("exitBar();", StringComparison.Ordinal),
			"DV_06 intra-bar order: rollResetOn(1) first, the lifecycle before exitBar(), the window-start setup after it");
		Check(Regex.IsMatch(dv06, @"\[Input\]\s*public\s+ESide\s+Side\b") && dv06.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && dv06.Contains("throw new ArgumentException(\"_DV_06_EndOfTrend: invalid inputs"), "DV_06 nested ESide; invalid inputs throw");
		int dv06If = dv06.IndexOf("#if !DV06_OFFMC", StringComparison.Ordinal), dv06RulesAt = dv06.IndexOf("internal static class _Dv06Rules", StringComparison.Ordinal), dv06BookAt = dv06.IndexOf("internal sealed class _Dv06Book", StringComparison.Ordinal), dv06ClassAt = dv06.IndexOf("public class _DV_06_EndOfTrend", StringComparison.Ordinal);
		Check(dv06If > 0 && dv06RulesAt > 0 && dv06RulesAt < dv06If && dv06BookAt > 0 && dv06BookAt < dv06If && dv06ClassAt > dv06If && dv06.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "DV_06 the internal _Dv06Rules / _Dv06Book sit outside #if !DV06_OFFMC and the strategy class inside it (tests/Dv06Tests)");
		Check(dv06raw.Contains("// Rules version: specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md Rev 1.2") && dv06.Contains("private const string RulesVersion = \"spec48-rev1.2\";")
			&& dv06raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "DV_06 header names spec 48 Rev 1.2; header section 8 chart line");
		// PS-13 full-spec rebuild (spec 49 Rev 1.2, Batch 16): rebuilt in place (file and class kept), nested ESide / EEntryMode / ELevelMode and the StopAtrFrac Long / Short
		// pair, PortfolioFamily = PS, the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS13LE / PS13SE limit entries (Hl variant: stop entries of the
		// same names, Contracts.UserSpecified) through entryOpen(), GX exits only (no sendExits / host exit orders / flatAt / sandboxBook / RestingEntry / own daily ATR),
		// M-DAILY ATR200d on Data3 (atrLength 200), StopOk on the structural and the widened stop inside Arm before any proposeSize, sends only inside the RTH value-bar
		// window (IsRthValueBarEt), exitDisarm() in the one cancel helper, rollResetOn(1) before any early return, the event calendar enabled, the Data2 guard kept,
		// _Ps13Rules / _Ps13Book outside #if !PS13_OFFMC.
		string ps13raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_13_", StringComparison.Ordinal)));
		string ps13 = Regex.Replace(ps13raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps13, @"public class _PS_13_RotationVolumeLevel : _VolumeProfileFuturesBase\b") && ps13.Contains("[IOGMode(IOGMode.Disabled)]"), "PS_13 rebuilt in place: class _PS_13_RotationVolumeLevel on _VolumeProfileFuturesBase, IOG disabled (spec 49 section 14 item 12)");
		Check(ps13.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_13 sets PortfolioFamily = PS");
		Check(Regex.Matches(ps13, @"optionalCostFloor\(").Count == 1 && ps13.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !ps13.Contains("requireCostFloor(")
			&& ps13.Contains("m_floorResolved = false;") && Regex.IsMatch(ps13, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_13 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(ps13.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, \"PS13LE\", EOrderAction.Buy))") && ps13.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, \"PS13SE\", EOrderAction.SellShort))")
			&& ps13.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS13LE\", EOrderAction.Buy))") && ps13.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS13SE\", EOrderAction.SellShort))")
			&& Regex.Matches(ps13, @"OrderCreator\.").Count == 4 && !Regex.IsMatch(ps13, @"OrderCreator\.Market") && ps13.Contains("GxOrderPrefix = \"PS13\"; createGxOrders();"), "PS_13 orders: PS13LE / PS13SE limit and Hl stop entries only; exits are GX's (no host exit orders)");
		Check(!Regex.IsMatch(ps13, @"sendExits|\bflatAt\(|sandboxBook|RestingEntry|m_resting|stepDailyAtr|atrDaily\(|\bm_tr\b|sizeEntry|PS13LS""|PS13LT""|PS13LX""|\bhostGate\b|entryGateNeeds") && !ps13.Contains("IsRth()") && ps13.Contains("IsRthValueBarEt("),
			"PS_13 port helpers dropped (sendExits, host exit orders, flatAt, sandboxBook / RestingEntry, own daily ATR, 3-argument sizeEntry); RTH by ET close time (no IsRth())");
		Check(ps13.Contains("(entryOpen() ? m_leLmt : null)?.Send(level, m_q);") && ps13.Contains("(entryOpen() ? m_seLmt : null)?.Send(level, m_q);") && ps13.Contains("(entryOpen() ? m_leStp : null)?.Send(stopPx, m_q);")
			&& ps13.Contains("(entryOpen() ? m_seStp : null)?.Send(stopPx, m_q);") && Regex.Matches(ps13, @"\.Send\(").Count == 4 && ps13.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }")
			&& ps13.Contains("return proposeSize(side, entry, m_bk.Structural, m_bk.Widened);"), "PS_13 entries: sent only through entryOpen(), sized by the 4-argument proposeSize at each send");
		Check(ps13.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 200; DailyConfig.atrRestartOnRoll = false;") && ps13.Contains("DailyContext.Atr20d") && ps13.Contains("RangeProfiles.enabled = true;")
			&& ps13.Contains("HtfStreams = new[] { Ds15 };") && ps13.Contains("RangeProfileAfter(1, boxStart, boxEnd)") && ps13.Contains("if (!IsExist(Ds15)) logMissingData(\"Data2\");"), "PS_13 M-DAILY ATR200d on Data3, range profiles, closed 15-minute Data2 bars, Data2 guard kept");
		Check(ps13.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps13.Contains("GxConfig.FlatByHHMM = -1;") && ps13.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps13.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& ps13.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps13.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps13.Contains("GxConfig.MaxHoldDays = 0;") && ps13.Contains("mkt.BarMinutes = barMinutes(1);"),
			"PS_13 GX: FlatBy -1, SingleTarget in Points, BreakEven Off, no trail, MaxHoldDays 0, Data1 bar minutes");
		{
			string cb = MethodBody(ps13, @"void\s+CalcBar\s*\(\s*\)");
			int status = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), sess = cb.IndexOf("m_bk.Session(b);", StringComparison.Ordinal),
				life = cb.IndexOf("m_bk.Step(b, sizeFor);", StringComparison.Ordinal), news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal),
				fx = cb.IndexOf("m_bk.FillAndExit();", StringComparison.Ordinal), guard = cb.IndexOf("logMissingData(\"Data2\")", StringComparison.Ordinal), s15 = cb.IndexOf("step15(b);", StringComparison.Ordinal), send = cb.IndexOf("sendEntry();", StringComparison.Ordinal);
			int firstReturn = status < 0 ? -1 : cb.IndexOf("return;", status + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
			Check(status >= 0 && roll > status && (firstReturn < 0 || roll < firstReturn), "PS_13 rollResetOn(1) on every closed Data1 bar before any early return");
			Check(sess > roll && life > sess && news > life && xb > news && fx > xb && guard > fx && s15 > guard && send > s15, "PS_13 intra-bar order: roll reset, session count, pending lifecycle, GxMinutesToNews, exitBar, same-bar fill and exit, Data2 guard, new 15-minute bar, entry send");
			Check(cb.Contains("if (!GxArmed)") && cb.Contains("bool defer = pos == 0 && m_bk.WorkingReached(b);"), "PS_13 same-bar fill and exit judged after exitBar() (GX drops the arm there): the level stays spent and is never re-sent");
		}
		{
			string arm = MethodBody(ps13, @"bool\s+Arm\s*\(\s*_Ps13Bar\s+b\s*,[^)]*\)");
			int st = arm.IndexOf("!_Ps13Rules.StopOk(side, level, structural, Tick)", StringComparison.Ordinal), wd = arm.IndexOf("!_Ps13Rules.StopOk(side, level, widened, Tick)", StringComparison.Ordinal),
				skip = arm.IndexOf("clear(\"stop-beyond-entry\"", StringComparison.Ordinal), sz = arm.IndexOf("send(b, size, false)", StringComparison.Ordinal);
			Check(st >= 0 && wd > st && skip > wd && sz > skip, "PS_13 regression (AV-07 / VW-04 bug class): Arm checks StopOk on the structural and the widened stop against the planned entry and skips stop-beyond-entry before any send / proposeSize");
			string hl = MethodBody(ps13, @"void\s+hl\s*\(\s*_Ps13Bar\s+b\s*,[^)]*\)");
			int hst = hl.IndexOf("!_Ps13Rules.StopOk(Side, entry, Structural, Tick)", StringComparison.Ordinal), hwd = hl.IndexOf("!_Ps13Rules.StopOk(Side, entry, Widened, Tick)", StringComparison.Ordinal), hsd = hl.IndexOf("send(b, size, false)", StringComparison.Ordinal);
			Check(hst >= 0 && hwd > hst && hsd > hwd, "PS_13 Hl variant: StopOk on both stops against the stop-entry price before the send");
		}
		Check(Regex.IsMatch(MethodBody(ps13, @"void\s+cancelEntry\s*\(\s*\)"), @"if \(GxArmed && StrategyInfo\.MarketPosition == 0\) exitDisarm\(\);\s*m_restQty = 0;") && Regex.Matches(ps13, @"\bexitDisarm\(\)").Count == 1
			&& Regex.IsMatch(MethodBody(ps13, @"void\s+flushEvents\s*\(\s*_Ps13Bar\s+b\s*\)"), @"cancelEntry\(\);"), "PS_13 every cancel path (the setup's Disarm) goes through cancelEntry(): exitDisarm() while GX is armed and flat, m_restQty cleared");
		Check(ps13.Contains("return rthValueBar && closeEt >= EntryStart && entryOpen;") && ps13.Contains("if (plan || m_q != m_restQty || !GxArmed)"), "PS_13 entry window: RTH value bar, ET close >= 09:45, entryOpen() (never the evening session); exitPlan again only when q changed or GX is not armed");
		Check(ps13.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;") && ps13.Contains("IsRollWindow(day) || rollOn(1)") && ps13.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"),
			"PS_13 event calendar enabled in Create(); roll gate IsRollWindow(day) || rollOn(1); Table rolls");
		Check(Regex.IsMatch(ps13, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps13.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && ps13.Contains("public enum EEntryMode { Limit, Hl }") && ps13.Contains("public enum ELevelMode { Poc, HvnNearEdge }")
			&& ps13.Contains("throw new ArgumentException(\"_PS_13_RotationVolumeLevel: invalid inputs"), "PS_13 nested ESide / EEntryMode / ELevelMode; invalid inputs throw");
		int ps13If = ps13.IndexOf("#if !PS13_OFFMC", StringComparison.Ordinal), ps13RulesAt = ps13.IndexOf("internal static class _Ps13Rules", StringComparison.Ordinal), ps13BookAt = ps13.IndexOf("internal sealed class _Ps13Book", StringComparison.Ordinal), ps13ClassAt = ps13.IndexOf("public class _PS_13_RotationVolumeLevel", StringComparison.Ordinal);
		Check(ps13If > 0 && ps13RulesAt > 0 && ps13RulesAt < ps13If && ps13BookAt > 0 && ps13BookAt < ps13If && ps13ClassAt > ps13If && ps13.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_13 the internal _Ps13Rules / _Ps13Book sit outside #if !PS13_OFFMC and the strategy class inside it (tests/Ps13Tests)");
		Check(ps13raw.Contains("// Rules version: specs/strategies/49-ps-13-volume-accumulation-breakout-first-touch.md Rev 1.2") && ps13.Contains("private const string RulesVersion = \"spec49-rev1.2\";")
			&& ps13raw.Contains("// Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (ADV20, AdvDataStream)."), "PS_13 header names spec 49 Rev 1.2; header section 8 chart line");
		// SW-04 full-spec rebuild (spec 52 Rev 1.2, Batch 17): rebuilt in place (file and class kept), nested ESide / ESw04PocExit, PortfolioFamily = SW, the no-cost-row
		// Warning once (optionalCostFloor(1) resolved once per run), market SW04LE / SW04SE entries (Contracts.UserSpecified) through entryOpen(), no Gate / hostGate /
		// host exit orders / m_held, the composite count and crossesRoll checks, GX HoldOvernight with MaxHoldDays = HoldSessions - 1, GxInvalidate set by the RTH-close
		// POC exit and cleared by the strategy itself when flat, the unfilled-entry disarm right after exitBar(), StopOk on both stops before proposeSize, M-DAILY on
		// Data2, the event calendar enabled, RTH by IsRthValueBarEt (no IsRth()), _Sw04Rules / _Sw04Book outside #if !SW04_OFFMC.
		string sw04raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_SW_04_", StringComparison.Ordinal)));
		string sw04 = Regex.Replace(sw04raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(sw04, @"public class _SW_04_MultiDayP : _VolumeProfileFuturesBase\b") && sw04.Contains("[IOGMode(IOGMode.Disabled)]"), "SW_04 rebuilt in place: class _SW_04_MultiDayP on _VolumeProfileFuturesBase, IOG disabled (spec 52 section 14 item 10)");
		Check(sw04.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "SW_04 sets PortfolioFamily = SW");
		Check(Regex.Matches(sw04, @"optionalCostFloor\(").Count == 1 && sw04.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !sw04.Contains("requireCostFloor(")
			&& sw04.Contains("m_floorResolved = false;") && Regex.IsMatch(sw04, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "SW_04 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(sw04.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW04LE\", EOrderAction.Buy))") && sw04.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW04SE\", EOrderAction.SellShort))")
			&& Regex.Matches(sw04, @"OrderCreator\.").Count == 2 && sw04.Contains("GxOrderPrefix = \"SW04\"; createGxOrders();") && !Regex.IsMatch(sw04, @"sendExits|SW04LS""|SW04LX""|\bm_ls\b|\bm_lx\b"), "SW_04 orders: market SW04LE / SW04SE on both sides; no host stop / exit orders (exits are GX's)");
		Check(sw04.Contains("(entryOpen() ? m_le : null)?.Send(m_bk.Q);") && sw04.Contains("(entryOpen() ? m_se : null)?.Send(m_bk.Q);") && Regex.Matches(sw04, @"\.Send\(").Count == 2
			&& sw04.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && sw04.Contains("proposeSize(side, entry, structural, widened)"), "SW_04 entries sent only through entryOpen(), sized by the 4-argument proposeSize");
		Check(!Regex.IsMatch(sw04, @"\bhostGate\b|\bGate\b|ExitMode|entryGateNeeds|entryCutoff|honorExit|\bsized\(|\bwiden\(|sandboxBook|m_resting|m_restPx|\bm_held\b|\bm_armed\b|\bm_entry\b") && !sw04.Contains("IsRth()") && sw04.Contains("IsRthValueBarEt(et)"),
			"SW_04 port's Gate / ExitMode / hostGate / sized / widen / m_held / m_armed / m_rest* dropped; RTH by IsRthValueBarEt, never IsRth()");
		Check(sw04.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = _Sw04Rules.AtrLength; DailyConfig.atrRestartOnRoll = false;") && Regex.Matches(sw04, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;").Count == 2,
			"SW_04 M-DAILY ATR20d on Data2; Own RTH profiles in Create() and StartCalc");
		Check(sw04.Contains("try { own = OwnCompletedProfiles(n); }") && sw04.Contains("if (e != null && !e.isPartial) b.NonPartial++;") && sw04.Contains("if (b.NonPartial >= n) { try { comp = Composite(1, n); }") && sw04.Contains("b.CrossesRoll = comp != null && comp.crossesRoll;")
			&& sw04.Contains("if (completedNonPartial < CompositeSessions) return \"warmup\";") && sw04.Contains("if (crossesRoll) return \"composite-crosses-roll\";") && sw04.Contains("public const int CompositeSessions = 3;"), "SW_04 composite: 3 non-partial completed Own RTH profiles (warmup), Composite(1, 3), crossesRoll (composite-crosses-roll)");
		Check(sw04.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && sw04.Contains("GxConfig.MaxHoldDays = HoldSessions - 1;") && !sw04.Contains("ESessionExit.FlatBy") && sw04.Contains("GxConfig.TargetMode = ETargetMode.None;")
			&& sw04.Contains("GxConfig.BreakEven = EBreakEven.Off;") && sw04.Contains("GxConfig.TrailMode = ETrailMode.None;") && sw04.Contains("GxConfig.FlatByHHMM = -1;") && sw04.Contains("mkt.BarMinutes = barMinutes(1);"),
			"SW_04 GX: HoldOvernight kept with MaxHoldDays = HoldSessions - 1, no target / BE / trail, FlatByHHMM -1, Data1 bar minutes");
		{
			string cb = MethodBody(sw04, @"void\s+CalcBar\s*\(\s*\)");
			int status = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal), begin = cb.IndexOf("m_bk.Begin(day, rollReset,", StringComparison.Ordinal),
				poc = cb.IndexOf("if (!GxInvalidate && m_bk.PocExitDue(b)) { GxInvalidate = true;", StringComparison.Ordinal), clr = cb.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal),
				news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), held = cb.IndexOf("if (pos != 0) { afterExitBar();", StringComparison.Ordinal),
				unf = cb.IndexOf("m_bk.AfterExitFlat(GxArmed);", StringComparison.Ordinal), eval = cb.IndexOf("m_bk.Evaluate(b, sizeFor);", StringComparison.Ordinal);
			int firstReturn = status < 0 ? -1 : cb.IndexOf("return;", status + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
			Check(status >= 0 && roll > status && begin > roll && (firstReturn < 0 || begin < firstReturn), "SW_04 rollResetOn(1) on every closed Data1 bar before any early return");
			Check(poc > begin && clr > poc && news > clr && xb > news && held > xb && unf > held && eval > unf, "SW_04 intra-bar order: roll / day reset, POC exit (GxInvalidate) or GxInvalidate cleared when flat, GxMinutesToNews, exitBar, position-open return, unfilled disarm, decision");
			Check(sw04.Contains("if ((m_bk.Act & _Sw04Act.Disarm) != 0 && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && sw04.Contains("ev(\"unfilled\""), "SW_04 an unfilled market entry drops the GX arm while flat (unfilled)");
			Check(Regex.Matches(sw04, @"GxInvalidate = false;").Count >= 2 && MethodBody(sw04, @"void\s+onFlat\s*\(\s*\)").Contains("GxInvalidate = false;"), "SW_04 GxInvalidate is cleared by the strategy itself whenever flat and at the exit (as AV-02; the base never clears it)");
		}
		{
			string ev = MethodBody(sw04, @"void\s+Evaluate\s*\(\s*_Sw04Bar\s+b\s*,[^)]*\)");
			int st = ev.IndexOf("!_Sw04Rules.StopOk(side, Entry, Structural, Tick)", StringComparison.Ordinal), wd = ev.IndexOf("!_Sw04Rules.StopOk(side, Entry, Stop, Tick)", StringComparison.Ordinal),
				skip = ev.IndexOf("ev(\"stop-beyond-entry\"", StringComparison.Ordinal), sz = ev.IndexOf("size(side, Entry, Structural, Stop)", StringComparison.Ordinal);
			Check(st >= 0 && wd > st && skip > wd && sz > skip, "SW_04 regression (AV-07 / VW-04 bug class): Evaluate checks StopOk on the structural and the widened stop against the planned entry and skips stop-beyond-entry before proposeSize");
		}
		Check(sw04.Contains("b.PocExitBar = _Sw04Rules.IsPocExitBar(b.Rth, b.CloseEt, RthValueEndEt(day));") && sw04.Contains("return side > 0 ? close < poc : side < 0 && close > poc;"), "SW_04 POC exit on the last RTH value bar (RTH close, early-close aware), strictly beyond the frozen POC");
		Check(sw04.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;") && sw04.Contains("IsRollWindow(day) || rollOn(1)") && sw04.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"),
			"SW_04 event calendar enabled in Create(); roll gate IsRollWindow(day) || rollOn(1); Table rolls");
		Check(Regex.IsMatch(sw04, @"\[Input\]\s*public\s+ESide\s+Side\b") && sw04.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && sw04.Contains("public enum ESw04PocExit { RthClose, Off }") && sw04.Contains("throw new ArgumentException(\"_SW_04_MultiDayP: invalid inputs"),
			"SW_04 nested ESide / ESw04PocExit; invalid inputs throw");
		int sw04If = sw04.IndexOf("#if !SW04_OFFMC", StringComparison.Ordinal), sw04RulesAt = sw04.IndexOf("internal static class _Sw04Rules", StringComparison.Ordinal), sw04BookAt = sw04.IndexOf("internal sealed class _Sw04Book", StringComparison.Ordinal), sw04ClassAt = sw04.IndexOf("public class _SW_04_MultiDayP", StringComparison.Ordinal);
		Check(sw04If > 0 && sw04RulesAt > 0 && sw04RulesAt < sw04If && sw04BookAt > 0 && sw04BookAt < sw04If && sw04ClassAt > sw04If && sw04.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "SW_04 the internal _Sw04Rules / _Sw04Book sit outside #if !SW04_OFFMC and the strategy class inside it (tests/Sw04Tests)");
		Check(sw04raw.Contains("// Rules version: specs/strategies/52-sw-04-multi-day-p-profile-hold.md Rev 1.2") && sw04.Contains("private const string RulesVersion = \"spec52-rev1.2\";")
			&& sw04raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream).") && sw04raw.Contains("owner decision 2026-11-22: keep holding overnight") && sw04raw.Contains("HoldSessions = 3 closes at the flat-by of the 2nd trading session after the entry session"),
			"SW_04 header names spec 52 Rev 1.2; header section 8 chart line; section 13 overnight-hold ruling and the HoldSessions deadline sentence");
		// DV-07 full-spec rebuild (spec 53 Rev 1.2, Batch 17): rebuilt in place (file and class kept), nested ESide / EDv07Balance, PortfolioFamily = DV, the no-cost-row
		// Warning once (optionalCostFloor(1) resolved once per run), DV07LE / DV07SE limit entries (Contracts.UserSpecified) through entryOpen(), at most one entry Send per
		// bar with the equal-distance tie-break on the side of the RTH open, GX exits only, no Gate / hostGate / entryCutoff / sandboxBook / m_resting, StopOk on the
		// structural and the widened stop in Form before any proposeSize, M-DAILY on Data2, the composite count and crossesRoll checks, the event calendar enabled, RTH by
		// IsRthValueBarEt (never IsRth()), no Data2 guard, _Dv07Rules / _Dv07Book outside #if !DV07_OFFMC.
		string dv07raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_DV_07_", StringComparison.Ordinal)));
		string dv07 = Regex.Replace(dv07raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(dv07, @"public class _DV_07_RotationDoubleDistribution : _VolumeProfileFuturesBase\b") && dv07.Contains("[IOGMode(IOGMode.Disabled)]"), "DV_07 rebuilt in place: class _DV_07_RotationDoubleDistribution on _VolumeProfileFuturesBase, IOG disabled (spec 53 section 14 item 10)");
		Check(dv07.Contains("protected override string PortfolioFamily { get { return \"DV\"; } }"), "DV_07 sets PortfolioFamily = DV");
		Check(Regex.Matches(dv07, @"optionalCostFloor\(").Count == 1 && dv07.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !dv07.Contains("requireCostFloor(")
			&& dv07.Contains("m_floorResolved = false;") && Regex.IsMatch(dv07, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "DV_07 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(dv07.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, \"DV07LE\", EOrderAction.Buy))") && dv07.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, \"DV07SE\", EOrderAction.SellShort))")
			&& Regex.Matches(dv07, @"OrderCreator\.").Count == 2 && dv07.Contains("GxOrderPrefix = \"DV07\"; createGxOrders();") && !dv07.Contains("sendExits"), "DV_07 orders: DV07LE / DV07SE limits on both sides; exits are GX's");
		string dv07Send = MethodBody(dv07, @"void\s+sendEntry\s*\(\s*_Dv07Bar\s+b\s*\)");
		Check(dv07Send.Contains("if (side > 0) (entryOpen() ? m_le : null)?.Send(lower, m_q);") && dv07Send.Contains("else (entryOpen() ? m_se : null)?.Send(upper, m_q);") && Regex.Matches(dv07, @"\.Send\(").Count == 2
			&& dv07.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && dv07.Contains("proposeSize(side, entry, m_bk.StructOf(side), m_bk.WideOf(side))"),
			"DV_07 at most one entry Send per bar (one if / else pair for the book's WorkSide), only through entryOpen(), sized by the 4-argument proposeSize");
		string dv07Pick = MethodBody(dv07, @"int\s+PickSend\s*\([^)]*\)");
		Check(dv07Pick.Contains("if (dl < du - Eps) return +1;") && dv07Pick.Contains("if (du < dl - Eps) return -1;") && dv07Pick.Contains("return rthOpen > (lower + upper) / 2 ? -1 : +1;"),
			"DV_07 one order per bar: the level nearer the close; equal distance goes to the RTH open's side (above the midpoint: upper / short; below or at it: lower / long) (spec 53 Rev 1.1 section 4 step 6)");
		Check(!Regex.IsMatch(dv07, @"\bhostGate\b|\bGate\b|ExitMode|entryGateNeeds|entryCutoff|honorExit|\bsized\(|\bwiden\(|sandboxBook|RestingEntry|m_resting|rollSkip|HoldOvernight") && !dv07.Contains("IsRth()") && dv07.Contains("IsRthValueBarEt(et)") && !dv07.Contains("logMissingData("),
			"DV_07 port gate / book / exit / roll helpers and the unused HoldOvernight branch dropped; RTH by ET close time (IsRthValueBarEt), never IsRth(); no Data2 guard");
		string dv07Form = MethodBody(dv07, @"bool\s+Form\s*\([^)]*\)");
		int dv07St = dv07Form.IndexOf("!_Dv07Rules.StopOk(s, level, st, Tick)", StringComparison.Ordinal), dv07Wd = dv07Form.IndexOf("!_Dv07Rules.StopOk(s, level, wd, Tick)", StringComparison.Ordinal);
		string dv07Cb = MethodBody(dv07, @"void\s+CalcBar\s*\(\s*\)");
		int dv07FormAt = dv07Cb.IndexOf("formLevels(b);", StringComparison.Ordinal), dv07StepAfter = dv07Cb.IndexOf("m_bk.Step(b, sizeFor);", dv07FormAt < 0 ? 0 : dv07FormAt, StringComparison.Ordinal);
		Check(dv07St >= 0 && dv07Wd > dv07St && dv07Form.Substring(dv07St).Contains("spend(s, \"stop-beyond-entry\"") && !dv07Form.Contains("size(") && dv07FormAt > 0 && dv07StepAfter > dv07FormAt,
			"DV_07 regression (AV-07 / VW-04 bug class): Form checks StopOk on the structural and the widened stop and spends stop-beyond-entry before any proposeSize (sizing only in the later Step)");
		string dv07First = MethodBody(dv07, @"void\s+firstSend\s*\([^)]*\)");
		Check(dv07First.IndexOf("\"crossed-before-window\"", StringComparison.Ordinal) >= 0 && dv07First.IndexOf("\"touch-unfilled\"", StringComparison.Ordinal) > dv07First.IndexOf("\"crossed-before-window\"", StringComparison.Ordinal),
			"DV_07 first send: crossed-before-window, then the first-send bar's own touch spends (touch-unfilled) before any sizing (PS-13 Rev 1.3 semantics)");
		string dv07Lv = MethodBody(dv07, @"void\s+formLevels\s*\(\s*_Dv07Bar\s+b\s*\)");
		Check(dv07Lv.Contains("OwnCompletedProfiles(n)") && dv07Lv.Contains("!e.isPartial") && dv07Lv.Contains("Composite(1, n)") && dv07Lv.Contains("_Dv07Rules.ContextKey(nonPartial, n, comp != null, crosses, atr)")
			&& dv07.Contains("if (crossesRoll) return \"composite-crosses-roll\";") && dv07Lv.Contains("ProfileMath.ToDense("), "DV_07 composite count (non-partial) and crossesRoll checks once per session on the first RTH value bar");
		Check(Regex.Matches(dv07, @"DailyConfig\.dataStream = 2; DailyConfig\.atrLength = 20; DailyConfig\.atrRestartOnRoll = false;").Count == 2 && Regex.Matches(dv07, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;").Count == 2,
			"DV_07 M-DAILY ATR20d on Data2 and Own RTH profiles in Create() and again in StartCalc");
		Check(dv07.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;") && dv07.Contains("IsRollWindow(day) || rollOn(1)") && dv07.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"),
			"DV_07 event calendar, roll gate and Table");
		Check(dv07Cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal) >= 0 && dv07Cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal) < dv07Cb.IndexOf("if (!m_cfgLogged)", StringComparison.Ordinal)
			&& dv07Cb.IndexOf("m_bk.Step(b, sizeFor);", StringComparison.Ordinal) < dv07Cb.IndexOf("exitBar();", StringComparison.Ordinal) && dv07FormAt > dv07Cb.IndexOf("exitBar();", StringComparison.Ordinal),
			"DV_07 intra-bar order: rollResetOn(1) first, the pending-limit lifecycle before exitBar(), the levels after it");
		Check(MethodBody(dv07, @"void\s+cancelEntry\s*\(\s*\)").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && MethodBody(dv07, @"void\s+flushEvents\s*\(\s*_Dv07Bar\s+b\s*\)").Contains("cancelEntry();"),
			"DV_07 every cancel path disarms GX while flat (exitDisarm)");
		Check(Regex.IsMatch(dv07, @"\[Input\]\s*public\s+ESide\s+Side\b") && dv07.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && dv07.Contains("public enum EDv07Balance { OpenInside, VaOverlap, Off }")
			&& dv07.Contains("throw new ArgumentException(\"_DV_07_RotationDoubleDistribution: invalid inputs"), "DV_07 nested ESide / EDv07Balance; invalid inputs throw");
		int dv07If = dv07.IndexOf("#if !DV07_OFFMC", StringComparison.Ordinal), dv07RulesAt = dv07.IndexOf("internal static class _Dv07Rules", StringComparison.Ordinal), dv07BookAt = dv07.IndexOf("internal sealed class _Dv07Book", StringComparison.Ordinal), dv07ClassAt = dv07.IndexOf("public class _DV_07_RotationDoubleDistribution", StringComparison.Ordinal);
		Check(dv07If > 0 && dv07RulesAt > 0 && dv07RulesAt < dv07If && dv07BookAt > 0 && dv07BookAt < dv07If && dv07ClassAt > dv07If && dv07.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "DV_07 the internal _Dv07Rules / _Dv07Book sit outside #if !DV07_OFFMC and the strategy class inside it (tests/Dv07Tests)");
		Check(dv07raw.Contains("// Rules version: specs/strategies/53-dv-07-double-distribution-edge-to-centre.md Rev 1.2") && dv07.Contains("private const string RulesVersion = \"spec53-rev1.2\";")
			&& dv07raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream)."), "DV_07 header names spec 53 Rev 1.2; header section 8 chart line");
		// PS-17 full-spec rebuild (spec 51 Rev 1.2, Batch 17): rebuilt in place (file and class kept), nested ESide / EPs17Variant / EPs17Target, PortfolioFamily = PS,
		// the no-cost-row Warning once (optionalCostFloor(1) resolved once per run), PS17LE / PS17SE stop entries on both sides (Contracts.UserSpecified) through entryOpen(),
		// GX exits only (SingleTarget in Points, FlatBy -1, BreakEven Off), no hostGate / sandboxBook / Data2 guard, RTH by ET close time (never IsRth()), StopOk on the
		// structural and the widened stop before proposeSize, the event calendar in Create(), ProfileMath.ProfileShape on the dense rows of the developing RTH range profile
		// (never ProfileShape(VpExtra), which is Unknown for a developing profile), _Ps17Rules / _Ps17Book outside #if !PS17_OFFMC.
		string ps17raw = File.ReadAllText(files.Find(x => Path.GetFileName(x).StartsWith("_PS_17_", StringComparison.Ordinal)));
		string ps17 = Regex.Replace(ps17raw, @"//[^\n]*", "");
		Check(Regex.IsMatch(ps17, @"public class _PS_17_DoubleDistributionWaist : _VolumeProfileFuturesBase\b") && ps17.Contains("[IOGMode(IOGMode.Disabled)]"), "PS_17 rebuilt in place: class _PS_17_DoubleDistributionWaist on _VolumeProfileFuturesBase, IOG disabled (spec 51 section 14 item 11)");
		Check(ps17.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PS_17 sets PortfolioFamily = PS");
		Check(Regex.Matches(ps17, @"optionalCostFloor\(").Count == 1 && ps17.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !ps17.Contains("requireCostFloor(")
			&& ps17.Contains("m_floorResolved = false;") && Regex.IsMatch(ps17, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "PS_17 resolves the cost floor once per run through optionalCostFloor(1) in StartCalc (one startup Warning on a no-cost row, no throw)");
		Check(ps17.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS17LE\", EOrderAction.Buy))") && ps17.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS17SE\", EOrderAction.SellShort))")
			&& Regex.Matches(ps17, @"OrderCreator\.").Count == 2 && ps17.Contains("GxOrderPrefix = \"PS17\"; createGxOrders();") && !ps17.Contains("sendExits"), "PS_17 orders: PS17LE buy stop / PS17SE sell stop on both sides; exits are GX's");
		Check(ps17.Contains("(entryOpen() ? m_le : null)?.Send(entry, m_q);") && ps17.Contains("(entryOpen() ? m_se : null)?.Send(entry, m_q);") && Regex.Matches(ps17, @"\.Send\(").Count == 2
			&& ps17.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && ps17.Contains("return proposeSize(side, entry, structural, widened);"), "PS_17 entries: sent only through entryOpen(), sized by the 4-argument proposeSize");
		Check(!Regex.IsMatch(ps17, @"\bEEntryGate\b|ExitMode|hostGate|entryGateNeeds|entryCutoff\(\)|honorExit|sandboxBook\(|m_resting|RestingEntry|\bsized\(|\bwiden\(|\blbBar\b|ringAgo|requireRing|logMissingData\("),
			"PS_17 drops Gate, ExitMode, entryGateNeeds, hostGate, entryCutoff, honorExit, sandboxBook, m_resting, sized, widen, lbBar, the ring and the unread Data2 guard (spec 51 section 12)");
		Check(ps17.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "PS_17 enables the event calendar in Create()");
		Check(!ps17.Contains("IsRth()") && ps17.Contains("b.Rth = IsRthValueBarEt(et);") && ps17.Contains("_Ps17Rules.RthFiveBar(bucket, rthStartMinute, valueEndMinute)") && ps17.Contains("int valueEnd = (int)RthValueEndEt(gx).TotalMinutes;"),
			"PS_17 RTH by ET close time and RTH 5-minute bars by ET clock bucket against the RTH value end, never IsRth()");
		Check(ps17.Contains("_ProfileMath.ProfileShape(vols, vaPercent) != _ProfileMath.Shape.Double") && ps17.Contains("ProfileMath.ToDense(prices, vols, tickSize(), out p, out v)") && !Regex.IsMatch(ps17, @"(?<![\w.])ProfileShape\(\s*\w+\s*\)")
			&& ps17.Contains("RangeProfiles.enabled = true;") && ps17.Contains("try { e = RangeProfileAfter(1, t0, t1); }"), "PS_17 shape: ProfileMath.ProfileShape on the dense rows of the developing RTH range profile, not ProfileShape(VpExtra)");
		{
			string hl = MethodBody(ps17, @"void\s+hl\s*\(\s*_Ps17Bar\s+b\s*,[^)]*\)");
			int st = hl.IndexOf("!_Ps17Rules.StopOk(Side, entry, structural, Tick) || !_Ps17Rules.StopOk(Side, entry, widened, Tick)", StringComparison.Ordinal), skip = hl.IndexOf("spend(\"stop-beyond-entry\"", StringComparison.Ordinal), sz = hl.IndexOf("size(Side, entry, structural, widened)", StringComparison.Ordinal);
			Check(st >= 0 && skip > st && sz > skip, "PS_17 regression (AV-07 / VW-04 bug class): StopOk on the structural and the widened stop against the planned entry, stop-beyond-entry before proposeSize");
		}
		{
			string cb = MethodBody(ps17, @"protected\s+override\s+void\s+CalcBar\s*\(\s*\)");
			int status = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal);
			int firstReturn = status < 0 ? -1 : cb.IndexOf("return;", status + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
			int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), fx = cb.IndexOf("m_bk.FillAndExit();", StringComparison.Ordinal), five = cb.IndexOf("m_bk.Five(", StringComparison.Ordinal), send = cb.IndexOf("sendEntry();", StringComparison.Ordinal);
			Check(status >= 0 && roll > status && (firstReturn < 0 || roll < firstReturn) && news > roll && xb > news && fx > xb && five > fx && send > five, "PS_17 intra-bar order: rollResetOn(1) before any early return, GxMinutesToNews, exitBar, same-bar fill and exit, the 5-minute setup, the entry send");
			Check(cb.Contains("if (!GxArmed)") && cb.Contains("bool defer = pos == 0 && m_bk.WorkingReached(b);"), "PS_17 same-bar fill and exit judged after exitBar() (GX drops the arm there): the setup stays spent and is never re-sent");
		}
		Check(Regex.IsMatch(MethodBody(ps17, @"void\s+cancelEntry\s*\(\s*\)"), @"if \(GxArmed && StrategyInfo\.MarketPosition == 0\) exitDisarm\(\);\s*m_restQty = 0;") && Regex.Matches(ps17, @"\bexitDisarm\(\)").Count == 1, "PS_17 every cancel goes through cancelEntry(): exitDisarm() while GX is armed and flat");
		Check(ps17.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && ps17.Contains("GxConfig.FlatByHHMM = -1;") && ps17.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && ps17.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& ps17.Contains("GxConfig.BreakEven = EBreakEven.Off;") && ps17.Contains("GxConfig.TrailMode = ETrailMode.None;") && ps17.Contains("GxConfig.MaxHoldDays = 0;") && ps17.Contains("mkt.BarMinutes = barMinutes(1);"), "PS_17 GX: FlatBy -1, SingleTarget in Points, BreakEven Off, no trail, MaxHoldDays 0, Data1 bar minutes");
		Check(ps17.Contains("IsRollWindow(day) || rollOn(1)") && ps17.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && ps17.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "PS_17 roll gate IsRollWindow(day) || rollOn(1); Table rolls, Off on a non-futures symbol");
		Check(Regex.IsMatch(ps17, @"\[Input\]\s*public\s+ESide\s+Side\b") && ps17.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && ps17.Contains("public enum EPs17Variant { Intraday, NextDay }") && ps17.Contains("public enum EPs17Target { DistExtreme, DevVah }")
			&& ps17.Contains("throw new ArgumentException(\"_PS_17_DoubleDistributionWaist: invalid inputs"), "PS_17 nested ESide / EPs17Variant / EPs17Target; invalid inputs throw");
		int ps17If = ps17.IndexOf("#if !PS17_OFFMC", StringComparison.Ordinal), ps17RulesAt = ps17.IndexOf("internal static class _Ps17Rules", StringComparison.Ordinal), ps17BookAt = ps17.IndexOf("internal sealed class _Ps17Book", StringComparison.Ordinal), ps17ClassAt = ps17.IndexOf("public class _PS_17_DoubleDistributionWaist", StringComparison.Ordinal);
		Check(ps17If > 0 && ps17RulesAt > 0 && ps17RulesAt < ps17If && ps17BookAt > 0 && ps17BookAt < ps17If && ps17ClassAt > ps17If && ps17.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "PS_17 the internal _Ps17Rules / _Ps17Book sit outside #if !PS17_OFFMC and the strategy class inside it (tests/Ps17Tests)");
		Check(ps17raw.Contains("// Rules version: specs/strategies/51-ps-17-double-distribution-waist.md Rev 1.2") && ps17.Contains("private const string RulesVersion = \"spec51-rev1.2\";")
			&& ps17raw.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).") && ps17raw.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table"), "PS_17 header names spec 51 Rev 1.2; header section 8 chart line; header roll line");
		foreach (string inp in new[] { "Side", "Variant", "TargetMode", "WaistTolFrac", "HlBars", "StopFrac", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
		{
			string blk = "";
			foreach (Match m in Regex.Matches(ps17raw, @"// Input: [^\n]*\n((?://[^\n]*\n){7})"))
				if (Regex.IsMatch(m.Value.Substring(0, m.Value.IndexOf('\n')), @"\b" + inp + @"\b")) { blk = m.Groups[1].Value; break; }
			Check(blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("\u2014"),
				"PS_17 header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
	}

	// Runs the compiled skip-log pieces: the budget decision and its detail (the PS-23 IC 25,000 case), and the tally's rate limit, day summary and run total.
	static void SkipLogProbes(string dll)
	{
		Type gates = null, tally = null;
		try { Assembly a = Assembly.LoadFrom(Path.GetFullPath(dll)); gates = a.GetType("PowerLanguage.Function._EntryGates"); tally = a.GetType("PowerLanguage.Function.SkipTally"); }
		catch (Exception ex) { Console.WriteLine("  skip probe load: " + ex.Message); }
		Check(gates != null && tally != null, "SandboxLib _EntryGates and SkipTally load for the skip-log probes");
		if (gates == null || tally == null) return;
		MethodInfo ok = gates.GetMethod("RiskBudgetOk");
		Func<double, double, int, double, Func<double, double>, bool, object[]> budget = (entry, stop, qty, bpv, eq, pos) =>
		{
			object[] args = { entry, stop, qty, bpv, 0.01, eq, pos, null, null };
			bool r = (bool)ok.Invoke(null, args);
			return new object[] { r, args[7], args[8] };
		};
		// PS-23 on @ES at initial capital 25,000: the limit is 1 percent = 250 dollars; a 10-point stop is 500 dollars.
		object[] small = budget(5000.25, 4990.25, 1, 50, f => 25000 * f, true);
		Check(!(bool)small[0] && (string)small[1] == "risk budget" && ((string)small[2]).Contains("risk $500.00 > limit $250.00 (1% of equity)") && ((string)small[2]).Contains("entry(5000.25) stop(4990.25)"), "budget skip at IC 25,000: reason 'risk budget', detail names entry, stop, risk and limit: " + small[2]);
		object[] big = budget(5000.25, 4990.25, 1, 50, f => 10000000 * f, true);
		Check((bool)big[0] && big[1] == null && big[2] == null, "no skip at IC 10,000,000 (same trade, no line)");
		object[] flat = budget(5000, 5000, 1, 50, f => { throw new InvalidOperationException("equity must not be read for a flat stop"); }, true);
		Check(!(bool)flat[0] && (string)flat[1] == "stop distance zero", "a zero stop distance is its own reason and never reads equity");
		object[] noPos = budget(5000, 5000, 1, 50, f => 25000 * f, false);
		Check((bool)noPos[0], "requirePositiveRisk false lets a zero distance through (the two hosts that did)");
		object[] two = budget(5000, 4995, 2, 50, f => 25000 * f, true);
		Check(!(bool)two[0] && ((string)two[2]).Contains("qty(2)") && ((string)two[2]).Contains("risk $500.00"), "multi-contract budget counts qty");
		object[] nan = budget(5000, double.NaN, 1, 50, f => 25000 * f, true);
		Check(!(bool)nan[0], "a NaN stop does not pass the budget (as the removed private copies)");

		// The tally, driven the way _CustomSignal.skipCount drives it.
		object t = Activator.CreateInstance(tally, true);
		MethodInfo add = tally.GetMethod("Add"), flush = tally.GetMethod("Flush"), runLine = tally.GetMethod("RunLine");
		var lines = new List<string>();
		Action<DateTime, string, string> logSkip = (day, reason, detail) =>
		{
			object[] a = { day, reason, null };
			bool first = (bool)add.Invoke(t, a);
			if (a[2] != null) lines.Add((string)a[2]);
			if (first && detail != null) lines.Add("SKIP " + reason + ": " + detail);
		};
		DateTime d1 = new DateTime(2024, 11, 6), d2 = d1.AddDays(1);
		for (int i = 0; i < 300; i++) logSkip(d1, "risk budget", "bar " + i);
		logSkip(d1, "side not allowed (sell)", "Side(Long)");
		Check(lines.Count == 2 && lines[0] == "SKIP risk budget: bar 0" && lines[1].StartsWith("SKIP side not allowed (sell)"), "300 skips of one reason on one day write one line (plus one for a second reason): " + lines.Count);
		logSkip(d2, "risk budget", "next day");
		Check(lines.Count == 4 && lines[2] == "skip summary 2024-11-06: risk budget=300, side not allowed (sell)=1" && lines[3] == "SKIP risk budget: next day", "a new day writes the previous day's summary, then the reason's first line again");
		foreach (object l in (System.Collections.IEnumerable)flush.Invoke(t, null)) lines.Add((string)l);
		Check(lines[lines.Count - 2] == "skip summary 2024-11-07: risk budget=1" && lines[lines.Count - 1] == "skip summary (run): risk budget=301, side not allowed (sell)=1, total=302", "the end-of-run flush writes the last day and the run total: " + lines[lines.Count - 1]);
		int before = lines.Count;
		foreach (object l in (System.Collections.IEnumerable)flush.Invoke(t, null)) lines.Add((string)l);
		Check(lines.Count == before, "a second flush with nothing new writes nothing (RUN-END then StopCalc does not repeat)");
		logSkip(d2, "gate ValueMigration blocked", null);
		var after = new List<string>();
		foreach (object l in (System.Collections.IEnumerable)flush.Invoke(t, null)) after.Add((string)l);
		Check(after.Count == 2 && after[1] == "skip summary (run): gate ValueMigration blocked=1, risk budget=301, side not allowed (sell)=1, total=303", "a count after the flush writes a new cumulative run total: " + (after.Count > 1 ? after[1] : "none"));
		tally.GetMethod("Reset").Invoke(t, null);
		Check(runLine.Invoke(t, null) == null && (long)tally.GetProperty("Total").GetValue(t) == 0, "Reset clears the run (a re-calc pass starts at 0)");
		object t2 = Activator.CreateInstance(tally, true);
		MethodInfo onDay = tally.GetMethod("OnDay");
		object[] a2 = { d1, "risk budget", null };
		add.Invoke(t2, a2);
		Check(onDay.Invoke(t2, new object[] { d1 }) == null, "OnDay same day writes nothing");
		Check((string)onDay.Invoke(t2, new object[] { d2 }) == "skip summary 2024-11-06: risk budget=1", "OnDay on a new day writes the previous day's summary without a new skip");
		Check(onDay.Invoke(t2, new object[] { d2.AddDays(1) }) == null, "OnDay a quiet day writes nothing");
	}
}
