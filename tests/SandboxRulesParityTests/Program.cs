using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using PowerLanguage.Function;
using PowerLanguage.Strategy;

// T-SR1 parity (specs/toolkit-orderflow-sandboxrules-spec.md §B.5.1): every _SandboxRules member T-SR1 promotes must give the
// same outputs from its new home: SR-1 side (_EntryGates.SideAllows), SR-2 resting entry (RestingEntryState.Step), SR-3 gates
// (_EntryGates.Gate*), SR-4 exit presets (ExitConfig.PresetParams / ApplyPreset), SR-6 ring (_BarRing.AgoOrNaN), SR-10 mid T1
// (_ExitEngine.MidT1Points). SR-8 (flat-by out of _SandboxRules) is checked against the frozen LagMinutes / Shift below; the full
// chain (SR-7 row, FlatByHHMM -1, exchangeTimeZoneId) is in tests/GxMcCompile (golden/flatby-old.csv, Sr8Parity).
//  - golden/sandbox-rules.csv holds per-(function, gate, side) digests of the PRE-T-SR1 _SandboxRules over a generated
//    input grid. It was written once with the old file (bcc80b0), through the gen.sh copy step that T-SR3 removed along with
//    sandbox/_SandboxRules.Function.CS. The golden CSV stays (the old file is still in git history at bcc80b0).
//  - The new homes are checked against the golden CSV (old == new). The [Obsolete] forwarders have been deleted.
//  - E6: EEntryGate / ETradeSide / EGxPreset / ERestStep keep the member order and numeric values of the retired sandbox enums
//    (ESandboxGate / ESandboxSide / ESandboxExit / ERest, removed with T-SR2). Their names are frozen below, as at bcc80b0.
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
		bool Side(int side, bool buy);
		bool Scale(int mode, out double t1, out double pct, out bool be);
		void Preset(ExitConfig c, int mode);   // the 88 sandbox hosts' honorExit block (old) vs ExitConfig.ApplyPreset (new)
		double Mid(bool lng, double entry, double target, double tick);
		int RestA(int pos, ref int prev, ref bool filled, ref int anchorAt, int anchor, ref bool on, bool window);
		int RestB(int pos, int entries, ref int seen, ref int prev, ref bool filled, ref int anchorAt, int anchor, ref bool on, bool window);
		RingBar Ago(_BarRing r, int ago);
	}

	// The honorExit block every sandbox ScaleExit host runs (identical in all 88 files at bcc80b0).
	static void HostBlock(ExitConfig c, bool ok, double t1, double pct, bool be)
	{
		if (!ok) return;
		c.TargetMode = pct > 0 ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
		c.T1Unit = ETriggerUnit.RMultiple;
		c.T1Value = t1;
		c.T1ScalePct = pct;
		c.FinalTargetUnit = ETriggerUnit.RMultiple;
		c.FinalTargetValue = t1;
		if (be) c.BreakEven = EBreakEven.AfterT1;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
	}

	sealed class NewHome : IRules
	{
		public bool Allows(int g, bool buy, double c, double p, double h, double l, double a, double s, double pr, int f) { return _EntryGates.GateAllows((EEntryGate)g, buy, c, p, h, l, a, s, pr, f); }
		public void Needs(int g, bool cud, out bool o, out bool d, out bool v) { _EntryGates.GateNeeds((EEntryGate)g, cud, out o, out d, out v); }
		public bool ReadsDaily(int g) { return _EntryGates.GateReadsDaily((EEntryGate)g); }
		public string NotReady(int g, double p, double s, double pr, double a, bool dvp) { return _EntryGates.GateNotReady((EEntryGate)g, p, s, pr, a, dvp); }
		public bool Side(int side, bool buy) { return _EntryGates.SideAllows((ETradeSide)side, buy); }
		public bool Scale(int m, out double t1, out double pct, out bool be) { return ExitConfig.PresetParams((EGxPreset)m, out t1, out pct, out be); }
		public void Preset(ExitConfig c, int m) { c.ApplyPreset((EGxPreset)m); }
		public double Mid(bool l, double e, double t, double k) { return _ExitEngine.MidT1Points(l, e, t, k); }
		public int RestA(int pos, ref int prev, ref bool filled, ref int at, int anchor, ref bool on, bool window)
		{
			var st = new RestingEntryState { PrevPosition = prev, Filled = filled, FillAnchor = at, On = on };
			int r = (int)st.Step(pos, anchor, window);
			prev = st.PrevPosition; filled = st.Filled; at = st.FillAnchor; on = st.On; return r;
		}
		public int RestB(int pos, int entries, ref int seen, ref int prev, ref bool filled, ref int at, int anchor, ref bool on, bool window)
		{
			var st = new RestingEntryState { PrevPosition = prev, SeenEntries = seen, Filled = filled, FillAnchor = at, On = on };
			int r = (int)st.Step(pos, entries, anchor, window);
			seen = st.SeenEntries; prev = st.PrevPosition; filled = st.Filled; at = st.FillAnchor; on = st.On; return r;
		}
		public RingBar Ago(_BarRing r, int ago) { return r == null ? _BarRing.NaNBar : r.AgoOrNaN(ago); }
	}

	static string Cfg(ExitConfig c)
	{
		// the golden CSV (pre-T-SR1) stores T1ScalePct as a percent integer, so the fraction is written as round(100 * fraction)
		return c.TargetMode + "|" + c.T1Unit + "|" + D(c.T1Value) + "|" + (int)Math.Round(c.T1ScalePct * 100) + "|" + c.FinalTargetUnit + "|" + D(c.FinalTargetValue) + "|" + c.BreakEven + "|" + c.SingleLotMode
			+ "|" + c.BreakEvenUnit + "|" + D(c.BreakEvenValue) + "|" + c.TrailMode + "|" + c.TrailStart + "|" + c.InitialStop + "|" + c.SessionExit + "|" + c.FlatByHHMM;
	}

	static ExitConfig Baseline(int k)
	{
		var c = new ExitConfig { Embedded = true, InitialStop = EInitialStop.EntryProvided };   // the embedded host default (_CustomSignal m_gxCfg)
		if (k == 1) { c.BreakEven = EBreakEven.Off; c.TargetMode = ETargetMode.None; c.SingleLotMode = ESingleLotMode.RunnerOnly; c.T1Unit = ETriggerUnit.Points; c.T1Value = 7; c.FinalTargetValue = 9; }
		if (k == 2) { c.BreakEven = EBreakEven.AtTrigger; c.T1ScalePct = 0.33; c.FinalTargetUnit = ETriggerUnit.Ticks; c.TrailMode = ETrailMode.None; }
		return c;
	}

	static string Bar(RingBar b)
	{
		return b.bar + "," + b.time.Ticks + "," + b.tradingDay.Ticks + "," + D(b.o) + "," + D(b.h) + "," + D(b.l) + "," + D(b.c) + "," + D(b.v) + "," + D(b.up) + "," + D(b.down) + "," + B(b.rth) + B(b.rollBar) + B(b.rollMixed);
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
		// SR-1 side
		foreach (ETradeSide side in (ETradeSide[])Enum.GetValues(typeof(ETradeSide)))
			foreach (bool buy in new[] { true, false })
				rows.Add("SideAllows," + (int)side + "," + side + "," + (buy ? "buy" : "sell") + ",1," + B(r.Side((int)side, buy)) + ",-");
		// SR-4 presets: the values, then the config after the host block (old) / ApplyPreset (new) on three starting configs
		foreach (EGxPreset m in (EGxPreset[])Enum.GetValues(typeof(EGxPreset)))
		{
			double t1, pct; bool be; bool ok = r.Scale((int)m, out t1, out pct, out be);
			rows.Add("ScaleExit," + (int)m + "," + m + ",-,1," + B(ok) + "|" + D(t1) + "|" + (int)Math.Round(pct * 100) + "|" + B(be) + ",-");
			for (int k = 0; k < 3; k++)
			{
				ExitConfig c = Baseline(k); r.Preset(c, (int)m);
				rows.Add("ApplyPreset," + (int)m + "," + m + ",base" + k + ",1," + Cfg(c) + ",-");
			}
		}
		// SR-10 mid T1 over a grid of sides, entries, target offsets (in ticks, some off-grid) and tick sizes
		foreach (bool lng in new[] { true, false })
		{
			var sb = new StringBuilder(); int count = 0, hits = 0;
			foreach (double tick in new[] { double.NaN, -0.25, 0, 0.25, 0.01, 1.0 / 32, 0.5 })
				foreach (double entry in new[] { double.NaN, 5000, 100.03, 0 })
					for (int q = -12; q <= 170; q++)
					{
						double off = q / 4.0;   // -3 .. 42.5 ticks in quarter ticks
						double tk = tick > 0 ? tick : 0.25;
						double target = double.IsNaN(entry) ? 5000 + off : entry + (lng ? 1 : -1) * off * tk;
						if (q == 170) target = double.NaN;
						double v = r.Mid(lng, entry, target, tick);
						sb.Append(D(tick)).Append(',').Append(D(entry)).Append(',').Append(D(target)).Append(',').Append(D(v)).Append('\n');
						count++; if (!double.IsNaN(v)) hits++;
					}
			rows.Add("MidT1Points,-,-," + (lng ? "long" : "short") + "," + count + "," + hits + "," + Sha(sb));
		}
		// SR-2 resting entry: seeded random host sequences through both Rest overloads (the host sets On when it sends the order)
		for (int overload = 0; overload < 2; overload++)
		{
			var rng = new _Rng(_Rng.Seed(162, 1, overload));
			var sb = new StringBuilder(); int count = 0; var tally = new int[4];
			for (int seq = 0; seq < 3000; seq++)
			{
				int prev = 0, at = -1, seen = 0, entries = 0; bool filled = false, on = false;
				for (int step = 0; step < 24; step++)
				{
					if (rng.NextDouble() < 0.4) on = true;
					int pos = rng.NextDouble() < 0.6 ? 0 : (rng.NextDouble() < 0.5 ? 1 : -1);
					if (rng.NextDouble() < 0.25) entries++;
					if (rng.NextDouble() < 0.05) { entries = 0; seen = rng.NextDouble() < 0.5 ? 0 : seen; }   // a new trading day
					if (rng.NextDouble() < 0.05) { filled = false; }                                           // host day reset
					int anchor = (int)(rng.NextDouble() * 3);
					bool window = rng.NextDouble() < 0.7;
					int res = overload == 0 ? r.RestA(pos, ref prev, ref filled, ref at, anchor, ref on, window)
						: r.RestB(pos, entries, ref seen, ref prev, ref filled, ref at, anchor, ref on, window);
					sb.Append(res).Append(',').Append(prev).Append(',').Append(B(filled)).Append(',').Append(at).Append(',').Append(B(on)).Append(',').Append(seen).Append('\n');
					count++; tally[res]++;
				}
			}
			rows.Add("Rest,-,-,overload" + (overload == 0 ? "Position" : "Entries") + "," + count + "," + string.Join("/", tally) + "," + Sha(sb));
		}
		// SR-6 ring lookback: null ring, empty, partly filled and wrapped rings, ago -2 .. Count + 2
		{
			var sb = new StringBuilder(); int count = 0, hits = 0;
			sb.Append("null,").Append(Bar(r.Ago(null, 0))).Append('\n'); count++;
			foreach (int cap in new[] { 1, 5, 64 })
				foreach (int adds in new[] { 0, 1, 3, 5, 70 })
				{
					var ring = new _BarRing(cap);
					for (int i = 0; i < adds; i++)
						ring.Add(new RingBar { bar = i, time = new DateTime(2024, 3, 1).AddMinutes(i), tradingDay = new DateTime(2024, 3, 1), o = 100 + i, h = 101 + i, l = 99 + i, c = 100.5 + i, v = 10 * i, up = i, down = 2 * i, rth = i % 2 == 0, rollBar = i == 3, rollMixed = i == 4 });
					for (int ago = -2; ago <= ring.Count + 2; ago++)
					{
						RingBar b = r.Ago(ring, ago);
						sb.Append(cap).Append(',').Append(adds).Append(',').Append(ago).Append(',').Append(Bar(b)).Append('\n');
						count++; if (b.bar >= 0) hits++;
					}
				}
			rows.Add("RingAgo,-,-,-," + count + "," + hits + "," + Sha(sb));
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
		string[] b = OldGate;
		Check(a.Length == 9 && b.Length == 9, "E6: nine gates in both enums (" + a.Length + ", " + b.Length + ")");
		for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
			Check((int)a[i] == i && a[i].ToString() == b[i], "E6: member " + i + " " + a[i] + " = ESandboxGate." + b[i] + " with the same value");
		Check(Enum.GetUnderlyingType(typeof(EEntryGate)) == typeof(int), "E6: EEntryGate is int-backed like ESandboxGate");
		Check(EEntryGate.Off == default(EEntryGate), "E6: Off is the default (0) value");
		Check(typeof(EEntryGate).Namespace == "PowerLanguage.Function" && typeof(_EntryGates).IsAbstract && typeof(_EntryGates).IsSealed, "_EntryGates is a static class in PowerLanguage.Function");
		Same<ETradeSide>("ETradeSide", OldSide);
		Same<EGxPreset>("EGxPreset", OldExit);
		Same<ERestStep>("ERestStep", OldRest);
		Check(typeof(_EntryGates).Assembly.GetType("PowerLanguage.Strategy.ESandboxSide") == null && typeof(_EntryGates).Assembly.GetType("PowerLanguage.Strategy.ESandboxGate") == null
			&& typeof(_EntryGates).Assembly.GetType("PowerLanguage.Strategy.ESandboxExit") == null && typeof(_EntryGates).Assembly.GetType("PowerLanguage.Strategy.ERest") == null,
			"T-SR2: the sandbox enums are removed (no [Obsolete] shims)");
		Check(new ExitConfig().T1Mode == ET1Mode.Trigger && (int)ET1Mode.Trigger == 0, "SR-10: ExitConfig.T1Mode defaults to Trigger (0), today's behaviour");
	}

	// The retired sandbox enums (bcc80b0 .. T-SR2), frozen: member i had value i. Saved workspace Inputs store these values.
	static readonly string[] OldGate = { "Off", "ValueMigration", "Balance", "DayType", "Noise", "Trend", "Compression", "ThreeFamily", "FitRegime" };
	static readonly string[] OldSide = { "Long", "Short", "Both" };
	static readonly string[] OldExit = { "Off", "HvnTarget", "NakedPoc", "BalanceWidth", "Partial1R", "FixedR", "Partial15R", "BreakEven3R", "FreeRoll" };
	static readonly string[] OldRest = { "Look", "InPosition", "Done", "Resend" };

	static void Same<TNew>(string what, string[] b)
	{
		Array a = Enum.GetValues(typeof(TNew)); int n = b.Length;
		Check(a.Length == n, "E6: " + what + " has " + n + " members like the retired sandbox enum (" + a.Length + ")");
		for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
			Check(Convert.ToInt32(a.GetValue(i)) == i && a.GetValue(i).ToString() == b[i],
				"E6: " + what + " member " + i + " " + a.GetValue(i) + " = " + b[i] + " with the same value");
	}

	static int Main(string[] args)
	{
		string golden = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "golden", "sandbox-rules.csv"));
		if (args.Length > 0 && args[0] == "--write-golden")
		{
			Console.Error.WriteLine("golden/sandbox-rules.csv is frozen (written once from the pre-T-SR1 _SandboxRules at bcc80b0). Do not regenerate it.");
			return 2;
		}
		Check(File.Exists(golden), "golden/sandbox-rules.csv present");
		List<string> want = File.Exists(golden) ? File.ReadAllLines(golden).Where(l => l.Length > 0).ToList() : new List<string>();
		Check(want.Count > 0 && want[0] == Header, "golden header");
		if (want.Count > 0) want.RemoveAt(0);
		Compare("_EntryGates vs golden (pre-T-SR1 _SandboxRules)", Table(new NewHome()), want);
		EnumIdentity();
		SkipLogDetails();
		Sr8Pure();
		Console.WriteLine("SandboxRulesParityTests: " + pass + " passed, " + fail + " failed");
		return fail == 0 ? 0 : 1;
	}

	// Skip log: the pure decisions and the values written for them (the PS-23 IC 25,000 case: limit $250, a 10-point ES stop = $500).
	static void SkipLogDetails()
	{
		string reason, detail;
		Check(!_EntryGates.RiskBudgetOk(5000.25, 4990.25, 1, 50, 0.01, f => 25000 * f, true, out reason, out detail) && reason == "risk budget"
			&& detail == "entry(5000.25) stop(4990.25) distance(10 pts) x bpv(50) x qty(1) = risk $500.00 > limit $250.00 (1% of equity)", "RiskBudgetOk detail: " + detail);
		Check(_EntryGates.RiskBudgetOk(5000.25, 4990.25, 1, 50, 0.01, f => 10000000 * f, true, out reason, out detail) && reason == null && detail == null, "RiskBudgetOk fits at IC 10M with no reason");
		Check(!_EntryGates.RiskBudgetOk(100, 100, 1, 50, 0.01, f => { throw new InvalidOperationException(); }, true, out reason, out detail) && reason == "stop distance zero", "RiskBudgetOk: zero distance, no equity read");
		string d;
		Check(_EntryGates.RiskOver(10, 1, 50, 0.01, f => 25000 * f, out d) && d.Contains("risk $500.00 > limit $250.00"), "RiskOver reports over budget with the values");
		Check(!_EntryGates.RiskOver(double.NaN, 1, 50, 0.01, f => 25000 * f, out d) && d == null, "RiskOver: a NaN distance is not over (as the removed overRiskBudget)");
		Check(!_EntryGates.RiskOver(4, 1, 50, 0.01, f => 25000 * f, out d) && d == null, "RiskOver: 4 points ($200) fits the $250 limit");
		string g = _EntryGates.GateDetail(EEntryGate.ValueMigration, true, 5001.5, double.NaN, 5002, 4999, 12.5, double.NaN, 4998, 0);
		Check(g == "buy close(5001.5) priorPoc(NaN) sessionHigh(5002) sessionLow(4999) atr14(12.5) sma200(NaN) priorClose(4998) families(0)", "GateDetail: " + g);
	}

	// SR-8: the pure halves of the flat-by path that replace the removed _SandboxRules.FlatBy / EtToExchangeHhmm / LagMinutes / Shift.
	// Frozen reference: Shift from bcc80b0 (minutes, wrapped inside the day) and the 60-minute ET to CT lag.
	static int OldShift(int hhmm, int minutes)
	{
		int mins = (hhmm / 100) * 60 + (hhmm % 100) + minutes;
		mins %= 24 * 60;
		if (mins < 0) mins += 24 * 60;
		return (mins / 60) * 100 + (mins % 60);
	}
	static TimeZoneInfo Tz(string windows, string iana)
	{
		try { return TimeZoneInfo.FindSystemTimeZoneById(windows); } catch (Exception) { return TimeZoneInfo.FindSystemTimeZoneById(iana); }
	}
	static void Sr8Pure()
	{
		// -1: GX flat-by is five minutes before the regular-session end, for every clock of the day from 00:05 (the old FlatBy subtracted 5 minutes with a wrap)
		int bad = 0, n = 0;
		for (int h = 0; h < 24; h++)
			for (int m = 0; m < 60; m++)
			{
				int end = h * 100 + m; if (end < 5) continue; n++;
				ExitSession.FlatByChoice c = ExitSession.ChooseFlatBy(-1, true, "rth", end);
				if (!c.Resolved || c.Source != "rth" || c.Hhmm != OldShift(end, -5)) bad++;
			}
		Check(bad == 0, "SR-8 FlatByHHMM -1 resolves to the session end minus 5 minutes, source rth (" + n + " clocks, " + bad + " bad)");
		Check(ExitSession.ChooseFlatBy(-1, true, "", -1).Hhmm == 1555 && ExitSession.ChooseFlatBy(-1, true, "", -1).Source == "fallback", "SR-8 no regular session: 15:55 exchange time, source fallback (logged as an Error by the host)");
		Check(ExitSession.ChooseFlatBy(1130, true, "rth", 1500).Hhmm == 1130 && ExitSession.ChooseFlatBy(1130, true, "rth", 1500).Source == "explicit", "SR-8 an explicit exchange clock is kept as given");
		// an explicit catalogue ET clock on a Central exchange: the zone conversion equals the removed 60-minute lag on every clock,
		// except the DST-change Sunday hours where a constant lag was wrong (ET 03:00-03:59 in March, the ambiguous 01:00-01:59 in November)
		TimeZoneInfo et = Tz("Eastern Standard Time", "America/New_York"), ct = Tz("Central Standard Time", "America/Chicago");
		int diff = 0, dstHours = 0, total = 0;
		foreach (DateTime d in new[] { new DateTime(2024, 1, 15), new DateTime(2024, 6, 3), new DateTime(2023, 3, 12), new DateTime(2023, 11, 5), new DateTime(2024, 3, 10), new DateTime(2024, 11, 3), new DateTime(2025, 3, 9), new DateTime(2025, 11, 2) })
			for (int h = 0; h < 24; h++)
				for (int m = 0; m < 60; m++)
				{
					int hhmm = h * 100 + m; total++;
					if (ExitSession.ExchangeHhmm(d, hhmm, et, ct) == OldShift(hhmm, -60)) continue;
					bool dst = d.DayOfWeek == DayOfWeek.Sunday && ((d.Month == 3 && hhmm >= 300 && hhmm <= 359) || (d.Month == 11 && hhmm >= 100 && hhmm <= 159));
					if (dst) dstHours++; else diff++;
				}
		Check(diff == 0 && dstHours > 0, "SR-8 explicit ET clock on a Central exchange equals the removed 60-minute lag except on the DST-change Sunday hours (" + total + " checks, " + diff + " other diffs, " + dstHours + " in the DST hours)");
		Check(ExitSession.ExchangeHhmm(new DateTime(2024, 6, 3), 1130, et, et) == 1130 && ExitSession.ExchangeHhmm(new DateTime(2024, 1, 15), 1555, et, et) == 1555, "SR-8 an Eastern exchange (stocks, ETFs) keeps the ET clock");
	}
}
