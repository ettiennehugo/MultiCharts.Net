using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

// Repo lint: a study or function that PLStudies.csproj does not compile is invisible in the PLStudies build, so every root-level
// _<Name>.Function.CS / _<Name>.Strategy.CS / _<Name>.Indicator.CS has to appear as <Compile Include="..."/> in PLStudies.csproj.
// Matching is case-insensitive (MSBuild on Windows). Root files named literally (or by a simple * glob) in the root .gitignore are
// skipped: they are local MultiCharts files that are not in the repo and may sit in a working copy without a csproj entry.
// sandbox/ is the research draft folder (docs/research-strategy-header.md). Those studies stay out of every csproj. Production
// projects stay on explicit file names: no wildcard Compile, no EnableDefaultCompileItems.
// Runs in the normal check via tests/RepoLintTests/run.sh (check-mport-wt.sh runs every tests/* suite).
static class Program
{
	static int s_pass, s_fail;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }

	static readonly Regex StudyRx = new Regex(@"^_[^\\/]+\.(Function|Strategy|Indicator)\.CS$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	static string Root()
	{
		string d = AppContext.BaseDirectory;
		for (int i = 0; i < 8 && d != null; i++) { if (File.Exists(Path.Combine(d, "PLStudies.csproj"))) return d; d = Path.GetDirectoryName(d.TrimEnd(Path.DirectorySeparatorChar)); }
		return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".."));
	}

	static List<string> Includes(string csproj)
	{
		XDocument x = XDocument.Load(csproj);
		return x.Descendants().Where(e => e.Name.LocalName == "Compile").Select(e => (string)e.Attribute("Include")).Where(s => s != null)
			.Select(s => s.Replace('/', '\\')).ToList();
	}

	static List<Regex> Ignored(string gitignore)
	{
		var r = new List<Regex>();
		if (!File.Exists(gitignore)) return r;
		foreach (string raw in File.ReadAllLines(gitignore))
		{
			string l = raw.Trim();
			if (l.Length == 0 || l.StartsWith("#") || l.StartsWith("!") || l.EndsWith("/")) continue;
			r.Add(new Regex("^" + Regex.Escape(l.TrimStart('/')).Replace(@"\*", @"[^\\/]*").Replace(@"\?", @"[^\\/]") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
		}
		return r;
	}

	// The lint itself: study files (names) that no include covers.
	static List<string> Missing(IEnumerable<string> files, IEnumerable<string> includes, List<Regex> ignored)
	{
		var inc = new HashSet<string>(includes, StringComparer.OrdinalIgnoreCase);
		return files.Where(f => StudyRx.IsMatch(f) && !ignored.Any(g => g.IsMatch(f)) && !inc.Contains(f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
	}


	// ---- MI-T14 (M-INSTR spec rev 2.3 §10, PR-M1d): typed MC enums only (R1) ----
	// Scoped to the MultiCharts enum types below. Flags, per code line (comments stripped) of every root *.CS:
	//   mc-enum-tostring   .ToString() of an MC-enum value (member typed by MC, or a local/field declared with an MC enum type)
	//   mc-enum-parse      Enum.Parse/TryParse/GetNames/GetValues/GetName/IsDefined/ToObject with an MC enum type
	//   mc-enum-int        an MC enum cast from / compared with an int literal
	//   reflection         System.Reflection, or member lookup by name (GetProperty/GetField/GetMethod/GetMember/InvokeMember, Type.GetType("..."))
	// A ToString into a log line is allowed only through the exact allow-list (file + whole code line), every entry of which must still match.
	internal static readonly string[] McEnums = { "ESymbolCategory", "RequestTimeZone", "EResolution", "BuildVolumeOn", "MTPA_MCSymbolCurrency", "MTPA_MCSymbolCategories", "MTPA_SymbolFields", "DayOfWeek" };
	// MC members whose type is one of McEnums (Info.Category, Info.TimeZone / Request.TimeZone, Resolution.Type, ASymbolInfo2 fields,
	// StrategyCurrencyCode, BuildVolumeOn, SessionObject Start/EndDay)
	internal static readonly string McMembers = @"Category|TimeZone|Resolution\.Type|BuildVolumeOn|SymbolCurrency|SymbolCategory|UnsupportedFields|StrategyCurrencyCode|StartDay|EndDay";

	internal static HashSet<string> McLocals(string code)
	{
		var r = new HashSet<string>();
		// typed declarations (locals, fields, parameters, auto-properties: `ESymbolCategory m_cat { get; set; }`)
		foreach (Match m in Regex.Matches(code, @"\b(?:" + string.Join("|", McEnums) + @")\s*(?:\[\s*\])?\s+(\w+)\s*(?=[=;,){])")) r.Add(m.Groups[1].Value);
		// `var x = ...<MC member>;` (the right-hand side ends in an MC-enum member)
		foreach (Match m in Regex.Matches(code, @"\bvar\s+(\w+)\s*=\s*[^;=]*\.(?:" + McMembers + @")\s*;")) r.Add(m.Groups[1].Value);
		return r;
	}

	internal static List<string> McEnumLint(string line, HashSet<string> locals, HashSet<string> ownTypes)
	{
		var r = new List<string>();
		string types = string.Join("|", McEnums);
		string member = @"\.(?:" + McMembers + @")\b(?!\s*\.\s*\w)";   // an MC-enum member as a value (not followed by a further member access)
		string local = locals.Count > 0 ? @"(?<![\w.])(?:" + string.Join("|", locals) + @")\b(?!\s*\.\s*\w)" : null;
		string val = local == null ? member : "(?:" + member + "|" + local + ")";
		// explicit ToString: any overload on an MC member (ToString("G") too); no-argument only on tracked locals (a format overload on a
		// local is DateTime/number in this repo: `d.ToString("yyyy-MM-dd")`)
		bool ts = Regex.IsMatch(line, @"\.(?:" + McMembers + @")\s*\.\s*ToString\s*\(")
			|| (locals.Count > 0 && Regex.IsMatch(line, @"(?<![\w.])(?:" + string.Join("|", locals) + @")\s*\.\s*ToString\s*\(\s*\)"));
		if (ts) r.Add("mc-enum-tostring");
		// implicit stringification ($"{..}", string.Format, Convert.ToString, "" + ..) of an MC-enum value on a line that also compares or
		// parses a string. Plain interpolation into a log line has no such marker and stays legal.
		bool implicitStr = Regex.IsMatch(line, @"\$@?""[^""]*\{[^}]*" + val + @"[^}]*\}") || Regex.IsMatch(line, @"string\s*\.\s*Format\s*\([^;]*" + val)
			|| Regex.IsMatch(line, @"Convert\s*\.\s*ToString\s*\([^;]*" + val) || Regex.IsMatch(line, @"""\s*\+\s*[\w.\[\]()]*" + val) || Regex.IsMatch(line, val + @"\s*\+\s*""");
		bool strUse = Regex.IsMatch(line, @"(?:==|!=)\s*@?""|""\s*(?:==|!=)|\.\s*(?:Equals|Contains)\s*\(|StartsWith|switch\s*\(|Parse");
		if (implicitStr && strUse) r.Add("mc-enum-implicit-string");
		if (Regex.IsMatch(line, @"Enum\s*\.\s*(?:Try)?Parse\s*<\s*(?:[\w.]*\.)?(?:" + types + @")\s*>")
			|| Regex.IsMatch(line, @"Enum\s*\.\s*(?:Try)?Parse\s*\([^;]*typeof\s*\(\s*(?:[\w.]*\.)?(?:" + types + @")\s*\)")
			|| Regex.IsMatch(line, @"Enum\s*\.\s*(?:GetNames|GetValues|GetName|IsDefined|ToObject|Parse|TryParse)\s*\(\s*typeof\s*\(\s*(?:[\w.]*\.)?(?:" + types + @")\s*\)")) r.Add("mc-enum-parse");
		if (Regex.IsMatch(line, @"\(\s*(?:[\w.]*\.)?(?:" + types + @")\s*\)\s*\(?\s*-?\d")
			|| Regex.IsMatch(line, @"\.(?:" + McMembers + @")\s*(?:==|!=|<=|>=|<|>)\s*\(?\s*-?\d")
			|| Regex.IsMatch(line, @"\(\s*int\s*\)\s*[\w.\[\]]*\.(?:" + McMembers + @")\s*(?:==|!=|<=|>=|<|>)\s*-?\d")
			|| Regex.IsMatch(line, @"(?<![\w.])-?\d+\s*(?:==|!=|<=|>=|<|>)\s*\(?\s*(?:\(\s*int\s*\)\s*)?[\w.\[\]]*\.(?:" + McMembers + @")\b")   // 12 == Info.Category
			|| Regex.IsMatch(line, @"Convert\s*\.\s*ToInt(?:16|32|64)\s*\([^;)]*\.(?:" + McMembers + @")\s*\)\s*(?:==|!=|<=|>=|<|>)\s*-?\d")
			|| Regex.IsMatch(line, @"(?<![\w.])-?\d+\s*(?:==|!=|<=|>=|<|>)\s*Convert\s*\.\s*ToInt(?:16|32|64)\s*\([^;)]*\.(?:" + McMembers + @")\s*\)")) r.Add("mc-enum-int");
		bool byName = false;
		foreach (Match m in Regex.Matches(line, @"\.\s*(?:GetProperty|GetField|GetMethod|GetMember|InvokeMember)\s*\("))
		{
			// reflection over a type declared in this repo (typeof(Own).GetField(..)) reads no MultiCharts member: R1 is about MC types
			Match o = Regex.Match(line.Substring(0, m.Index), @"typeof\(\s*(\w+)\s*\)\s*$");
			if (!(o.Success && ownTypes.Contains(o.Groups[1].Value))) byName = true;
		}
		if (byName || Regex.IsMatch(line, @"\bSystem\.Reflection\b") || Regex.IsMatch(line, @"(?<!\w)Type\s*\.\s*GetType\s*\(\s*@?""")) r.Add("reflection");
		return r;
	}

	// The exact MI-T14 allow-list (spec §10): file + whole code line (trimmed, comments stripped). Log formatting or the
	// [Input] snapshot only; nothing reads these back.
	internal static readonly string[][] McAllow = {
		new[] { "_CustomSignal.Strategy.CS", "System.Reflection.PropertyInfo[] props = this.GetType().GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);" },   // inputSnapshot
		new[] { "_CustomSignal.Strategy.CS", "foreach (System.Reflection.PropertyInfo p in props)" },   // inputSnapshot
		new[] { "_CustomSignal.Strategy.CS", "private static bool isInputProperty(System.Reflection.PropertyInfo p)" },   // inputSnapshot helper
		new[] { "_MarketBreadth.Strategy.CS", "using System.Reflection;" },
		new[] { "_CustomSignal.Strategy.CS", "try { return Bars.Info.TimeZone.ToString(); } catch { return \"?\"; }" },   // barZoneLabel (log)
		new[] { "_CustomSignal.Strategy.CS", "string warn = _RollDetector.SeriesKeyWarning(m_rollDet.series, intraday, res.ToString(), calendarKeyed && !m_rollGlobexKey);" },   // Warning text (log)
		// PR-M4: Ettienne's _RootDump probe (e1f5b11) lists the MTPA_SymbolFields members into its Output dump (log only, nothing read back)
		new[] { "_RootDump.Strategy.CS", "foreach (MTPA_SymbolFields f in Enum.GetValues(typeof(MTPA_SymbolFields)))" },
	};
	// _MtfMath Session.ToString (DayOfWeek day names into the MC-1439 mismatch text, log only; the compare is typed) is added
	// beyond the spec's list (PR-M1d judgment call).
	internal static readonly string[][] McAllowPrefix = {
		new[] { "_MtfMath.Function.CS", "return StartDay.ToString().Substring(0, 3) + \" \" + StartTime.ToString(" },
	};

	static string StripComment(string l) { return Regex.Replace(l, @"//.*$", "").Trim(); }

	// ---- T-SR3 lint §B.4 (specs/toolkit-orderflow-sandboxrules-spec.md) ----
	static readonly Regex SandboxRulesRef = new Regex(@"_SandboxRules\b|\bESandbox(?:Side|Gate|Exit)\b|\bERest\b", RegexOptions.CultureInvariant);
	static readonly Regex PitTable = new Regex(@"\b(?:LagMinutes|PitWindows|ApplyPit|RegularCloseEt)\s*\(|""NYMEX""[^;{}]*""COMEX""|""COMEX""[^;{}]*""NYMEX""", RegexOptions.CultureInvariant);
	static readonly HashSet<string> PitTableHomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "_CustomSignal.Strategy.CS", "_InstrumentProfile.Function.CS", "_GenericExit.Strategy.CS" };

	static string StripBlockComments(string text) { return Regex.Replace(text, @"/\*.*?\*/", m => Regex.Replace(m.Value, @"[^\n]", ""), RegexOptions.Singleline); }

	// ---- research sandbox (docs/research-strategy-header.md) ----
	// Production projects list every file. A wildcard, or any Compile path that names the sandbox folder, would pull unproven
	// studies into the one MultiCharts assembly. The template is comments only and is not a study file.

	static readonly string[] HeaderSections = {
		"// ## 1. Identity",
		"// ## 2. Provenance",
		"// ## 3. Hypothesis",
		"// ## 4. Trade walkthrough",
		"// ## 5. Timing",
		"// ## 6. Position and re-entry",
		"// ## 7. Instruments",
		"// ## 8. Data",
		"// ## 9. Entry and filters",
		"// ## 10. Position sizing and risk",
		"// ## 11. Orders, execution, and costs",
		"// ## 12. Trade management",
		"// ## 13. Exits",
		"// ## 14. Regimes",
		"// ## 15. Dependencies",
		"// ## 16. Pitfalls",
		"// ## 17. Parameters",
		"// ## 18. Acceptance policy",
		"// ## 19. Validation",
		"// ## 20. Edge monitoring",
		"// ## 21. Log diagnostics",
		"// ## 22. Notes",
	};

	// Class/stem mismatches that predate the file-stem rule. Empty: the two sandbox files that used
	// _Ex17OpenFadeHvGate and _Ex20EmaVwapPullback now use the file stem. Do not add a new mismatch.
	static readonly Dictionary<string, string> SandboxClassAllow = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	static bool HasGlob(string include) { return include != null && (include.IndexOf('*') >= 0 || include.IndexOf('?') >= 0); }

	static bool PointsAtSandbox(string include)
	{
		if (string.IsNullOrEmpty(include)) return false;
		string n = include.Replace('/', '\\').Trim();
		while (n.StartsWith(".\\", StringComparison.Ordinal)) n = n.Substring(2);
		foreach (string p in n.Split('\\'))
			if (string.Equals(p, "sandbox", StringComparison.OrdinalIgnoreCase)) return true;
		return false;
	}

	static bool IsProductionProject(string csprojPath)
	{
		string name = Path.GetFileName(csprojPath);
		return string.Equals(name, "PLStudies.csproj", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(name, "PLStudiesPY.csproj", StringComparison.OrdinalIgnoreCase);
	}

	static bool EnablesDefaultCompile(string csprojText)
	{
		return Regex.IsMatch(csprojText ?? "", @"<EnableDefaultCompileItems>\s*true\s*</EnableDefaultCompileItems>", RegexOptions.IgnoreCase);
	}

	static List<string> AllCsproj(string root)
	{
		var list = new List<string>(Directory.GetFiles(root, "*.csproj"));
		string tests = Path.Combine(root, "tests");
		if (Directory.Exists(tests)) list.AddRange(Directory.GetFiles(tests, "*.csproj", SearchOption.AllDirectories));
		return list;
	}

	static string StudyStem(string fileName)
	{
		Match m = Regex.Match(fileName ?? "", @"^(_[^\\/]+)\.(Function|Strategy|Indicator)\.CS$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		return m.Success ? m.Groups[1].Value : null;
	}

	// New research strategies: _<ID>_<DescriptiveName>.Strategy.CS. ID is the catalogue id (FAM-NN) with the hyphen written as an underscore.
	// The descriptive name is PascalCase. The literal placeholder StudyName is not a developed strategy stem.
	// The class is that file stem and does not include ".Strategy.CS".
	static readonly Regex ResearchStrategyFileRx = new Regex(@"^_[A-Z][A-Z0-9]*_[0-9]{2}_([A-Z][A-Za-z0-9]*)\.Strategy\.CS$", RegexOptions.CultureInvariant);

	static readonly string[] IdFileMap = {
		"Catalogue ID A2-69 maps to file _A2_69_KaufmanThreeDay.Strategy.CS and class _A2_69_KaufmanThreeDay.",
	};

	// Section 17 of the research-strategy header. Descriptions live here: no [Input] description argument was verified in this repo.
	static readonly string[] ParameterFields = {
		"// Purpose:",
		"// Default:",
		"// Units:",
		"// Range:",
		"// Effect:",
		"// Interactions:",
		"// Fixed or research-tuned:",
	};

	// null when the name is not a strategy file, or it matches the catalogue-id file rule and is not the StudyName placeholder.
	static string ResearchStrategyNameProblem(string fileName)
	{
		if (string.IsNullOrEmpty(fileName) || !fileName.EndsWith(".Strategy.CS", StringComparison.Ordinal)) return null;
		Match m = ResearchStrategyFileRx.Match(fileName);
		if (!m.Success) return fileName + " must be _<ID>_<DescriptiveName>.Strategy.CS (catalogue ID with hyphens as underscores; .Strategy.CS suffix; class is the file stem)";
		if (string.Equals(m.Groups[1].Value, "StudyName", StringComparison.Ordinal)) return fileName + " uses the StudyName placeholder; use a short PascalCase name from the catalogue description";
		return null;
	}

	static List<string> PublicClasses(string text)
	{
		string code = Regex.Replace(text ?? "", @"//[^\n]*", "");
		var r = new List<string>();
		foreach (Match m in Regex.Matches(code, @"\bpublic\s+(?:(?:static|sealed|abstract|partial)\s+)*class\s+(_\w+)")) r.Add(m.Groups[1].Value);
		return r;
	}

	// null when the file is not a study, or its single public class matches the stem (or the allow-list).
	static string ClassStemProblem(string fileName, IList<string> classes, Dictionary<string, string> allow)
	{
		string stem = StudyStem(fileName);
		if (stem == null) return null;
		if (classes == null || classes.Count != 1) return fileName + " public class count " + (classes == null ? 0 : classes.Count);
		string cls = classes[0];
		if (string.Equals(cls, stem, StringComparison.Ordinal)) return null;
		string allowed;
		if (allow != null && allow.TryGetValue(fileName, out allowed) && string.Equals(cls, allowed, StringComparison.Ordinal)) return null;
		return fileName + " class " + cls + " != stem " + stem;
	}

	static bool InOrder(string text, string[] markers, out string why)
	{
		int at = -1;
		why = null;
		if (text == null) { why = "empty"; return false; }
		foreach (string m in markers)
		{
			int i = text.IndexOf(m, StringComparison.Ordinal);
			if (i < 0) { why = "missing " + m; return false; }
			if (i <= at) { why = "out of order " + m; return false; }
			at = i;
		}
		return true;
	}

	static void SandboxGuard(string root)
	{
		const string templateRel = "sandbox/ResearchStrategyHeader.template.txt";
		string template = Path.Combine(root, "sandbox", "ResearchStrategyHeader.template.txt");
		string doc = Path.Combine(root, "docs", "research-strategy-header.md");
		string sandbox = Path.Combine(root, "sandbox");

		List<string> projects = AllCsproj(root);
		var sandboxHits = new List<string>();
		var globHits = new List<string>();
		var defaultCompileHits = new List<string>();
		foreach (string proj in projects)
		{
			string text = File.ReadAllText(proj);
			if (IsProductionProject(proj) && EnablesDefaultCompile(text)) defaultCompileHits.Add(Path.GetFileName(proj));
			foreach (string inc in Includes(proj))
			{
				if (PointsAtSandbox(inc)) sandboxHits.Add(Path.GetFileName(proj) + " -> " + inc);
				if (IsProductionProject(proj) && HasGlob(inc)) globHits.Add(Path.GetFileName(proj) + " -> " + inc);
			}
		}
		foreach (string h in sandboxHits) Console.WriteLine("  sandbox compile: " + h);
		foreach (string h in globHits) Console.WriteLine("  production wildcard: " + h);
		foreach (string h in defaultCompileHits) Console.WriteLine("  EnableDefaultCompileItems: " + h);
		Check(projects.Count >= 2 && sandboxHits.Count == 0, "no csproj Compile Include points at sandbox (" + sandboxHits.Count + " hits in " + projects.Count + " projects)");
		Check(globHits.Count == 0 && defaultCompileHits.Count == 0, "PLStudies.csproj and PLStudiesPY.csproj stay on explicit file names (" + globHits.Count + " wildcards, " + defaultCompileHits.Count + " default-compile)");

		var rootNames = new HashSet<string>(Directory.GetFiles(root).Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase);
		var sandboxStudies = Directory.Exists(sandbox)
			? Directory.GetFiles(sandbox).Select(Path.GetFileName).Where(f => StudyRx.IsMatch(f)).OrderBy(f => f, StringComparer.Ordinal).ToList()
			: new List<string>();
		var nameClash = sandboxStudies.Where(f => rootNames.Contains(f)).ToList();
		foreach (string n in nameClash) Console.WriteLine("  sandbox file also at repo root: " + n);
		Check(sandboxStudies.Count >= 1 && nameClash.Count == 0, "sandbox study file names are not also at the repo root (" + nameClash.Count + " clashes, " + sandboxStudies.Count + " sandbox studies)");

		var rootClasses = new HashSet<string>(StringComparer.Ordinal);
		foreach (string f in Directory.GetFiles(root, "*.CS"))
			foreach (string c in PublicClasses(File.ReadAllText(f))) rootClasses.Add(c);
		var stemProblems = new List<string>();
		var fileNameProblems = new List<string>();
		var classClash = new List<string>();
		var seenSandbox = new HashSet<string>(StringComparer.Ordinal);
		foreach (string name in sandboxStudies)
		{
			string nameProblem = ResearchStrategyNameProblem(name);
			if (nameProblem != null) fileNameProblems.Add(nameProblem);
			string problem = ClassStemProblem(name, PublicClasses(File.ReadAllText(Path.Combine(sandbox, name))), SandboxClassAllow);
			if (problem != null) stemProblems.Add(problem);
			foreach (string c in PublicClasses(File.ReadAllText(Path.Combine(sandbox, name))))
			{
				if (!seenSandbox.Add(c)) classClash.Add("duplicate sandbox class " + c);
				if (rootClasses.Contains(c)) classClash.Add("class also in a root study: " + c);
			}
		}
		foreach (string p in fileNameProblems) Console.WriteLine("  strategy file name: " + p);
		foreach (string p in stemProblems) Console.WriteLine("  class/stem: " + p);
		foreach (string p in classClash) Console.WriteLine("  class clash: " + p);
		Check(fileNameProblems.Count == 0, "sandbox strategy files are _<ID>_<DescriptiveName>.Strategy.CS and do not use the StudyName placeholder (" + fileNameProblems.Count + ")");
		Check(stemProblems.Count == 0, "sandbox study class matches the file stem (" + stemProblems.Count + ")");
		Check(classClash.Count == 0, "sandbox study class names are unique and absent from root studies (" + classClash.Count + ")");

		string templateText = File.Exists(template) ? File.ReadAllText(template) : "";
		string docText = File.Exists(doc) ? File.ReadAllText(doc) : "";
		string templateWhy, docWhy;
		bool templateOrder = InOrder(templateText, HeaderSections, out templateWhy);
		bool docOrder = InOrder(docText, HeaderSections, out docWhy);
		Check(File.Exists(template) && templateOrder, "header template has the 22 sections in order" + (templateOrder ? "" : " (" + templateWhy + ")"));
		Check(File.Exists(doc) && docOrder, "header standard repeats the 22 sections in order" + (docOrder ? "" : " (" + docWhy + ")"));
		Check(templateText.Contains("Not applicable") && templateText.Contains("Not yet verified"), "header template tells the author to write Not applicable / Not yet verified");
		Check(templateText.Contains("win_rate * avg_win - loss_rate * avg_loss") && docText.Contains("win_rate * avg_win - loss_rate * avg_loss"), "header standard and template state the cost-adjusted expectancy formula");
		Check(docText.Contains(templateRel) && !StudyRx.IsMatch(Path.GetFileName(template)), "template path is documented and the template is not a study file name");
		bool mapOk = true;
		foreach (string sentence in IdFileMap)
			if (!templateText.Contains(sentence) || !docText.Contains(sentence)) mapOk = false;
		Check(mapOk && docText.Contains("Compile Include=\"sandbox\\_A2_69_KaufmanThreeDay.Strategy.CS\"")
			&& templateText.Contains("StudyName is a placeholder") && docText.Contains("StudyName") && docText.Contains("placeholder"),
			"header standard and template map A2-69 onto _A2_69_KaufmanThreeDay and mark StudyName as a placeholder");
		string paramWhy, paramDocWhy;
		bool paramOrder = InOrder(templateText, ParameterFields, out paramWhy);
		bool paramDocOrder = InOrder(docText, ParameterFields, out paramDocWhy);
		const string inputSentence = "No description argument on [Input] was verified in this repo.";
		Check(paramOrder && paramDocOrder && templateText.Contains(inputSentence) && docText.Contains(inputSentence)
			&& templateText.Contains("Each exposed strategy parameter is its own [Input] property")
			&& docText.Contains("Do not put those strategy parameters in an input class"),
			"section 17 documents each [Input] in the required order" + (paramOrder && paramDocOrder ? "" : " (" + paramWhy + "; " + paramDocWhy + ")"));

		// self-test: the classifiers, not the repo
		Check(PointsAtSandbox(@"sandbox\_X.Strategy.CS") && PointsAtSandbox("sandbox/_X.Strategy.CS")
			&& PointsAtSandbox(@"..\sandbox\_X.Strategy.CS") && PointsAtSandbox(@".\sandbox\_X.Strategy.CS")
			&& !PointsAtSandbox("_SandboxHelper.Strategy.CS") && !PointsAtSandbox("_CustomSignal.Strategy.CS"),
			"self-test: a path segment named sandbox is an inclusion; a file name containing those letters is not");
		Check(HasGlob("*.CS") && HasGlob(@"sandbox\*.CS") && HasGlob(@"**\*.CS") && HasGlob("Generated\\?.cs") && !HasGlob("_CustomSignal.Strategy.CS"),
			"self-test: * and ? are wildcards");
		string orderWhy;
		Check(!InOrder("// ## 2. Provenance\n// ## 1. Identity", HeaderSections, out orderWhy) && orderWhy != null,
			"self-test: a header with Identity after Provenance fails (" + orderWhy + ")");
		var allow = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "_Old.Strategy.CS", "_Legacy" } };
		Check(ClassStemProblem("_A.Strategy.CS", new[] { "_A" }, allow) == null
			&& ClassStemProblem("_A2_69_KaufmanThreeDay.Strategy.CS", new[] { "_A2_69_KaufmanThreeDay" }, allow) == null
			&& ClassStemProblem("_A2_69_KaufmanThreeDay.Strategy.CS", new[] { "_A2_69_KaufmanThreeDay.Strategy" }, allow) != null
			&& ClassStemProblem("_A2_69_KaufmanThreeDay.Strategy.CS", new[] { "A2_69_KaufmanThreeDay" }, allow) != null
			&& ClassStemProblem("_Old.Strategy.CS", new[] { "_Legacy" }, allow) == null
			&& ClassStemProblem("_Old.Strategy.CS", new[] { "_Old" }, allow) == null
			&& ClassStemProblem("_Old.Strategy.CS", new[] { "_Other" }, allow) != null
			&& ClassStemProblem("_A.Strategy.CS", new[] { "_A", "_B" }, allow) != null
			&& ClassStemProblem("notes.md", new[] { "_A" }, allow) == null,
			"self-test: class name is the file stem, not the .Strategy.CS suffix, and the allow-list still works");
		Check(ResearchStrategyNameProblem("_A2_69_KaufmanThreeDay.Strategy.CS") == null
			&& ResearchStrategyNameProblem("_A2_49_MiddayBreakout.Strategy.CS") == null
			&& ResearchStrategyNameProblem("_L2_01_DomFade.Strategy.CS") == null
			&& ResearchStrategyNameProblem("_A2_63_StudyName.Strategy.CS") != null
			&& ResearchStrategyNameProblem("_OK_02_StudyName.Strategy.CS") != null
			&& ResearchStrategyNameProblem("_StudyName.Strategy.CS") != null
			&& ResearchStrategyNameProblem("_A2-69_KaufmanThreeDay.Strategy.CS") != null
			&& ResearchStrategyNameProblem("_A2_69_kaufmanThreeDay.Strategy.CS") != null
			&& ResearchStrategyNameProblem("_A2_69_Kaufman_ThreeDay.Strategy.CS") != null
			&& ResearchStrategyNameProblem("_a2_69_KaufmanThreeDay.Strategy.CS") != null
			&& ResearchStrategyNameProblem("ResearchStrategyHeader.template.txt") == null,
			"self-test: descriptive PascalCase names pass, and the literal StudyName placeholder does not");
	}

	// The first code line of each PowerLanguage.Strategy block. Comments and whitespace do not count.
	static string StrategyFunctionUsingProblem(string text)
	{
		if (text == null || text.IndexOf("namespace PowerLanguage.Function", StringComparison.Ordinal) < 0) return null;
		int at = 0;
		while (at < text.Length)
		{
			int ns = text.IndexOf("namespace PowerLanguage.Strategy", at, StringComparison.Ordinal);
			if (ns < 0) return null;
			int brace = text.IndexOf('{', ns);
			if (brace < 0) return "Strategy namespace has no body";
			int i = brace + 1;
			while (i < text.Length)
			{
				if (char.IsWhiteSpace(text[i])) { i++; continue; }
				if (i + 1 < text.Length && text[i] == '/' && text[i + 1] == '/')
				{
					while (i < text.Length && text[i] != '\n') i++;
					continue;
				}
				if (i + 1 < text.Length && text[i] == '/' && text[i + 1] == '*')
				{
					int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
					i = end < 0 ? text.Length : end + 2;
					continue;
				}
				break;
			}
			const string need = "using PowerLanguage.Function;";
			if (i >= text.Length || string.CompareOrdinal(text, i, need, 0, need.Length) != 0)
				return "namespace PowerLanguage.Strategy must start with using PowerLanguage.Function;";
			at = i + need.Length;
		}
		return null;
	}

	// (#199 native compile fix) A root or sandbox .CS file that uses a type declared in namespace PowerLanguage.Function must have
	// `using PowerLanguage.Function;` (or be in that namespace / use Function.-qualified names). The native MultiCharts compile failed on
	// _BreakoutBase, _EpisodicPivotLE and _EpisodicPivotHighVolumeLE (ESizingMode, _PortSize) while the GxMcCompile staging injected the
	// using on its copies; stage-root.py no longer injects it, and this lint covers every .CS file, including those not staged.
	static string BlankNonCode(string text)
	{
		var sb = new System.Text.StringBuilder(text.Length);
		int n = text.Length, i = 0;
		Action<int, int> blank = (a, b) => { for (int k = a; k < b; k++) sb.Append(text[k] == '\n' ? '\n' : ' '); };
		while (i < n)
		{
			char c = text[i];
			if (c == '/' && i + 1 < n && text[i + 1] == '/')
			{
				int j = text.IndexOf('\n', i); if (j < 0) j = n;
				blank(i, j); i = j; continue;
			}
			if (c == '/' && i + 1 < n && text[i + 1] == '*')
			{
				int j = text.IndexOf("*/", i + 2, StringComparison.Ordinal); j = j < 0 ? n : j + 2;
				blank(i, j); i = j; continue;
			}
			int p = i; bool verb = false, isStr = false;
			while (p < n && (text[p] == '$' || text[p] == '@') && p - i < 2) { if (text[p] == '@') verb = true; p++; }
			if (p < n && text[p] == '"' && (p == i || p - i <= 2)) isStr = true;
			if (isStr)
			{
				int j = p + 1;
				while (j < n)
				{
					if (verb) { if (text[j] == '"') { if (j + 1 < n && text[j + 1] == '"') { j += 2; continue; } j++; break; } }
					else { if (text[j] == '\\') { j += 2; continue; } if (text[j] == '"') { j++; break; } if (text[j] == '\n') break; }
					j++;
				}
				blank(i, j); i = j; continue;
			}
			if (c == '\'')
			{
				int j = i + 1;
				if (j < n && text[j] == '\\') j += 2; else j += 1;
				if (j < n && text[j] == '\'') { j++; blank(i, j); i = j; continue; }
			}
			sb.Append(c); i++;
		}
		return sb.ToString();
	}

	static readonly Regex TypeDeclRx = new Regex(@"(?:(?<acc>public|internal|private|protected)\s+)?(?:(?:static|sealed|abstract|partial|readonly)\s+)*(?<kind>class|enum|struct|interface)\s+(?<name>\w+)", RegexOptions.CultureInvariant);
	static readonly Regex NsRx = new Regex(@"\bnamespace\s+(?<ns>[\w.]+)", RegexOptions.CultureInvariant);
	static readonly Regex FunctionUsingRx = new Regex(@"^[ \t]*using\s+(?!static)(?:\w+\s*=\s*)?PowerLanguage\.Function\s*;", RegexOptions.Multiline | RegexOptions.CultureInvariant);

	static int BraceEnd(string t, int b)
	{
		int d = 0;
		for (int k = b; k < t.Length; k++) { if (t[k] == '{') d++; else if (t[k] == '}') { d--; if (d == 0) return k; } }
		return t.Length;
	}

	// (start, end, name) of every namespace body and every class / struct / interface body, in source order.
	static List<Tuple<int, int, string>> Spans(string t, Regex rx, string group)
	{
		var spans = new List<Tuple<int, int, string>>();
		foreach (Match m in rx.Matches(t))
		{
			int b = t.IndexOf('{', m.Index + m.Length);
			if (b < 0) continue;
			spans.Add(Tuple.Create(b, BraceEnd(t, b), m.Groups[group].Value));
		}
		return spans;
	}

	static string FullNamespace(List<Tuple<int, int, string>> nss, int pos)
	{
		return string.Join(".", nss.Where(s => s.Item1 < pos && pos < s.Item2).OrderBy(s => s.Item1).Select(s => s.Item3));
	}

	/// <summary>Public (or default-access top-level) types declared in namespace PowerLanguage.Function in the repo's *.Function.CS files.</summary>
	static SortedSet<string> FunctionTypes(string root)
	{
		var where = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
		var files = Directory.GetFiles(root, "*.Function.CS").ToList();
		if (Directory.Exists(Path.Combine(root, "sandbox"))) files.AddRange(Directory.GetFiles(Path.Combine(root, "sandbox"), "*.Function.CS"));
		foreach (string f in files)
		{
			string t = BlankNonCode(File.ReadAllText(f));
			var nss = Spans(t, NsRx, "ns");
			var tys = Spans(t, new Regex(@"\b(?:class|struct|interface)\s+\w+", RegexOptions.CultureInvariant), "0");
			foreach (Match dm in TypeDeclRx.Matches(t))
			{
				bool nested = tys.Any(s => s.Item1 < dm.Index && dm.Index < s.Item2);
				string acc = dm.Groups["acc"].Success ? dm.Groups["acc"].Value : null;
				bool visible = nested ? acc == "public" : (acc == "public" || acc == null);
				if (!visible) continue;
				string name = dm.Groups["name"].Value;
				if (!where.ContainsKey(name)) where[name] = new HashSet<string>(StringComparer.Ordinal);
				where[name].Add(FullNamespace(nss, dm.Index));
			}
		}
		var set = new SortedSet<string>(StringComparer.Ordinal);
		foreach (var kv in where) if (kv.Value.Count == 1 && kv.Value.Contains("PowerLanguage.Function")) set.Add(kv.Key);
		return set;
	}

	/// <summary>The PowerLanguage.Function types a file uses without `using PowerLanguage.Function;`; empty when the file is fine.</summary>
	static List<string> FunctionUsingMissing(string text, SortedSet<string> ft)
	{
		var hits = new SortedSet<string>(StringComparer.Ordinal);
		string t = BlankNonCode(text);
		if (FunctionUsingRx.IsMatch(t) || ft.Count == 0) return hits.ToList();
		var nss = Spans(t, NsRx, "ns");
		var own = new HashSet<string>(TypeDeclRx.Matches(t).Cast<Match>().Select(m => m.Groups["name"].Value), StringComparer.Ordinal);
		var rx = new Regex(@"\b(" + string.Join("|", ft.OrderByDescending(x => x.Length).Select(Regex.Escape)) + @")\b", RegexOptions.CultureInvariant);
		foreach (Match m in rx.Matches(t))
		{
			string ns = FullNamespace(nss, m.Index);
			if (ns == "PowerLanguage.Function" || ns.StartsWith("PowerLanguage.Function.", StringComparison.Ordinal)) continue;
			string before = t.Substring(Math.Max(0, m.Index - 40), m.Index - Math.Max(0, m.Index - 40));
			string after = t.Substring(m.Index + m.Length, Math.Min(3, t.Length - m.Index - m.Length));
			if (Regex.IsMatch(before, @"\.\s*$")) continue;                                   // member access or Function.-qualified
			if (Regex.IsMatch(after, @"^\s*\(")) continue;                                    // method call
			if (own.Contains(m.Groups[1].Value)) continue;                                    // the file declares the type itself
			if (Regex.IsMatch(before, @"[\w>\]]\s*$") && Regex.IsMatch(after, @"^\s*[;={,)]") && !Regex.IsMatch(before, @"\b(new|as|is)\s*$"))
				continue;                                                                     // member / variable name, not a type use
			hits.Add(m.Groups[1].Value);
		}
		return hits.ToList();
	}

	static int Main()
	{
		string root = Root(), csproj = Path.Combine(root, "PLStudies.csproj");
		List<string> inc = Includes(csproj);
		List<Regex> ign = Ignored(Path.Combine(root, ".gitignore"));
		List<string> files = Directory.GetFiles(root).Select(Path.GetFileName).ToList();
		List<string> studies = files.Where(f => StudyRx.IsMatch(f)).ToList();

		// (1) sanity: the lint sees the repo (PLStudies.csproj parsed, the study files found)
		Check(inc.Count >= 400, "PLStudies.csproj parsed: " + inc.Count + " Compile includes");
		Check(studies.Count >= 200, "root study files found: " + studies.Count);

		// (2) the lint: every root-level _*.Function/Strategy/Indicator.CS is compiled by PLStudies.csproj
		List<string> miss = Missing(files, inc, ign);
		foreach (string m in miss) Console.WriteLine("  not in PLStudies.csproj: <Compile Include=\"" + m + "\" />");
		Check(miss.Count == 0, "every root _*.Function/Strategy/Indicator.CS is in PLStudies.csproj (" + miss.Count + " missing of " + studies.Count + ")");

		// (3) the lint catches a missing file and honours case / .gitignore (self-test on synthetic names)
		var fakeFiles = new[] { "_A.Function.CS", "_B.Strategy.CS", "_C.Indicator.CS", "_D.Signal.CS", "E.Function.CS", "_Ign.Indicator.CS", "_Glob1.Strategy.CS" };
		var fakeInc = new[] { "_a.function.cs", "_C.Indicator.CS" };
		var fakeIgn = new List<Regex> { new Regex("^_Ign\\.Indicator\\.CS$", RegexOptions.IgnoreCase), new Regex("^_Glob[^\\\\/]*\\.Strategy\\.CS$", RegexOptions.IgnoreCase) };
		List<string> fm = Missing(fakeFiles, fakeInc, fakeIgn);
		Check(fm.Count == 1 && fm[0] == "_B.Strategy.CS", "self-test: only _B.Strategy.CS reported, got [" + string.Join(",", fm) + "]");

		// (4) the PR-D9a files are listed
		Check(inc.Contains("_DvpDegreeReport.Function.CS") && inc.Contains("_DvpEngineTest.Strategy.CS"), "PR-D9a files in PLStudies.csproj");

		// (5) MI-T14: no MC enum / API member used as a string in any root *.CS (exact allow-list, no stale entries)
		{
			var hits = new List<string>(); var used = new HashSet<string>(); int scanned = 0;
			var rootFiles = Directory.GetFiles(root, "*.CS").Concat(Directory.GetFiles(root, "*.cs")).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
			var ownTypes = new HashSet<string>();
			foreach (string f in rootFiles)
				foreach (Match m in Regex.Matches(Regex.Replace(File.ReadAllText(f), @"//[^\n]*", ""), @"\b(?:class|struct|enum|interface)\s+(\w+)")) ownTypes.Add(m.Groups[1].Value);
			foreach (string f in rootFiles)
			{
				string name = Path.GetFileName(f); scanned++;
				string text = File.ReadAllText(f);
				string[] lines = text.Split('\n');
				var code = lines.Select(StripComment).ToArray();
				HashSet<string> locals = McLocals(string.Join("\n", code));
				for (int i = 0; i < code.Length; i++)
				{
					if (code[i].Length == 0) continue;
					List<string> rules = McEnumLint(code[i], locals, ownTypes);
					if (rules.Count == 0) continue;
					string[] a = McAllow.FirstOrDefault(e => e[0] == name && e[1] == code[i]) ?? McAllowPrefix.FirstOrDefault(e => e[0] == name && code[i].StartsWith(e[1], StringComparison.Ordinal));
					if (a != null) { used.Add(a[0] + "|" + a[1]); continue; }
					hits.Add(name + ":" + (i + 1) + " " + string.Join(",", rules) + " `" + code[i] + "`");
				}
			}
			foreach (string h in hits) Console.WriteLine("  MI-T14: " + h);
			Check(scanned >= 200 && hits.Count == 0, "MI-T14 no MC-enum ToString/parse/int literal or reflection by name outside the allow-list (" + hits.Count + " hits in " + scanned + " files)");
			Check(used.Count == McAllow.Length + McAllowPrefix.Length, "MI-T14 every allow-list entry still matches a source line (no stale entries): " + used.Count + "/" + (McAllow.Length + McAllowPrefix.Length));

			// self-test: the patterns R1 forbids are caught, the typed forms pass
			var loc = new HashSet<string> { "res", "cat", "d" }; var own = new HashSet<string> { "Entry" };
			string[] bad = {
				"if (Bars.Info.Category.ToString() == \"Future\") return;", "switch (Bars.Info.Resolution.Type.ToString()) { }", "bool fx = info.Category.ToString().Contains(\"FOREX\");",
				"if (res.ToString() == \"Tick\") x = 1;", "var c = (ESymbolCategory)Enum.Parse(typeof(ESymbolCategory), s);", "Enum.TryParse<EResolution>(s, out r);",
				"foreach (var n in Enum.GetNames(typeof(MTPA_MCSymbolCategories))) {}", "if (Enum.IsDefined(typeof(MTPA_SymbolFields), v)) {}", "var t = (RequestTimeZone)1;",
				"if (Bars.Info.Category == 12) return;", "if ((int)Bars.Info.Category == 12) return;", "if ((MTPA_SymbolFields)(-1) == f) {}", "var f = (MTPA_SymbolFields)512;",
				"if (s.SymbolCurrency.ToString() != \"eMTPA_MCSC_USD\") throw new X();", "object v = Bars.Info.GetType().GetProperty(\"Category\").GetValue(Bars.Info, null);",
				"x = b.GetType().InvokeMember(\"Close\", f, null, b, null);", "using System.Reflection;", "var t = Type.GetType(\"PowerLanguage.ESymbolCategory\");",
				"if (sess.StartDay.ToString() == \"Monday\") {}", "string k = cat.ToString().ToUpperInvariant();", "BuildVolumeOn b = (BuildVolumeOn)Enum.Parse(typeof(BuildVolumeOn), s);",
				"var p = typeof(IInstrument).GetProperty(\"Category\");",
				// #95 review: implicit stringification + compare/parse, ToString overloads, reversed and Convert.ToInt32 int compares
				"if ($\"{Bars.Info.Category}\" == \"Future\") return;", "bool fx = string.Format(\"{0}\", Bars.Info.Category).Contains(\"FOREX\");",
				"if (Convert.ToString(Bars.Info.Category).Equals(\"Future\")) return;", "switch (\"\" + Bars.Info.Category) { }", "var v = int.Parse(\"\" + s.UnsupportedFields);",
				"if (Bars.Info.Category + \"\" != \"Stock\") return;", "if ($\"{cat}\".StartsWith(\"Fut\")) return;",
				"if (Bars.Info.Category.ToString(\"G\") == \"Future\") return;", "if (12 == Bars.Info.Category) return;", "if (12 == (int)Bars.Info.Category) return;",
				"if (Convert.ToInt32(Bars.Info.Category) == 12) return;", "if (0 != Convert.ToInt32(s.UnsupportedFields)) return;" };
			var missed = bad.Where(b => McEnumLint(b, loc, own).Count == 0).ToList();
			Check(missed.Count == 0, "MI-T14 self-test: every forbidden pattern is flagged [" + string.Join(" | ", missed) + "]");
			string[] good = {
				"switch (Bars.Info.Category) { case ESymbolCategory.Future: break; }", "if (s.SymbolCurrency != MTPA_MCSymbolCurrency.eMTPA_MCSC_USD) throw new X();",
				"if ((s.UnsupportedFields & MTPA_SymbolFields.eMTPA_SF_Root) != 0) useParsed = true;", "EResolution res = Bars.Info.Resolution.Type;",
				"economicEvent.volatility = (EEventVolatility)Enum.Parse(typeof(EEventVolatility), line.volatility);", "string id = m_count.ToString();",
				"if (Bars.Info.Category == ESymbolCategory.Forex) return;", "var tier = (EEventTier)Enum.Parse(typeof(EEventTier), c[4]);", "int n = Bars.Info.Resolution.Size;",
				"var prop = typeof(Entry).GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);", "return d.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture);",
				"Output.WriteLine($\"category({info.Category}) zone({info.TimeZone}) res({info.Resolution.Type})\");", "string msg = \"cat \" + Bars.Info.Category;",
				"traceAlways(ETraceLevel.Error, null, \"category \" + Bars.Info.Category + \" unsupported\");", "if (x == \"a\") log($\"n({n})\");",
				"if (Bars.Info.Category == ESymbolCategory.Future && n == 12) return;", "int k = Convert.ToInt32(s, 10) == 12 ? 1 : 0;" };
			var falsePos = good.Where(g => McEnumLint(g, loc, own).Count != 0).ToList();
			Check(falsePos.Count == 0, "MI-T14 self-test: typed forms and repo-own enum parses pass [" + string.Join(" | ", falsePos) + "]");
			Check(McLocals("EResolution res = x; ESymbolCategory cat; MTPA_SymbolFields[] all = y; string s;").SetEquals(new[] { "res", "cat", "all" }), "MI-T14 self-test: MC-enum locals/fields are tracked");
			HashSet<string> lv = McLocals("var c = Bars.Info.Category; var z = info.TimeZone; var n = Bars.Info.Name; ESymbolCategory m_cat { get; set; } var r2 = Bars.Info.Resolution.Type;");
			Check(lv.SetEquals(new[] { "c", "z", "m_cat", "r2" }) && McEnumLint("if (c.ToString() == \"Future\") return;", lv, own).Count > 0
				&& McEnumLint("if (m_cat.ToString().Contains(\"FOREX\")) return;", lv, own).Count > 0 && McEnumLint("if (n.ToString() == \"ES\") return;", lv, own).Count == 0,
				"MI-T14 self-test: `var x = ..<MC member>;` and MC-enum auto-properties are tracked (and a var of a non-enum member is not) [" + string.Join(",", lv) + "]");
			Check(McEnums.Contains("MTPA_MCSymbolCategories") && McEnums.Contains("MTPA_SymbolFields") && McEnums.Length == 8, "MI-T14 scope = the eight MC enum types of spec rev 2.3 §10");
		}

		// (6) a file that holds both PowerLanguage.Function and PowerLanguage.Strategy must import Function inside the Strategy namespace.
		// File-level usings are easy to miss once a second namespace starts, and GX_OFFMC hides that half from the off-MC build.
		{
			var usingHits = new List<string>();
			foreach (string f in Directory.GetFiles(root, "*.CS").Concat(Directory.Exists(Path.Combine(root, "sandbox")) ? Directory.GetFiles(Path.Combine(root, "sandbox"), "*.CS") : new string[0]))
			{
				string problem = StrategyFunctionUsingProblem(File.ReadAllText(f));
				if (problem != null) usingHits.Add(Path.GetFileName(f) + ": " + problem);
			}
			foreach (string h in usingHits) Console.WriteLine("  strategy using: " + h);
			string badNs = "namespace PowerLanguage.Function {}\nnamespace PowerLanguage.Strategy {\n\tpublic class X {}\n}";
			string goodNs = "namespace PowerLanguage.Function {}\nnamespace PowerLanguage.Strategy {\n\tusing PowerLanguage.Function;\n\tpublic class X {}\n}";
			string onlyStrategy = "namespace PowerLanguage.Strategy {\n\tpublic class X {}\n}";
			Check(usingHits.Count == 0, "Strategy namespace in a Function file starts with using PowerLanguage.Function (" + usingHits.Count + ")");
			Check(StrategyFunctionUsingProblem(badNs) != null && StrategyFunctionUsingProblem(goodNs) == null && StrategyFunctionUsingProblem(onlyStrategy) == null,
				"self-test: a second namespace without the Function using fails, a file-level-only Strategy file does not");
		}

		// (7) research drafts in sandbox/ stay out of the production project (docs/research-strategy-header.md)
		SandboxGuard(root);

		// (8) T-SR3, toolkit-orderflow-sandboxrules-spec §B.4: _SandboxRules is deleted and must not come back.
		{
			// build output and staging copies (Generated / bin / obj, git-ignored) are not repo files
			var buildDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".git", "Generated", "bin", "obj" };
			var all = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
				.Where(f => !Path.GetRelativePath(root, f).Split(Path.DirectorySeparatorChar).SkipLast(1).Any(d => buildDirs.Contains(d))).ToList();
			var named = all.Where(f => string.Equals(Path.GetFileName(f), "_SandboxRules.Function.CS", StringComparison.OrdinalIgnoreCase)).ToList();
			foreach (string f in named) Console.WriteLine("  B.4 file: " + Path.GetRelativePath(root, f));
			Check(named.Count == 0, "B.4.1 no file named _SandboxRules.Function.CS anywhere in the repo (" + named.Count + ")");

			// studies and functions (.CS at the root and in sandbox/); test sources (.cs) name the retired symbols in their own guard checks
			var cs = Directory.GetFiles(root, "*.CS").Concat(Directory.Exists(Path.Combine(root, "sandbox")) ? Directory.GetFiles(Path.Combine(root, "sandbox"), "*.CS") : new string[0])
				.Where(f => Path.GetExtension(f) == ".CS").Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
			var refs = new List<string>(); var pit = new List<string>();
			foreach (string f in cs)
			{
				string name = Path.GetFileName(f);
				string code = StripBlockComments(File.ReadAllText(f));
				string[] lines = code.Split('\n');
				for (int i = 0; i < lines.Length; i++)
				{
					string l = StripComment(lines[i]);
					if (SandboxRulesRef.IsMatch(l)) refs.Add(name + ":" + (i + 1) + " `" + l + "`");
				}
				if (!PitTableHomes.Contains(name) && PitTable.IsMatch(code)) pit.Add(name);
			}
			foreach (string h in refs) Console.WriteLine("  B.4 reference: " + h);
			foreach (string h in pit) Console.WriteLine("  B.4 pit table: " + h);
			Check(cs.Count >= 200 && refs.Count == 0, "B.4.2 no .CS study or function references _SandboxRules or ESandboxSide / ESandboxGate / ESandboxExit / ERest (" + refs.Count + " hits in " + cs.Count + " files)");
			Check(pit.Count == 0, "B.4.3 no .CS file outside _CustomSignal, _InstrumentProfile and _GenericExit declares an exchange-lag or pit-hours table (" + pit.Count + ")");

			// self-tests
			Check(SandboxRulesRef.IsMatch("int q = _SandboxRules.ScaleQty(ExitMode, false);") && SandboxRulesRef.IsMatch("[Input] public ESandboxGate Gate { get; set; }")
				&& SandboxRulesRef.IsMatch("ERestStep s = ERest.Done;") && SandboxRulesRef.IsMatch("public ESandboxSide Side;") && SandboxRulesRef.IsMatch("ESandboxExit x;"),
				"B.4 self-test: _SandboxRules. and the three ESandbox enums are flagged");
			Check(SandboxRulesRef.IsMatch("ERest r = ERest.Look;") && !SandboxRulesRef.IsMatch("ERestStep r = ERestStep.Look;") && !SandboxRulesRef.IsMatch("EEntryGate g; EGxPreset p; ETradeSide t;"),
				"B.4 self-test: the retired ERest is flagged, the T-SR1 homes ERestStep / EEntryGate / EGxPreset / ETradeSide are not");
			Check(StripComment("int x = 1; // _SandboxRules.FlatBy(0)").IndexOf("_SandboxRules", StringComparison.Ordinal) < 0
				&& !SandboxRulesRef.IsMatch(StripBlockComments("/* old: _SandboxRules.PastFlat(t) */ int y;")),
				"B.4 self-test: // and /* */ comments are not references");
			Check(PitTable.IsMatch("static int LagMinutes(string ex) { return 60; }") && PitTable.IsMatch("void PitWindows() {}") && PitTable.IsMatch("x = ApplyPit(a);") && PitTable.IsMatch("RegularCloseEt(n)")
				&& PitTable.IsMatch("string[] ex = { \"NYMEX\", \"COMEX\" };") && !PitTable.IsMatch("string[] ex = { \"NYMEX\", \"CME\" };"),
				"B.4 self-test: a LagMinutes / PitWindows / ApplyPit / RegularCloseEt member or a NYMEX + COMEX string array is a pit table");
		}

		// (9) #199 native compile fix: every root and sandbox .CS file that uses a PowerLanguage.Function type has `using PowerLanguage.Function;`
		{
			SortedSet<string> ft = FunctionTypes(root);
			var fnFiles = Directory.GetFiles(root, "*.CS").ToList();
			if (Directory.Exists(Path.Combine(root, "sandbox"))) fnFiles.AddRange(Directory.GetFiles(Path.Combine(root, "sandbox"), "*.CS"));
			var fnHits = new List<string>();
			foreach (string f in fnFiles.OrderBy(x => x, StringComparer.Ordinal))
			{
				List<string> fnMiss = FunctionUsingMissing(File.ReadAllText(f), ft);
				if (fnMiss.Count > 0) fnHits.Add(Path.GetRelativePath(root, f) + " uses " + string.Join(", ", fnMiss));
			}
			foreach (string h in fnHits) Console.WriteLine("  Function using: " + h);
			Check(ft.Contains("ESizingMode") && ft.Contains("_PortSize") && ft.Count >= 200, "#199 Function-using lint: type set from *.Function.CS has ESizingMode and _PortSize (" + ft.Count + " types)");
			Check(fnHits.Count == 0, "#199 every root and sandbox .CS file that uses a PowerLanguage.Function type has using PowerLanguage.Function; (" + fnHits.Count + " of " + fnFiles.Count + " files)");
			string bad = "using System;\nnamespace PowerLanguage.Strategy\n{\n\tpublic class X { [Input] public ESizingMode SizingMode { get; set; } void f() { RiskPct = _PortSize.RiskPctDefault; } }\n}\n";
			string good = bad.Replace("using System;\n", "using System;\nusing PowerLanguage.Function;\n");
			string qual = bad.Replace("ESizingMode SizingMode", "Function.ESizingMode SizingMode").Replace("_PortSize.RiskPctDefault", "Function._PortSize.RiskPctDefault");
			string inFn = "namespace PowerLanguage.Function { public class Y { ESizingMode m; } }";
			string comment = "namespace PowerLanguage.Strategy { /* ESizingMode */ public class Z { string s = \"_PortSize\"; } }   // _PortSize";
			Check(FunctionUsingMissing(bad, ft).SequenceEqual(new[] { "ESizingMode", "_PortSize" }) && FunctionUsingMissing(good, ft).Count == 0
				&& FunctionUsingMissing(qual, ft).Count == 0 && FunctionUsingMissing(inFn, ft).Count == 0 && FunctionUsingMissing(comment, ft).Count == 0,
				"#199 Function-using lint self-test: missing using flagged; the using, Function.-qualified names, the Function namespace and comments / strings pass");
		}

		// (10) Custom-draw indicator suite (specs/indicators/00-custom-draw-foundation.md §8, §10.1 F-T11 / F-T13; 01-volume-profile-indicator.md VP-T13)
		{
			Func<string, string> code = t => Regex.Replace(Regex.Replace(t, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
			var indFiles = Directory.GetFiles(root, "_IND_*.Indicator.CS").Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToList();
			var suite = new List<string> { "_CustomDrawHelper.Function.CS", "_IndicatorHostHelper.Function.CS", "_IndicatorEngineHost.Function.CS" };
			suite.AddRange(indFiles);
			string plProj = File.ReadAllText(Path.Combine(root, "PLStudies.csproj"));
			Check(indFiles.Count >= 1 && suite.All(f => File.Exists(Path.Combine(root, f))), "IND lint: the custom-draw foundation files and at least one _IND_ indicator exist (" + indFiles.Count + ")");
			Check(!Directory.Exists(Path.Combine(root, "indicators")), "IND lint: indicator sources live in the repo root only (no indicators/ copy)");
			foreach (string f in suite.Where(x => File.Exists(Path.Combine(root, x))))
			{
				string raw = File.ReadAllText(Path.Combine(root, f)), c = code(raw);
				Check(plProj.Contains("<Compile Include=\"" + f + "\" />"), "IND lint: " + f + " has its Compile Include in PLStudies.csproj");
				Check(!c.Contains("StreamWriter") && !c.Contains("Enum.Parse") && !c.Contains("Enum.TryParse") && !c.Contains("GetType().GetProperty") && !c.Contains("GetMethod("), "IND lint: " + f + " has no StreamWriter, Enum.Parse or member reflection");
				Check(!Regex.IsMatch(c, @"\.ToString\(\s*""[hH]{2}:mm"), "IND lint: " + f + " escapes the colon in time formats (@\"hh\\:mm\")");
				Check(!Regex.IsMatch(c, @"/\s*100(\.0)?\b"), "IND lint: " + f + " has no / 100 (percent inputs are 0..1 fractions)");
				Check(!Regex.IsMatch(c, @"(?<![\w_])VolumeProfile\s*\.|VolumeProfileByDataStream"), "IND lint: " + f + " does not use the built-in VolumeProfile collection");
				Check(!Regex.IsMatch(c, @"(?<![\w.])Environment\.NewLine"), "IND lint: " + f + " qualifies System.Environment.NewLine (bare Environment is the MC property in studies)");
			}
			foreach (string f in indFiles)
			{
				string raw = File.ReadAllText(Path.Combine(root, f)), c = code(raw);
				Check(raw.Contains("[UpdateOnEveryTick(false)]") && Regex.IsMatch(c, @"class\s+\w+\s*:\s*IndicatorObject\s*,\s*IChartCustomDrawer"), "IND lint: " + f + " is [UpdateOnEveryTick(false)] and an IChartCustomDrawer");
				int a = raw.IndexOf("// <draw-path>", StringComparison.Ordinal), b = raw.IndexOf("// </draw-path>", StringComparison.Ordinal);
				string draw = a >= 0 && b > a ? code(raw.Substring(a, b - a)) : null;
				Check(draw != null && draw.Contains("IChartCustomDrawer.Draw(") && !draw.Contains("Output.") && !draw.Contains("File.") && !Regex.IsMatch(draw, @"\bLog\("),
					"IND lint: " + f + " Draw sits inside the draw-path markers and writes no Output / file (paint thread queues only)");
				Check(draw != null && !Regex.IsMatch(draw, @"FinalDraw\s*(==|!=|\))|!\s*\w+\.FinalDraw"), "IND lint: " + f + " gates drawing on the phase only, not FinalDraw (Step-0 probe)");
				Match calc = Regex.Match(c, @"protected override void CalcBar\(\)(.*?)protected override void", RegexOptions.Singleline);
				Check(calc.Success && !calc.Groups[1].Value.Contains("ReDraw("), "IND lint: " + f + " calls no ReDraw() inside CalcBar");
				var inputs = Regex.Matches(c, @"\[Input\]\s*public\s+[\w.<>]+\s+(\w+)\s*\{").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
				var missing = new List<string>();
				foreach (string name in inputs)
				{
					Match blk = Regex.Match(raw, @"// Input: " + Regex.Escape(name) + @"\r?\n((?://.*\r?\n){7})");
					bool ok = blk.Success;
					if (ok) foreach (string field in new[] { "Purpose:", "Default:", "Units:", "Range:", "Effect:", "Interactions:", "Fixed or research-tuned:" }) ok &= blk.Groups[1].Value.Contains("// " + field);
					if (!ok) missing.Add(name);
				}
				Check(inputs.Count > 0 && missing.Count == 0, "IND lint: " + f + " every [Input] has a 7-field // Input: block (" + inputs.Count + " inputs; missing " + string.Join(",", missing) + ")");
			}
			Check(Regex.IsMatch("x.ToString(\"hh:mm\")", @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch("x.ToString(@\"hh\\:mm\", c)", @"\.ToString\(\s*""[hH]{2}:mm"), "IND lint self-test: unescaped hh:mm flagged, @\"hh\\:mm\" passes");
		}

		Console.WriteLine($"RepoLintTests: {s_pass} passed, {s_fail} failed");
		return s_fail == 0 ? 0 : 1;
	}
}
