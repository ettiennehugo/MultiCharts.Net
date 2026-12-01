using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using PowerLanguage.Function;
using PowerLanguage.Strategy;

// T-SR1 parity (specs/toolkit-orderflow-sandboxrules-spec.md §B.5.1, SR-3): the entry-gate rules moved from
// sandbox/_SandboxRules.Function.CS to _EntryGates.Function.CS (EEntryGate) must give the same outputs.
//  - golden/entry-gates.csv holds per-(function, gate, side) digests of the PRE-T-SR1 _SandboxRules over a generated
//    input grid. It was written once with the old file (bcc80b0):
//      git show bcc80b0:sandbox/_SandboxRules.Function.CS > /tmp/old.cs && RULES_SRC=/tmp/old.cs bash run.sh --write-golden
//    It stays after T-SR3 deletes _SandboxRules (the old-file link goes, the golden CSV stays).
//  - The new home and the [Obsolete] forwarders are each checked against the golden CSV, so old == new == forwarder.
//  - E6: EEntryGate keeps ESandboxGate's member order and numeric values.
static class Program
{
	static int pass, fail;
	static void Check(bool ok, string what) { if (ok) pass++; else { fail++; Console.WriteLine("FAIL: " + what); } }

	static readonly double[] Levels = { double.NaN, -1, 0, 99.5, 100, 100.5 };            // prior POC (vs close 100)
	static readonly double[] Ranges = { double.NaN, 0, 0.9, 1, 1.1, 1.2, 1.3, 1.9, 2, 2.1 }; // session high (low 0), so high - low hits the ATR 2 edges 0.5x, 0.6x, 1x exactly
	static readonly double[] Atrs = { double.NaN, -1, 0, 2 };
	static readonly double[] Smas = { double.NaN, 0, 99.5, 100, 100.5 };
	static readonly double[] Prevs = { double.NaN, 0, 99.5, 100, 100.5 };
	static readonly int[] Fams = { 0, 2, 3, 4 };
	static readonly double[] NrPoc = { double.NaN, -1, 0, 99.5 }, NrSma = { double.NaN, 0, 100 }, NrPrev = { double.NaN, -1, 0, 99.5 }, NrAtr = { double.NaN, -1, 0, 2 };

	static string D(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("R", CultureInfo.InvariantCulture); }
	static string B(bool v) { return v ? "1" : "0"; }

	interface IRules
	{
		bool Allows(int g, bool buy, double close, double poc, double hi, double lo, double atr, double sma, double prev, int fam);
		void Needs(int g, bool cud, out bool own, out bool daily, out bool dvp);
		bool ReadsDaily(int g);
		string NotReady(int g, double poc, double sma, double prev, double atr, bool dvpOn);
	}

	sealed class NewHome : IRules
	{
		public bool Allows(int g, bool buy, double c, double p, double h, double l, double a, double s, double pr, int f) { return _EntryGates.GateAllows((EEntryGate)g, buy, c, p, h, l, a, s, pr, f); }
		public void Needs(int g, bool cud, out bool o, out bool d, out bool v) { _EntryGates.GateNeeds((EEntryGate)g, cud, out o, out d, out v); }
		public bool ReadsDaily(int g) { return _EntryGates.GateReadsDaily((EEntryGate)g); }
		public string NotReady(int g, double p, double s, double pr, double a, bool dvp) { return _EntryGates.GateNotReady((EEntryGate)g, p, s, pr, a, dvp); }
	}

	sealed class Sandbox : IRules   // the forwarders now; the original code when RULES_SRC is the pre-T-SR1 file
	{
		public bool Allows(int g, bool buy, double c, double p, double h, double l, double a, double s, double pr, int f) { return _SandboxRules.GateAllows((ESandboxGate)g, buy, c, p, h, l, a, s, pr, f); }
		public void Needs(int g, bool cud, out bool o, out bool d, out bool v) { _SandboxRules.GateNeeds((ESandboxGate)g, cud, out o, out d, out v); }
		public bool ReadsDaily(int g) { return _SandboxRules.GateReadsDaily((ESandboxGate)g); }
		public string NotReady(int g, double p, double s, double pr, double a, bool dvp) { return _SandboxRules.GateNotReady((ESandboxGate)g, p, s, pr, a, dvp); }
	}

