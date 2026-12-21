using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using PowerLanguage.Function;

// M-DVP speed optimization benchmark (DVP_BENCH=1) and bit-exact replay parity harness.
static partial class Program
{
	static void SpeedBench()
	{
		const int n1 = 210000;
		const int runs = 3;
		bool[] hd;
		RingBar[] s1 = Series(n1, 2016, Rolls(n1, 5980), null, out hd);

		Console.WriteLine("DVP_BENCH: Data1 " + n1 + " bars, 1 stream, default DvpConfig (winLen=240, refitEvery=1, projBars=60, SelfCalibrate), median of " + runs + " runs");

		// Warm up JIT (let Tiered PGO settle before timing)
		RunWorkload(s1, 0, n1);
		RunWorkload(s1, 1, 5000);
		RunWorkload(s1, 2, 5000);
		RunWorkload(s1, 3, 5000);
		System.Threading.Thread.Sleep(50);

		string[] names = new[]
		{
			"1. No queries, journal off (calibration only)",
			"2. Rail read every bar, journal off (strategy-like)",
			"3. Rail read + Entry k=0..7 every bar",
			"4. History.ZClose k=0..7 every bar"
		};

		for (int w = 0; w < 4; w++)
		{
			var ms = new long[runs];
			long fits = 0, calFits = 0;
			double sink = 0;
			for (int r = 0; r < runs; r++)
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
				var sw = Stopwatch.StartNew();
				long f, cf;
				double sk = RunWorkload(s1, w, n1, out f, out cf);
				sw.Stop();
				ms[r] = sw.ElapsedMilliseconds;
				fits = f; calFits = cf; sink += sk;
			}
			Array.Sort(ms);
			long med = ms[runs / 2];
			Console.WriteLine(string.Format("{0}: median {1} ms (runs: {2}, {3}, {4} ms) | fits={5}, calFits={6} | sink={7:G6}",
				names[w], med, ms[0], ms[1], ms[2], fits, calFits, sink));
		}

		// Per-window micro-breakdown (n=240, 2000 iterations)
		MicroBreakdown();

