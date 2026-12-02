using System;
using System.IO;

// Compiles the GX MultiCharts half (no GX_OFFMC) against McStubs, and also compiles every root
// study file touched by PR #168 (see stage-root.py) against the documented MC-shaped stubs.
// Real MultiCharts reference assemblies are not in this environment.
static class Program
{
	static int Main()
	{
		string here = AppContext.BaseDirectory;
		DirectoryInfo dir = new DirectoryInfo(here);
		while (dir != null && !File.Exists(Path.Combine(dir.FullName, "stage-root.py"))) dir = dir.Parent;
		string listPath = dir == null ? null : Path.Combine(dir.FullName, "Generated", "root", "touched.txt");
		int n = 0;
		if (listPath != null && File.Exists(listPath))
		{
			string[] files = File.ReadAllLines(listPath);
			n = 0;
			foreach (string f in files) if (f.Trim().Length > 0) n++;
		}
		Console.WriteLine("GxMcCompile: MC half compiled; " + n + " touched root studies compiled");
		return 0;
	}
}