	static string Sha(StringBuilder sb)
	{
		using (SHA256 h = SHA256.Create())
			return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())).Select(b => b.ToString("x2")));
	}

	// One CSV row per (function, gate, side or flag): function,gate,name,arg,rows,hits,sha256
	static List<string> Table(IRules r)
	{
		var rows = new List<string>();
		foreach (EEntryGate eg in (EEntryGate[])Enum.GetValues(typeof(EEntryGate)))
		{
			int g = (int)eg; string n = eg.ToString();
			foreach (bool buy in new[] { true, false })
			{
				var sb = new StringBuilder(); int count = 0, hits = 0;
				foreach (double p in Levels) foreach (double rg in Ranges) foreach (double a in Atrs) foreach (double s in Smas) foreach (double pr in Prevs) foreach (int f in Fams)
				{
					double lo = 0, hi = rg;   // lo 0 so high - low is exactly rg (the 0.5x / 0.6x / 1x ATR edges are exact)
					bool ok = r.Allows(g, buy, 100, p, hi, lo, a, s, pr, f);
					sb.Append(D(p)).Append(',').Append(D(rg)).Append(',').Append(D(a)).Append(',').Append(D(s)).Append(',').Append(D(pr)).Append(',').Append(f).Append(',').Append(B(ok)).Append('\n');
					count++; if (ok) hits++;
				}
				rows.Add("GateAllows," + g + "," + n + "," + (buy ? "buy" : "sell") + "," + count + "," + hits + "," + Sha(sb));
			}
			foreach (bool cud in new[] { false, true })
			{
				bool o, d, v; r.Needs(g, cud, out o, out d, out v);
				rows.Add("GateNeeds," + g + "," + n + ",cud=" + B(cud) + ",1," + B(o) + B(d) + B(v) + ",-");
			}
			rows.Add("GateReadsDaily," + g + "," + n + ",-,1," + B(r.ReadsDaily(g)) + ",-");
			{
				var sb = new StringBuilder(); int count = 0, hits = 0;
				foreach (double p in NrPoc) foreach (double s in NrSma) foreach (double pr in NrPrev) foreach (double a in NrAtr) foreach (bool dvp in new[] { false, true })
				{
					string why = r.NotReady(g, p, s, pr, a, dvp);
					sb.Append(D(p)).Append(',').Append(D(s)).Append(',').Append(D(pr)).Append(',').Append(D(a)).Append(',').Append(B(dvp)).Append(',').Append(why ?? "~").Append('\n');
					count++; if (why != null) hits++;
				}
				rows.Add("GateNotReady," + g + "," + n + ",-," + count + "," + hits + "," + Sha(sb));
			}
		}
		return rows;
	}

	const string Header = "function,gate,name,arg,rows,hits,sha256";

	static void Compare(string what, List<string> got, List<string> want)
	{
		Check(got.Count == want.Count, what + ": " + got.Count + " rows vs golden " + want.Count);
		for (int i = 0; i < Math.Min(got.Count, want.Count); i++)
			Check(got[i] == want[i], what + " row " + i + ": got [" + got[i] + "] golden [" + want[i] + "]");
	}

	static void EnumIdentity()
	{
		var a = (EEntryGate[])Enum.GetValues(typeof(EEntryGate));
		var b = (ESandboxGate[])Enum.GetValues(typeof(ESandboxGate));
		Check(a.Length == 9 && b.Length == 9, "E6: nine gates in both enums (" + a.Length + ", " + b.Length + ")");
		for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
			Check((int)a[i] == i && (int)b[i] == i && a[i].ToString() == b[i].ToString(), "E6: member " + i + " " + a[i] + " = ESandboxGate." + b[i] + " with the same value");
		Check(Enum.GetUnderlyingType(typeof(EEntryGate)) == typeof(int), "E6: EEntryGate is int-backed like ESandboxGate");
		Check(EEntryGate.Off == default(EEntryGate), "E6: Off is the default (0) value");
		Check(typeof(EEntryGate).Namespace == "PowerLanguage.Function" && typeof(_EntryGates).IsAbstract && typeof(_EntryGates).IsSealed, "_EntryGates is a static class in PowerLanguage.Function");
	}

	static int Main(string[] args)
	{
		string golden = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "golden", "entry-gates.csv"));
		if (args.Length > 0 && args[0] == "--write-golden")
		{
			List<string> old = Table(new Sandbox());
			File.WriteAllText(golden, Header + "\n" + string.Join("\n", old) + "\n");
			Console.WriteLine("wrote " + golden + " (" + old.Count + " rows) from the staged _SandboxRules");
			return 0;
		}
		Check(File.Exists(golden), "golden/entry-gates.csv present");
		List<string> want = File.Exists(golden) ? File.ReadAllLines(golden).Where(l => l.Length > 0).ToList() : new List<string>();
		Check(want.Count > 0 && want[0] == Header, "golden header");
		if (want.Count > 0) want.RemoveAt(0);
		Compare("_EntryGates vs golden (pre-T-SR1 _SandboxRules)", Table(new NewHome()), want);
		Compare("_SandboxRules forwarders vs golden", Table(new Sandbox()), want);
		EnumIdentity();
		Console.WriteLine("SandboxRulesParityTests: " + pass + " passed, " + fail + " failed");
		return fail == 0 ? 0 : 1;
	}
}