		// Allocation check on stream refit path
		long allocBytes = MeasureStreamRefitAllocs(s1);
		Console.WriteLine("Stream refit allocs (1000 bars after warmup, rail + Entry + ZClose): " + allocBytes + " bytes");
	}

	static double RunWorkload(RingBar[] s1, int mode, int count)
	{
		long f, cf;
		return RunWorkload(s1, mode, count, out f, out cf);
	}

	static double RunWorkload(RingBar[] s1, int mode, int count, out long fits, out long calFits)
	{
		var c = new DvpConfig { enabled = true, journalFits = false, journalRails = false, splitFlow = false, streams = new[] { 1 } };
		var e = new _DvpEngine(c, "bench", "ES", 0.25, true, true, null, x => { });
		var r1 = new _BarRing(DvpStream.RingNeed(c));
		DvpStream st = e.Stream(1);
		double acc = 0;
		for (int i = 0; i < count; i++)
		{
			r1.Add(s1[i]);
			e.OnBar(1, r1, false);
			if (mode == 1)
			{
				DvpSnapshot snap = e.Snapshot(1, r1, 1);
				if (snap != null && snap.valid)
				{
					DvpRails rl = e.RailsOf(1, r1, 1);
					if (rl != null && rl.Count > 0) acc += rl.Items[0].price;
				}
			}
			else if (mode == 2)
			{
				DvpSnapshot snap = e.Snapshot(1, r1, 1);
				if (snap != null && snap.valid)
				{
					DvpRails rl = e.RailsOf(1, r1, 1);
					if (rl != null && rl.Count > 0) acc += rl.Items[0].price;
				}
				for (int k = 0; k < DvpRailHistory.Depth; k++)
				{
					int slot = st.History.Entry(r1, k);
					if (slot >= 0) acc += slot;
				}
			}
			else if (mode == 3)
			{
				for (int k = 0; k < DvpRailHistory.Depth; k++)
				{
					double z = st.History.ZClose(r1, k);
					if (!double.IsNaN(z)) acc += z;
				}
			}
		}
		fits = st.FitsComputed;
		calFits = st.CalibFits;
		return acc;
	}

	static void MicroBreakdown()
	{
		const int n = 240;
		const int iters = 5000;
		double[] y, hi, lo, v, up, dn;
		Window(n, 2, new[] { 0.0, 10, 4, -3 }, out y, out hi, out lo, out v, out up, out dn);
		var f = new DvpFit(n);
		var man = new DvpManifold(64, false);
		var rails = new DvpRails(3);
		var sl = new[] { 1.0, 2, 3 };
		double sink = 0;

		// Warmup
		for (int i = 0; i < 200; i++)
		{
			f.Fit(y, v, n, 3, false); f.Choose(3, false);
			man.Build(f, hi, lo, v, null, null, 3, 0.25, 0.70, 0.12, 3);
			double dw, sk; f.ResidualStats(3, out dw, out sk);
			rails.Build(f, man, sl);
			sink += man.PocZ + dw + sk + rails.YhatT;
		}

		var sw = Stopwatch.StartNew();
		for (int i = 0; i < iters; i++) { f.Fit(y, v, n, 3, false); f.Choose(3, false); sink += f.SigmaD; }
		sw.Stop();
		double fitUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		sw.Restart();
		for (int i = 0; i < iters; i++) { man.Build(f, hi, lo, v, null, null, 3, 0.25, 0.70, 0.12, 3); sink += man.PocZ; }
		sw.Stop();
		double manUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		sw.Restart();
		for (int i = 0; i < iters; i++) { double dw, sk; f.ResidualStats(3, out dw, out sk); sink += dw + sk; }
		sw.Stop();
		double resUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		sw.Restart();
		for (int i = 0; i < iters; i++) { sink += f.CovIn(3, 2); }
		sw.Stop();
		double covUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		sw.Restart();
		for (int i = 0; i < iters; i++) { rails.Build(f, man, sl); sink += rails.YhatT; }
		sw.Stop();
		double railUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		// Sub-breakdown of DvpManifold.Build. The deposit loop is timed through the public Deposit, which Build no longer calls
		// (Build uses the private DepositFast / inlined deposit), so it is labelled publicDeposit and is not the hot path; the
		// hot-path deposit cost is Manifold minus VA, Entropy and Nodes.
		double[] rows64 = new double[64];
		double sig = f.SigmaD, wz = 6.0 / 64;
		double[] yh = null;   // filled below via the public Yhat
		sw.Restart();
		for (int it = 0; it < iters; it++)
		{
			Array.Clear(rows64, 0, 64);
			double tail = 0;
			for (int i = 0; i < n; i++)
			{
				double c = f.Yhat(f.U(i), 3), loZ = (lo[i] - c) / sig, hiZ = (hi[i] - c) / sig;
				tail += DvpManifold.Deposit(rows64, 64, 3.0, wz, loZ, hiZ, v[i]);
			}
			sink += tail;
		}
		sw.Stop();
		double depUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		int vlo, vhi, poc;
		sw.Restart();
		for (int it = 0; it < iters; it++) { _ProfileMath.ValueAreaExpansion(rows64, 0.70, out vlo, out vhi, out poc); sink += poc; }
		sw.Stop();
		double vaUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		sw.Restart();
		for (int it = 0; it < iters; it++) { sink += _ProfileStats.Entropy(rows64, EEntropyRows.TradedRows, 0).Hnorm; }
		sw.Stop();
		double entUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		_ProfileMath.ValueAreaExpansion(rows64, 0.70, out vlo, out vhi, out poc);
		sw.Restart();
		for (int it = 0; it < iters; it++) { man.SelectNodes(rows64, poc, 0.12, 3, 3.0); sink += man.HvnCount; }
		sw.Stop();
		double nodUs = sw.Elapsed.TotalMilliseconds * 1000.0 / iters;

		Console.WriteLine(string.Format("Micro (n=240, d=3, R=64): Fit={0:F2} us | Manifold={1:F2} us (publicDeposit={2:F2}, VA={3:F2}, Ent={4:F2}, Nodes={5:F2}) | ResidualStats={6:F2} us | CovIn={7:F2} us | Rails={8:F2} us | sink={9:G5}",
			fitUs, manUs, depUs, vaUs, entUs, nodUs, resUs, covUs, railUs, sink));
	}

	static long MeasureStreamRefitAllocs(RingBar[] s1)
	{
		var c = new DvpConfig { enabled = true, journalFits = false, journalRails = false, splitFlow = false, streams = new[] { 1 } };
		var e = new _DvpEngine(c, "alloc", "ES", 0.25, true, true, null, x => { });
		var r1 = new _BarRing(DvpStream.RingNeed(c));
		DvpStream st = e.Stream(1);
		double acc = 0;
		for (int i = 0; i < 600; i++)
		{
			r1.Add(s1[i]); e.OnBar(1, r1, false);
			DvpSnapshot snap = e.Snapshot(1, r1, 1);
			if (snap != null && snap.valid) { DvpRails rl = e.RailsOf(1, r1, 1); if (rl != null && rl.Count > 0) acc += rl.Items[0].price; }
			for (int k = 0; k < DvpRailHistory.Depth; k++) acc += st.History.ZClose(r1, k);
		}
		long b0 = GC.GetAllocatedBytesForCurrentThread();
		for (int i = 600; i < 1600; i++)
		{
			r1.Add(s1[i]); e.OnBar(1, r1, false);
			DvpSnapshot snap = e.Snapshot(1, r1, 1);
			if (snap != null && snap.valid) { DvpRails rl = e.RailsOf(1, r1, 1); if (rl != null && rl.Count > 0) acc += rl.Items[0].price; }
			for (int k = 0; k < DvpRailHistory.Depth; k++) acc += st.History.ZClose(r1, k);
		}
		long b1 = GC.GetAllocatedBytesForCurrentThread();
		if (double.IsNaN(acc)) Console.Write("");
		return b1 - b0;
	}

	// ---- Bit-exact Replay Parity Oracle (capture on main, compare after optimization) ----

	static void WriteDoubleBits(BinaryWriter bw, double v) { bw.Write(BitConverter.DoubleToInt64Bits(v)); }

	static void DumpSnapshot(BinaryWriter bw, DvpSnapshot s, DvpRails rl, DvpConfluence cf)
	{
		if (s == null) { bw.Write((byte)0); return; }
		bw.Write((byte)1);
		bw.Write(s.ds); bw.Write(s.endBar); bw.Write(s.anchorBar); bw.Write(s.tPrev.Ticks); bw.Write(s.t0.Ticks);
		bw.Write(s.valid); bw.Write(s.crossesRoll); bw.Write(s.rollTruncated); bw.Write(s.refitBar); bw.Write(s.sinceRefit);
		bw.Write(s.diagnosticOnly); bw.Write(s.lowR2); bw.Write(s.calibrating); bw.Write(s.warming); bw.Write(s.degChanged);
		bw.Write(s.n); bw.Write(s.deg); bw.Write(s.dCap); bw.Write(s.manValid); bw.Write(s.manRowsEff);
		WriteDoubleBits(bw, s.sigma); WriteDoubleBits(bw, s.atr); WriteDoubleBits(bw, s.sigmaAtr);
		WriteDoubleBits(bw, s.r2); WriteDoubleBits(bw, s.dw); WriteDoubleBits(bw, s.skew);
		WriteDoubleBits(bw, s.rthShare); WriteDoubleBits(bw, s.yhatEnd); WriteDoubleBits(bw, s.slopeEnd);
		WriteDoubleBits(bw, s.slope1); WriteDoubleBits(bw, s.slope1SigmaPerBar); WriteDoubleBits(bw, s.endpointDrift);
		WriteDoubleBits(bw, s.uT); WriteDoubleBits(bw, s.yhatT); WriteDoubleBits(bw, s.pocZ);
		WriteDoubleBits(bw, s.vaLoZ); WriteDoubleBits(bw, s.vaHiZ); WriteDoubleBits(bw, s.entropy);
		WriteDoubleBits(bw, s.concentration); WriteDoubleBits(bw, s.concentrationOcc);
		WriteDoubleBits(bw, s.tailVol); WriteDoubleBits(bw, s.inSampleCov2);
		if (rl == null) { bw.Write(-1); }
		else
		{
			bw.Write(rl.Count); bw.Write(rl.Deg);
			WriteDoubleBits(bw, rl.YhatT); WriteDoubleBits(bw, rl.Sigma);
			for (int i = 0; i < rl.Count; i++)
			{
				bw.Write((int)rl.Items[i].kind);
				WriteDoubleBits(bw, rl.Items[i].z);
				WriteDoubleBits(bw, rl.Items[i].price);
			}
		}
		if (cf == null) { bw.Write(-1); }
		else
		{
			bw.Write(cf.ClusterCount);
			for (int i = 0; i < cf.ClusterCount; i++)
			{
				bw.Write(cf.ClusterFamilies[i]);
				bw.Write(cf.ClusterSize[i]);
				WriteDoubleBits(bw, cf.ClusterPrice[i]);
				WriteDoubleBits(bw, cf.ClusterScore077[i]);
			}
		}
	}

	static byte[] RunParityScenario(string name, RingBar[] bars, bool[] hd, DvpConfig cfg, int queryPattern, out List<string> journalLines)
	{
		var jLines = new List<string>();
		journalLines = jLines;
		Action<string> sink = cfg.journalFits || cfg.journalRails ? (Action<string>)(m => jLines.Add(m)) : null;
		var e = new _DvpEngine(cfg, "par", "ES", 0.25, true, true, sink, m => jLines.Add("WARN:" + m));
		var ring = new _BarRing(DvpStream.RingNeed(cfg));
		DvpStream st = e.Stream(1);
		using (var ms = new MemoryStream())
		using (var bw = new BinaryWriter(ms, Encoding.UTF8))
		{
			for (int i = 0; i < bars.Length; i++)
			{
				ring.Add(bars[i]);
				e.OnBar(1, ring, hd[i]);
				if (queryPattern == 1 || queryPattern == 2)
				{
					DvpSnapshot snap = e.Snapshot(1, ring, 1);
					DvpRails rl = snap != null && snap.valid ? e.RailsOf(1, ring, 1) : null;
					DvpConfluence cf = rl != null && ring.Count > 1 ? e.ConfluenceOf(1, snap, rl, null, ring[1].c) : null;
					DumpSnapshot(bw, snap, rl, cf);
					if (cfg.journalRails && st.RailJournal != null)
						st.RailJournal.Step(st, ring, snap, rl, cf, snap != null && snap.rollTruncated, st.SessionHalfDay, sink, e.RunId);
				}
				if (queryPattern == 2)
				{
					int len = st.History.Load(ring, ELevelKind.DvpPoc, 0);
					bw.Write(len);
					for (int k = 0; k < DvpRailHistory.Depth; k++)
					{
						WriteDoubleBits(bw, st.History.C[k]);
						WriteDoubleBits(bw, st.History.P[k]);
						WriteDoubleBits(bw, st.History.A[k]);
						bw.Write(st.History.D[k]);
						bw.Write(st.History.G[k]);
					}
					bw.Write(DvpAccept.Triggered(st.History.C, st.History.P, st.History.A, st.History.G, len, 0, +1));
					bw.Write(DvpAccept.RunBeyond(st.History.C, st.History.P, st.History.A, len, +1, 0.0));
					bw.Write(DvpAccept.Accepted(st.History.C, st.History.P, st.History.A, st.History.G, len, +1, 2, true, 0.10));
					bw.Write(DvpAccept.BackInside(st.History.C, st.History.P, st.History.A, st.History.G, len, +1));
				}
				if (queryPattern == 3)
				{
					for (int k = 0; k < DvpRailHistory.Depth; k++)
						WriteDoubleBits(bw, st.History.ZClose(ring, k));
				}
				if (queryPattern == 0)
				{
					// No queries, record degree & warming state every bar
					bw.Write(st.DegreeAt(i));
					bw.Write(st.WarmingAt(i));
				}
			}
			e.Finish();
			bw.Write(st.Eligible); bw.Write(st.Skipped); bw.Write(st.Truncated);
			bw.Write(st.CalibFits); bw.Write(st.FallbackCount);
			WriteDoubleBits(bw, st.MeanCovIn); WriteDoubleBits(bw, st.MeanCovFwd); WriteDoubleBits(bw, st.MeanCovFwdFlat);
			bw.Flush();
			return ms.ToArray();
		}
	}

	static void CaptureOrCheckRef(string dir, bool capture)
	{
		if (capture) Directory.CreateDirectory(dir);
		bool[] hd;
		RingBar[] bars = Series(6000, 2026, new[] { 1500, 4200 }, new[] { 10, 35 }, out hd);

		var scenarios = new[]
		{
			new { Name = "s0_noquery_selfcal", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 1, journalFits = false, journalRails = false, splitFlow = false, streams = new[] { 1 } }, Pat = 0 },
			new { Name = "s1_rail_selfcal_r1", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 1, journalFits = true, journalRails = true, splitFlow = false, streams = new[] { 1 } }, Pat = 1 },
			new { Name = "s2_rail_entry_r1_split_wvol", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 1, journalFits = true, journalRails = true, splitFlow = true, weightVol = true, streams = new[] { 1 } }, Pat = 2 },
			new { Name = "s3_zclose_selfcal_r1", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 1, journalFits = false, journalRails = false, splitFlow = false, streams = new[] { 1 } }, Pat = 3 },
			new { Name = "s4_rail_entry_r4", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 4, journalFits = true, journalRails = true, splitFlow = false, streams = new[] { 1 } }, Pat = 2 },
			new { Name = "s5_zclose_r4", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 4, journalFits = false, journalRails = false, splitFlow = false, streams = new[] { 1 } }, Pat = 3 },
			new { Name = "s6_calibrate_journal", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.Calibrate, refitEvery = 1, journalFits = true, journalRails = false, splitFlow = false, streams = new[] { 1 } }, Pat = 1 },
			new { Name = "s7_fixed1_close", Cfg = new DvpConfig { enabled = true, degMode = EDvpDegMode.Fixed1, src = EDvpSrc.Close, refitEvery = 2, journalFits = true, journalRails = false, splitFlow = false, streams = new[] { 1 } }, Pat = 2 }
		};

		// Zero-volume short-window scenarios (winLen 12, refitEvery 7): SSE fallbacks / recurrence breakdowns occur, and with
		// refitEvery 7 the drift's previous window is often served from the anchor cache, so DVP RUN fallbacks(...) is checked.
		bool[] hdZ;
		RingBar[] barsZ = Series(6000, 2026, new[] { 1500, 4200 }, new[] { 10, 35 }, out hdZ);
		// mostly zero volume, 1-3 positive-volume bars per ~12: weighted fits hit the N_k <= 0 breakdown / SSE fallback
		var zr = new Random(77);
		for (int i = 0; i < barsZ.Length; i++) { barsZ[i].v = 0; barsZ[i].up = 0; barsZ[i].down = 0; }
		for (int i = 0; i < barsZ.Length; i++) if (zr.NextDouble() < 0.18) { barsZ[i].v = 50 + zr.Next(400); barsZ[i].up = barsZ[i].v / 2; barsZ[i].down = barsZ[i].v / 2; }
		var zcfg = new[]
		{
			new { Name = "s8_zerovol_w12_r7_journal_rails", Cfg = new DvpConfig { enabled = true, winLen = 12, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 7, journalFits = true, journalRails = true, splitFlow = false, weightVol = true, streams = new[] { 1 } }, Pat = 1 },
			new { Name = "s9_zerovol_w12_r7_zclose", Cfg = new DvpConfig { enabled = true, winLen = 12, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 7, journalFits = true, journalRails = false, splitFlow = false, weightVol = true, streams = new[] { 1 } }, Pat = 3 },
			new { Name = "s10_zerovol_w12_r7_entry_wvol", Cfg = new DvpConfig { enabled = true, winLen = 12, degMode = EDvpDegMode.Fixed1, refitEvery = 7, journalFits = true, journalRails = false, splitFlow = false, weightVol = true, streams = new[] { 1 } }, Pat = 2 }
		};

		int failures = 0;
		for (int i = 0; i < scenarios.Length; i++)
		{
			var sc = scenarios[i];
			List<string> jLines;
			byte[] bin = RunParityScenario(sc.Name, bars, hd, sc.Cfg, sc.Pat, out jLines);
			byte[] jBytes = Encoding.UTF8.GetBytes(string.Join("\n", jLines));
			string binPath = Path.Combine(dir, sc.Name + ".bin");
			string jPath = Path.Combine(dir, sc.Name + ".journal");
			if (capture)
			{
				File.WriteAllBytes(binPath, bin);
				File.WriteAllBytes(jPath, jBytes);
				Console.WriteLine("CAPTURED " + sc.Name + ": bin=" + bin.Length + " B, journal=" + jLines.Count + " lines (" + jBytes.Length + " B)");
			}
			else
			{
				byte[] refBin = File.ReadAllBytes(binPath);
				byte[] refJ = File.ReadAllBytes(jPath);
				bool binOk = BytesEqual(refBin, bin);
				bool jOk = BytesEqual(refJ, jBytes);
				Console.WriteLine((binOk && jOk ? "PASS " : "FAIL ") + sc.Name + ": bin=" + (binOk ? "BIT-IDENTICAL" : "DIFF(" + FirstDiff(refBin, bin) + ")")
					+ ", journal=" + (jOk ? "BYTE-IDENTICAL(" + jLines.Count + " lines)" : "DIFF(" + FirstDiff(refJ, jBytes) + ")"));
				if (!binOk || !jOk) failures++;
			}
		}
		for (int i = 0; i < zcfg.Length; i++)
		{
			var sc = zcfg[i];
			List<string> jLines;
			byte[] bin = RunParityScenario(sc.Name, barsZ, hdZ, sc.Cfg, sc.Pat, out jLines);
			byte[] jBytes = Encoding.UTF8.GetBytes(string.Join("\n", jLines));
			string run = "";
			foreach (string l in jLines) if (l.StartsWith("DVP RUN", StringComparison.Ordinal)) run = l;
			int fb = run.IndexOf("fallbacks(", StringComparison.Ordinal);
			string fbTxt = fb >= 0 ? run.Substring(fb, run.IndexOf(')', fb) - fb + 1) : "fallbacks(?)";
			string binPath = Path.Combine(dir, sc.Name + ".bin");
			string jPath = Path.Combine(dir, sc.Name + ".journal");
			if (capture)
			{
				File.WriteAllBytes(binPath, bin);
				File.WriteAllBytes(jPath, jBytes);
				Console.WriteLine("CAPTURED " + sc.Name + ": bin=" + bin.Length + " B, journal=" + jLines.Count + " lines, " + fbTxt);
			}
			else
			{
				byte[] refBin = File.ReadAllBytes(binPath);
				byte[] refJ = File.ReadAllBytes(jPath);
				bool binOk = BytesEqual(refBin, bin);
				bool jOk = BytesEqual(refJ, jBytes);
				Console.WriteLine((binOk && jOk ? "PASS " : "FAIL ") + sc.Name + ": bin=" + (binOk ? "BIT-IDENTICAL" : "DIFF(" + FirstDiff(refBin, bin) + ")")
					+ ", journal=" + (jOk ? "BYTE-IDENTICAL(" + jLines.Count + " lines)" : "DIFF(" + FirstDiff(refJ, jBytes) + ")") + ", " + fbTxt);
				if (!binOk || !jOk) failures++;
			}
		}
		if (!capture && failures > 0) throw new Exception("Parity check failed on " + failures + " scenarios");
	}

	static bool BytesEqual(byte[] a, byte[] b)
	{
		if (a.Length != b.Length) return false;
		for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
		return true;
	}

	static string FirstDiff(byte[] a, byte[] b)
	{
		int n = Math.Min(a.Length, b.Length);
		for (int i = 0; i < n; i++) if (a[i] != b[i]) return "byte " + i + " (ref=" + a[i] + " cur=" + b[i] + ", len " + a.Length + " vs " + b.Length + ")";
		return "len " + a.Length + " vs " + b.Length;
	}

	// Fast in-suite replay parity test (runs by default in tests/Dvp): verifies cross-pattern path independence
	// (rail-every-bar vs rail+Entry vs ZClose vs journal-on), zero bit-level drift, and 0 bytes allocated per refit.
	static void SpeedParityTests()
	{
		bool[] hd;
		RingBar[] bars = Series(1700, 2026, new[] { 600 }, new[] { 5 }, out hd);

		// 1. ZClose-only vs Snapshot+Rails+ZClose must produce bit-identical ZClose values on every bar and k=0..7
		//    and ZClose-only must not double-fit when anchor cache is active (FitsComputed close to rail path).
		var c1 = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 1, journalFits = false, journalRails = false, streams = new[] { 1 } };
		var c2 = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 1, journalFits = false, journalRails = false, streams = new[] { 1 } };
		var e1 = new _DvpEngine(c1, "p1", "ES", 0.25, true, true, null, x => { });
		var e2 = new _DvpEngine(c2, "p2", "ES", 0.25, true, true, null, x => { });
		var r1 = new _BarRing(DvpStream.RingNeed(c1));
		var r2 = new _BarRing(DvpStream.RingNeed(c2));
		DvpStream st1 = e1.Stream(1), st2 = e2.Stream(1);
		bool zBitExact = true;
		for (int i = 0; i < bars.Length; i++)
		{
			r1.Add(bars[i]); e1.OnBar(1, r1, hd[i]);
			r2.Add(bars[i]); e2.OnBar(1, r2, hd[i]);
			// e1 queries Snapshot + Rails + ZClose
			DvpSnapshot snap = e1.Snapshot(1, r1, 1);
			if (snap != null && snap.valid) e1.RailsOf(1, r1, 1);
			for (int k = 0; k < DvpRailHistory.Depth; k++)
			{
				double z1 = st1.History.ZClose(r1, k);
				double z2 = st2.History.ZClose(r2, k);
				if (BitConverter.DoubleToInt64Bits(z1) != BitConverter.DoubleToInt64Bits(z2)) { zBitExact = false; break; }
			}
			if (!zBitExact) break;
		}
		Check(zBitExact, "SpeedParity: ZClose-only bit-identical to Snapshot+Rails+ZClose across all bars and k=0..7");
		Check(st2.FitsComputed <= st1.FitsComputed + 2, "SpeedParity: ZClose-only fits (" + st2.FitsComputed + ") match rail path (" + st1.FitsComputed + ") via drift anchor cache");

		// 2. refitEvery=4: endpointDrift bit-identical whether queried every bar or only on refit bars
		var c3 = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 4, journalFits = false, journalRails = false, streams = new[] { 1 } };
		var c4 = new DvpConfig { enabled = true, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 4, journalFits = false, journalRails = false, streams = new[] { 1 } };
		var e3 = new _DvpEngine(c3, "p3", "ES", 0.25, true, true, null, x => { });
		var e4 = new _DvpEngine(c4, "p4", "ES", 0.25, true, true, null, x => { });
		var r3 = new _BarRing(DvpStream.RingNeed(c3));
		var r4 = new _BarRing(DvpStream.RingNeed(c4));
		bool driftBitExact = true;
		for (int i = 0; i < bars.Length; i++)
		{
			r3.Add(bars[i]); e3.OnBar(1, r3, hd[i]);
			r4.Add(bars[i]); e4.OnBar(1, r4, hd[i]);
			DvpSnapshot s3 = e3.Snapshot(1, r3, 1);
			if (s3 != null && s3.refitBar)
			{
				DvpSnapshot s4 = e4.Snapshot(1, r4, 1);
				if (s4 == null || BitConverter.DoubleToInt64Bits(s3.endpointDrift) != BitConverter.DoubleToInt64Bits(s4.endpointDrift)
					|| BitConverter.DoubleToInt64Bits(s3.pocZ) != BitConverter.DoubleToInt64Bits(s4.pocZ)
					|| BitConverter.DoubleToInt64Bits(s3.dw) != BitConverter.DoubleToInt64Bits(s4.dw)
					|| BitConverter.DoubleToInt64Bits(s3.skew) != BitConverter.DoubleToInt64Bits(s4.skew)
					|| BitConverter.DoubleToInt64Bits(s3.inSampleCov2) != BitConverter.DoubleToInt64Bits(s4.inSampleCov2))
				{
					driftBitExact = false; break;
				}
			}
		}
		Check(driftBitExact, "SpeedParity: refitEvery=4 endpointDrift/pocZ/dw/skew/inSampleCov2 bit-identical across query cadences");

		// 3. zero-volume short windows (winLen 12, refitEvery 7, weightVol): sparse volume triggers SSE fallbacks / breakdowns.
		//    FallbackCount (DVP RUN fallbacks) and endpointDrift must not depend on whether the drift's previous window was served
		//    from the anchor cache: journal on every refit (previous window cached in the other query slot) vs journal off with
		//    ZClose-only queries (previous window served from the anchor cache).
		{
			bool[] hdZ;
			RingBar[] bz = Series(1700, 2026, new[] { 800 }, null, out hdZ);
			var zr = new Random(77);
			for (int i = 0; i < bz.Length; i++) { bz[i].v = zr.NextDouble() < 0.18 ? 50 + zr.Next(400) : 0; bz[i].up = bz[i].v / 2; bz[i].down = bz[i].v / 2; }
			var cz1 = new DvpConfig { enabled = true, winLen = 12, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 7, journalFits = true, journalRails = false, weightVol = true, streams = new[] { 1 } };
			var cz2 = new DvpConfig { enabled = true, winLen = 12, degMode = EDvpDegMode.SelfCalibrate, refitEvery = 7, journalFits = false, journalRails = false, weightVol = true, streams = new[] { 1 } };
			var jz1 = new List<string>();
			var ez1 = new _DvpEngine(cz1, "z1", "ES", 0.25, true, true, m => jz1.Add(m), x => { });
			var ez2 = new _DvpEngine(cz2, "z2", "ES", 0.25, true, true, null, x => { });
			var rz1 = new _BarRing(DvpStream.RingNeed(cz1)); var rz2 = new _BarRing(DvpStream.RingNeed(cz2));
			DvpStream sz2 = ez2.Stream(1);
			bool zDrift = true; int zCmp = 0;
			for (int i = 0; i < bz.Length; i++)
			{
				rz1.Add(bz[i]); ez1.OnBar(1, rz1, hdZ[i]);
				rz2.Add(bz[i]); ez2.OnBar(1, rz2, hdZ[i]);
				for (int k = 0; k < DvpRailHistory.Depth; k++) sz2.History.ZClose(rz2, k);
				DvpSnapshot a1 = ez1.Snapshot(1, rz1, 1), a2 = ez2.Snapshot(1, rz2, 1);
				if (a1 != null && a2 != null && a1.refitBar)
				{
					zCmp++;
					if (BitConverter.DoubleToInt64Bits(a1.endpointDrift) != BitConverter.DoubleToInt64Bits(a2.endpointDrift)) zDrift = false;
				}
			}
			ez1.Finish();
			int fb1 = ez1.Stream(1).FallbackCount, fb2 = sz2.FallbackCount;
			Check(fb1 > 0 && fb1 == fb2, "SpeedParity: zero-volume winLen 12 refitEvery 7 FallbackCount equal with journal-cached and drift-cache previous windows (" + fb1 + " vs " + fb2 + ")");
			Check(zDrift && zCmp > 100, "SpeedParity: zero-volume winLen 12 refitEvery 7 endpointDrift bit-identical across cache paths (" + zCmp + " refit bars)");
		}

		// 4. Public Deposit keeps origin/main's NaN handling (Math.Floor / Math.Min / Math.Max semantics)
		{
			var rows = new double[8];
			double t1 = DvpManifold.Deposit(rows, 8, 3, 0.75, double.NaN, 1.0, 10);
			double t2 = DvpManifold.Deposit(rows, 8, 3, 0.75, -1.0, double.NaN, 10);
			double t3 = DvpManifold.Deposit(rows, 8, 3, 0.75, double.NaN, double.NaN, 10);
			double sum = 0; for (int i = 0; i < rows.Length; i++) sum += rows[i];
			Check(!double.IsNaN(t1) && !double.IsNaN(t2) && !double.IsNaN(t3) && !double.IsNaN(sum), "SpeedParity: public Deposit returns finite results on NaN bounds (t " + t1 + ", " + t2 + ", " + t3 + ", rows sum " + sum + ")");
		}

		// 5. Stream refit path 0 bytes allocated (DV-13.2)
		long alloc = MeasureStreamRefitAllocs(bars);
		Check(alloc == 0, "SpeedParity: 0 bytes allocated over 1000 stream refits (rail + ZClose) (" + alloc + " bytes)");
	}
}
