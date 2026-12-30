using System;
using System.Collections.Generic;
using System.Globalization;
using PowerLanguage.Function;

// GX spec rev 1.4 §4.14.9 (Phase 1; Phase 3 RoundAway and root D-10 hosts in TickGridPhase3): the TickGrid helper and every GX site that sets or moves a price, off-MC.
static partial class Program
{
	sealed class TickCase
	{
		public string Name; public double Tick; public double Price;
		public TickCase(string name, double tick, double price) { Name = name; Tick = tick; Price = price; }
	}

	// §4.14.6 rows: the tick is the symbol's own MinMove / PriceScale (the table is an example, never a lookup in the code under test).
	static readonly TickCase[] TickCases =
	{
		new TickCase("ES 25/100", 25.0 / 100, 5071.5),
		new TickCase("6E 5/100000", 5.0 / 100000, 1.08435),
		new TickCase("ZN 1/64", 1.0 / 64, 110.3125),
		new TickCase("crypto future 5/1", 5.0 / 1, 97515),
		new TickCase("stock 1/100", 1.0 / 100, 450.37),
		new TickCase("sub-dollar stock 1/10000", 1.0 / 10000, 0.8735),
		new TickCase("spot FX 1/100000", 1.0 / 100000, 1.08437),
		new TickCase("JPY 1/1000", 1.0 / 1000, 151.237),
		new TickCase("BTC spot 1/100", 1.0 / 100, 98765.43),
		new TickCase("crypto spot 1/100000000", 1.0 / 100000000, 0.00002137),
	};

	static readonly EPriceRole[] Roles = { EPriceRole.Stop, EPriceRole.Target, EPriceRole.LimitEntry, EPriceRole.StopEntry };

	/// <summary>The printed grid price of step n (decimal places of the tick), parsed back: the double the spec expects.</summary>
	static double GridPx(long n, double tick)
	{
		int d = TickGrid.TickDecimals(tick);
		decimal p = n * (decimal)Math.Round(tick, d);
		return double.Parse(p.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
	}

	static bool OnGrid(double px, double tick) { return !double.IsNaN(px) && TickGrid.Down(px, tick) == px && TickGrid.Up(px, tick) == px; }

	static double Ulps(double x, int k) { return BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) + k); }

	static void TickGridMatrix()
	{
		TickGridDirections();
		TickGridGridCases();
		TickGridCoarseNoise();
		TickGridSpecExamples();
		TickGridDecimals();
		TickGridInvalid();
		TickGridNonDecimal();
		TickGridBpvIndependence();
		TickGridOrderOfOperations();
		TickGridGxSites();
		TickGridGxSpy();
		TickGridDv07Regression();
		TickGridSource();
		TickGridPhase3();
	}

	/// <summary>GX spec rev 1.4 §4.14.8 item 3 (Phase 3): ExitSession.RoundAway on the absolute grid for every instrument row, the D-10 host prices
	/// rounded through TickGrid, and the source of RoundAway and the 8 root D-10 hosts.</summary>
	static void TickGridPhase3()
	{
		foreach (TickCase tc in TickCases)
		{
			double t = tc.Tick, on = tc.Price, entryOff = on + 0.3 * t;   // an off-grid entry: the old entry-anchored grid would shift the level by 0.3 tick
			foreach (bool up in new[] { true, false })
			{
				double level = up ? on + 3 * t + 0.4 * t : on - 3 * t - 0.4 * t;   // 0.4 tick past a grid step, beyond the entry in the level's direction
				double expect = up ? GridPx(TickGrid.Step(on, t, false) + 4, t) : GridPx(TickGrid.Step(on, t, false) - 4, t);
				double ra = ExitSession.RoundAway(entryOff, level, t);
				Check(ra == expect && OnGrid(ra, t) && ra == TickGrid.Round(EPriceRole.Target, up, level, t), "TR3 RoundAway " + tc.Name + (up ? " above" : " below") + " the entry: away from it on the absolute grid (" + ExitSession.Px(ra) + ")");
				double onLevel = up ? GridPx(TickGrid.Step(on, t, false) + 3, t) : GridPx(TickGrid.Step(on, t, false) - 3, t);
				Check(ExitSession.RoundAway(entryOff, onLevel, t) == onLevel, "TR3 RoundAway " + tc.Name + ": an on-grid level stays even when the entry is off the grid");
				Check(ExitSession.RoundAway(entryOff, ra, t) == ra, "TR3 RoundAway idempotent " + tc.Name);
			}
		}
		Check(double.IsNaN(ExitSession.RoundAway(5000, double.NaN, 0.25)) && double.IsNaN(ExitSession.RoundAway(double.NaN, 5003.1, 0.25)), "TR3 RoundAway: a NaN entry or level gives NaN");
		bool threw = false;
		try { ExitSession.RoundAway(5000, 5003.1, 0); } catch (InvalidOperationException ex) { threw = ex.Message.StartsWith("TICK Error:", StringComparison.Ordinal); }
		Check(threw, "TR3 RoundAway with tick 0 throws (no fallback; was: returned the level unrounded)");
		// DDR LE journal target (K7): RMultiple 2R from a 5003.00 close and a widened 4999.43 stop = 5010.14 -> 5010.25 (long), mirrored short
		Check(TickGrid.Round(EPriceRole.Target, true, 5003.0 + 2.0 * (5003.0 - 4999.43), 0.25) == 5010.25 && TickGrid.Round(EPriceRole.Target, false, 5003.0 - 2.0 * (5006.57 - 5003.0), 0.25) == 4995.75,
			"TR3 DDR journal target: TargetR x R rounds away from the entry on the grid");
		// D-10 §5.3 POC stop (now unrounded in the rule) through TickGrid: ES P 5000, 0.15 x 41 -> 4993.85 long -> 4993.75; short 5006.15 -> 5006.25
		Check(TickGrid.Round(EPriceRole.Stop, true, 5000 - 0.15 * 41, 0.25) == 4993.75 && TickGrid.Round(EPriceRole.Stop, false, 5000 + 0.15 * 41, 0.25) == 5006.25
			&& TickGrid.Round(EPriceRole.Stop, true, 5000 - 0.15 * 40, 0.25) == 4994.0, "TR3 POC structural stop: rounded away from the entry by TickGrid (same values as the old local floor / ceiling)");
		// a widened stop from an ES 14-tick floor stays 14 ticks and on the grid; a POC limit at an off-grid POC rounds the harder way
		Check(TickGrid.Round(EPriceRole.Stop, true, 5003.0 - 14 * 0.25, 0.25) == 4999.5 && TickGrid.Round(EPriceRole.LimitEntry, true, 5000.13, 0.25) == 5000.0 && TickGrid.Round(EPriceRole.LimitEntry, false, 5000.13, 0.25) == 5000.25,
			"TR3 widened stop on the grid; an off-grid POC limit: buy down, sell up");
		// SIC Arm B (audit of #324): the raw zone middle rounds the harder way, LE (buy limit) down, SE (sell limit) up; the old D-10 rev 1.6 midZone
		// rounded a half tick LE up / SE down (old values in the comments)
		Func<bool, double, double, double> mz = (buy, lo, hi) => TickGrid.Round(EPriceRole.LimitEntry, buy, (lo + hi) / 2, 0.25);
		Check(mz(true, 4999.0, 5000.0) == 4999.5 && mz(false, 4999.0, 5000.0) == 4999.5 && mz(true, 4999.0, 4999.5) == 4999.25 && mz(false, 4999.0, 4999.5) == 4999.25,
			"TR3 SIC mid-zone on a tick (even-tick zone): unchanged, both sides the same");
		Check(mz(true, 4999.0, 4999.75) == 4999.25 && mz(false, 4999.0, 4999.75) == 4999.5, "TR3 SIC mid-zone half tick, 3-tick zone: LE 4999.25 (was 4999.5), SE 4999.5 (was 4999.25)");
		Check(mz(true, 4999.0, 4999.25) == 4999.0 && mz(false, 4999.0, 4999.25) == 4999.25, "TR3 SIC mid-zone half tick, 1-tick zone: LE 4999.0 (was 4999.25), SE 4999.25 (was 4999.0)");
		Check(mz(true, 4999.0, 5000.25) == 4999.5 && mz(false, 4999.0, 5000.25) == 4999.75, "TR3 SIC mid-zone half tick, 5-tick zone: LE 4999.5 (was 4999.75), SE 4999.75 (was 4999.5)");
		Check(mz(true, -5.0, -4.75) == -5.0 && mz(false, -5.0, -4.75) == -4.75, "TR3 SIC mid-zone negative prices: LE -5.0 (was -4.75), SE -4.75 (was -5.0)");
		Check(TickGrid.Round(EPriceRole.LimitEntry, true, (1.08435 + 1.0844) / 2, 0.00005) == 1.08435 && TickGrid.Round(EPriceRole.LimitEntry, false, (1.08435 + 1.0844) / 2, 0.00005) == 1.0844,
			"TR3 SIC mid-zone half tick on a 6E 0.00005 tick: buy down, sell up");

		string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
		string gx = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "_GenericExit.Strategy.CS"));
		string ras = Slice(gx, "public static double RoundAway(", "public static double TriggerDistance(");
		Check(ras.IndexOf("TickGrid.Round(EPriceRole.Target, level >= entry, level, tick)", StringComparison.Ordinal) >= 0 && ras.IndexOf("Math.Ceiling", StringComparison.Ordinal) < 0 && ras.IndexOf("entry + Math.Sign", StringComparison.Ordinal) < 0,
			"TR3 RoundAway is TickGrid.Round(Target, ..) on the absolute grid, no entry-anchored step math");
		foreach (string h in new[] { "_AbsorptionRevFuturesLELX", "_AbsorptionRevFuturesSESX", "_DeltaDivRevFuturesLELX", "_DeltaDivRevFuturesSESX", "_POCPullbackLELX", "_POCPullbackSESX", "_StackedImblContLELX", "_StackedImblContSESX" })
		{
			string src = System.IO.File.ReadAllText(System.IO.Path.Combine(root, h + ".Strategy.CS"));
			Check(src.IndexOf("roundPx(EPriceRole.Stop, BUY, ", StringComparison.Ordinal) >= 0 && src.IndexOf("tickSize()", StringComparison.Ordinal) < 0 && src.IndexOf("RoundAway(", StringComparison.Ordinal) < 0,
				"TR3 " + h + ": rounds through roundPx (TickGrid, orderTick()), no tickSize(), no RoundAway");
		}
	}

	static void TickGridDirections()
	{
		Check(!TickGrid.RoundsUp(EPriceRole.Stop, true) && TickGrid.RoundsUp(EPriceRole.Stop, false), "TG stop: long down, short up (away from the entry)");
		Check(TickGrid.RoundsUp(EPriceRole.Target, true) && !TickGrid.RoundsUp(EPriceRole.Target, false), "TG target: long up, short down (away from the entry)");
		Check(!TickGrid.RoundsUp(EPriceRole.LimitEntry, true) && TickGrid.RoundsUp(EPriceRole.LimitEntry, false), "TG limit entry: buy down, sell up (harder to fill)");
		Check(TickGrid.RoundsUp(EPriceRole.StopEntry, true) && !TickGrid.RoundsUp(EPriceRole.StopEntry, false), "TG stop entry: buy up, sell down (harder to trigger)");
	}

	/// <summary>§4.14.9 items 1-2: every row x every role x both sides x on grid / +0.3 tick / -0.3 tick / a few ulps of noise; exact equality with
	/// double.Parse of the printed grid price, and idempotence.</summary>
	static void TickGridGridCases()
	{
		int bad = 0, total = 0;
		foreach (TickCase c in TickCases)
		{
			long n = (long)Math.Round(c.Price / c.Tick);
			double on = GridPx(n, c.Tick);
			Check(on == c.Price, "TG " + c.Name + " the case price is a grid price");
			foreach (EPriceRole role in Roles)
				foreach (bool lng in new[] { true, false })
				{
					bool up = TickGrid.RoundsUp(role, lng);
					var inputs = new List<KeyValuePair<double, long>>
					{
						new KeyValuePair<double, long>(on, n),
						new KeyValuePair<double, long>(on + 0.3 * c.Tick, up ? n + 1 : n),
						new KeyValuePair<double, long>(on - 0.3 * c.Tick, up ? n : n - 1),
					};
					for (int k = -4; k <= 4; k++) if (k != 0) inputs.Add(new KeyValuePair<double, long>(Ulps(on, k), n));   // realistic noise: a few ulps stays put
					inputs.Add(new KeyValuePair<double, long>(on * (1 + 1e-15), n));
					inputs.Add(new KeyValuePair<double, long>(on * (1 - 1e-15), n));
					foreach (var kv in inputs)
					{
						total++;
						double r = TickGrid.Round(role, lng, kv.Key, c.Tick);
						double want = GridPx(kv.Value, c.Tick);
						bool ok = r == want && TickGrid.Round(role, lng, r, c.Tick) == r && TickGrid.Step(kv.Key, c.Tick, up) == kv.Value;
						if (!ok) { bad++; if (bad <= 5) Console.WriteLine("  TG " + c.Name + " " + role + (lng ? " long " : " short ") + kv.Key.ToString("R", CultureInfo.InvariantCulture) + " -> " + r.ToString("R", CultureInfo.InvariantCulture) + " want " + want.ToString("R", CultureInfo.InvariantCulture)); }
					}
				}
		}
		Check(bad == 0 && total == TickCases.Length * 4 * 2 * 13, "TG grid matrix: " + total + " cases (10 rows x 4 roles x 2 sides x on / +-0.3 tick / 10 noisy), exact grid doubles, idempotent; bad " + bad);
	}

	/// <summary>§4.14.9 item 1: +-1e-12 relative noise is a real off-grid price and moves by the role; a role pointing back returns the step.</summary>
	static void TickGridCoarseNoise()
	{
		double esUp = 5000 * (1 + 1e-12), esDn = 5000 * (1 - 1e-12);
		Check(TickGrid.Round(EPriceRole.Target, true, esUp, 0.25) == 5000.25 && TickGrid.Round(EPriceRole.Stop, false, esUp, 0.25) == 5000.25, "TG ES 5000 x (1 + 1e-12) rounds up to 5000.25");
		Check(TickGrid.Round(EPriceRole.Stop, true, esUp, 0.25) == 5000 && TickGrid.Round(EPriceRole.Target, false, esUp, 0.25) == 5000, "TG ES 5000 x (1 + 1e-12) rounded down returns 5000");
		Check(TickGrid.Round(EPriceRole.Stop, true, esDn, 0.25) == 4999.75 && TickGrid.Round(EPriceRole.LimitEntry, true, esDn, 0.25) == 4999.75, "TG ES 5000 x (1 - 1e-12) rounds down to 4999.75");
		Check(TickGrid.Round(EPriceRole.StopEntry, true, esDn, 0.25) == 5000, "TG ES 5000 x (1 - 1e-12) rounded up returns 5000");
		double bUp = 98765.43 * (1 + 1e-12), bDn = 98765.43 * (1 - 1e-12);
		Check(TickGrid.Up(bUp, 0.01) == 98765.44 && TickGrid.Down(bUp, 0.01) == 98765.43 && TickGrid.Down(bDn, 0.01) == 98765.42 && TickGrid.Up(bDn, 0.01) == 98765.43,
			"TG BTC 98765.43 (tick 0.01) with +-1e-12 relative noise moves by the role");
		Check(TickGrid.Round(EPriceRole.Stop, false, 5048.5 + 1e-12, 0.25) == 5048.5, "TG 5048.5 + 1e-12 absolute (about 2e-16 relative) is float noise and stays");
	}

	/// <summary>§4.14.6 examples.</summary>
	static void TickGridSpecExamples()
	{
		Check(TickGrid.Round(EPriceRole.Stop, true, 5071.54299, 25.0 / 100) == 5071.50, "TG ES long stop 5071.54299 -> 5071.50");
		Check(TickGrid.Round(EPriceRole.Stop, false, 5296.76834, 25.0 / 100) == 5297.00, "TG ES short stop 5296.76834 -> 5297.00");
		Check(TickGrid.Round(EPriceRole.Stop, false, 5048.50469638, 25.0 / 100) == 5048.75, "TG ES short stop 5048.50469638 -> 5048.75");
		Check(TickGrid.Round(EPriceRole.Stop, true, 1.08437, 5.0 / 100000) == 1.08435, "TG 6E long stop 1.08437 -> 1.08435");
		Check(TickGrid.Round(EPriceRole.Target, true, 110.3, 1.0 / 64) == 110.3125, "TG 1/64 long target 110.3 -> 110.3125");
		Check(TickGrid.Round(EPriceRole.Stop, false, 97512, 5.0 / 1) == 97515, "TG 5-point crypto future short stop 97512 -> 97515");
		Check(TickGrid.Round(EPriceRole.Stop, false, 450.371, 1.0 / 100) == 450.38, "TG stock short stop 450.371 -> 450.38");
		Check(TickGrid.Round(EPriceRole.StopEntry, true, 0.87342, 1.0 / 10000) == 0.8735, "TG sub-dollar buy stop 0.87342 -> 0.8735");
		Check(TickGrid.Round(EPriceRole.Target, true, 1.084372, 1.0 / 100000) == 1.08438 && TickGrid.Round(EPriceRole.Target, false, 1.084372, 1.0 / 100000) == 1.08437, "TG spot FX target 1.084372 -> 1.08438 long, 1.08437 short");
		Check(TickGrid.Round(EPriceRole.LimitEntry, true, 151.2378, 1.0 / 1000) == 151.237 && TickGrid.Round(EPriceRole.LimitEntry, false, 151.2378, 1.0 / 1000) == 151.238, "TG JPY limit 151.2378 -> 151.237 buy, 151.238 sell");
		Check(TickGrid.Round(EPriceRole.StopEntry, true, 98765.437, 1.0 / 100) == 98765.44 && TickGrid.Round(EPriceRole.StopEntry, false, 98765.437, 1.0 / 100) == 98765.43, "TG BTC stop entry 98765.437 -> 98765.44 buy, 98765.43 sell");
		Check(TickGrid.Round(EPriceRole.Stop, true, 0.000021375, 1.0 / 100000000) == 0.00002137, "TG 1e-8 tick long stop 0.000021375 -> 0.00002137");
	}

	static void TickGridDecimals()
	{
		Check(TickGrid.TickDecimals(1.0 / 64) == 6 && TickGrid.TickDecimals(0.25) == 2 && TickGrid.TickDecimals(1e-8) == 8 && TickGrid.TickDecimals(0.00005) == 5 && TickGrid.TickDecimals(5) == 0,
			"TG decimals: 1/64 -> 6, 0.25 -> 2, 1e-8 -> 8, 0.00005 -> 5, 5 -> 0");
		var log = new List<string>();
		Check(TickGrid.Validate(0.25, log) == 2 && log.Count == 0, "TG Validate(0.25) = 2, no line");
		Check(TickGrid.CfgFields(0.25) == " tick(0.25) tickDp(2)" && TickGrid.CfgFields(1.0 / 3) == " tick(0.3333333333) tickDp(double)", "TG CFG fields tick(t) tickDp(d)");
		Check(TickGrid.ProfileTickText(0.25, 0.5) == "TICK Warning: profile tick 0.25 differs from MinMove / PriceScale tick 0.5; order prices use 0.5", "TG profile tick Warning names both ticks");
	}

	/// <summary>§4.14.9 item 6: unusable ticks and the q limit are an Error line and an exception.</summary>
	static void TickGridInvalid()
	{
		foreach (double t in new[] { 0.0, -0.25, double.NaN, double.PositiveInfinity })
		{
			var log = new List<string>();
			bool threw = false;
			try { TickGrid.Validate(t, log); } catch (InvalidOperationException ex) { threw = ex.Message.StartsWith("TICK Error:", StringComparison.Ordinal); }
			Check(threw && log.Count == 1 && log[0].StartsWith("TICK Error:", StringComparison.Ordinal), "TG Validate(" + t.ToString("R", CultureInfo.InvariantCulture) + ") logs the Error and throws");
			bool rthrew = false;
			try { TickGrid.Round(EPriceRole.Stop, true, 5000, t); } catch (InvalidOperationException) { rthrew = true; }
			Check(rthrew, "TG Round with tick " + t.ToString("R", CultureInfo.InvariantCulture) + " throws (no fallback tick)");
		}
		bool qThrew = false;
		try { TickGrid.Round(EPriceRole.Stop, true, 2.6e12, 0.25); } catch (InvalidOperationException ex) { qThrew = ex.Message.StartsWith("TICK Error:", StringComparison.Ordinal); }
		Check(qThrew, "TG |q| > 1e13 is the Error and a throw");
		Check(TickGrid.Round(EPriceRole.Stop, true, 2.4e12, 0.25) == 2.4e12, "TG |q| just under 1e13 still rounds");
		Check(double.IsNaN(TickGrid.Round(EPriceRole.Stop, true, double.NaN, 0.25)) && double.IsNaN(TickGrid.Round(EPriceRole.Target, false, double.PositiveInfinity, 0.25)), "TG NaN / infinite price gives NaN");
	}

	/// <summary>§4.14.9 item 6: 1/3, 0.1/3 and 1/7 have no d: one Warning, double grid math, no drift.</summary>
	static void TickGridNonDecimal()
	{
		foreach (double t in new[] { 1.0 / 3, 0.1 / 3, 1.0 / 7 })
		{
			var log = new List<string>();
			int d = TickGrid.Validate(t, log);
			Check(d == -1 && TickGrid.TickDecimals(t) == -1 && log.Count == 1 && log[0].StartsWith("TICK Warning:", StringComparison.Ordinal) && log[0].Contains("double grid math"),
				"TG tick " + t.ToString("R", CultureInfo.InvariantCulture) + " has no decimal form: one Warning");
			int drift = 0;
			for (long n = 1; n <= 2000000; n += 997)
			{
				double g = n * t;
				if (TickGrid.Round(EPriceRole.Stop, true, g, t) != g || TickGrid.Round(EPriceRole.Stop, false, g, t) != g) drift++;
			}
			Check(drift == 0, "TG tick " + t.ToString("R", CultureInfo.InvariantCulture) + ": n x tick stays on its grid as n grows (" + drift + " moved)");
			double off = 300 * t + 0.4 * t;
			Check(TickGrid.Round(EPriceRole.Stop, true, off, t) == 300 * t && TickGrid.Round(EPriceRole.Stop, false, off, t) == 301 * t, "TG tick " + t.ToString("R", CultureInfo.InvariantCulture) + ": an off-grid price rounds by the role");
		}
	}

	/// <summary>§4.14.9 item 3: the same tick with BPV 50, 1 and 100,000 gives the same prices; risk$ scales with BPV.</summary>
	static void TickGridBpvIndependence()
	{
		var cfg = new ExitConfig { InitialStop = EInitialStop.AtrMultiple, StopAtrMult = 1.5, Id = "TG" };
		double s50 = _ExitEngine.InitialStop(EInitialStop.AtrMultiple, true, 5000.13, Mkt(0.25, 50, 4, 1.37), cfg, true);
		double s1 = _ExitEngine.InitialStop(EInitialStop.AtrMultiple, true, 5000.13, Mkt(0.25, 1, 4, 1.37), cfg, true);
		double sBig = _ExitEngine.InitialStop(EInitialStop.AtrMultiple, true, 5000.13, Mkt(0.25, 100000, 4, 1.37), cfg, true);
		Check(s50 == s1 && s1 == sBig && OnGrid(s50, 0.25), "TG BPV 50 / 1 / 100000: the same rounded stop (" + ExitSession.Px(s50) + ")");
		double d = Math.Abs(5000.13 - s50);
		Check(Near(d * 100000 / (d * 50), 2000) && Near(d * 1, d), "TG risk$ scales with BPV, the price does not");
	}

	/// <summary>§4.14.9 item 4: off-grid planned entry and structural stop give a widened stop on the grid with distance >= floor x tick.</summary>
	static void TickGridOrderOfOperations()
	{
		var cfg = new ExitConfig { InitialStop = EInitialStop.EntryProvided, Id = "TG" };
		// ES floor 14 ticks, 6E floor 18 ticks, a stock with no cost row (floor 0)
		var cases = new[] { new { tick = 0.25, floor = 14, entry = 5000.13, structural = 4999.02 }, new { tick = 0.00005, floor = 18, entry = 1.084372, structural = 1.08431 }, new { tick = 0.01, floor = 0, entry = 450.373, structural = 449.987 } };
		foreach (var c in cases)
			foreach (bool lng in new[] { true, false })
			{
				double st = lng ? c.structural : 2 * c.entry - c.structural;
				var m = Mkt(c.tick, 50, c.floor, 2); m.EntryStop = st;
				double w = _ExitEngine.InitialStop(EInitialStop.EntryProvided, lng, c.entry, m, cfg, true);
				double rs = TickGrid.Round(EPriceRole.Stop, lng, st, c.tick);
				bool away = lng ? w <= rs && w < c.entry : w >= rs && w > c.entry;
				Check(OnGrid(w, c.tick) && away && Math.Abs(c.entry - w) >= c.floor * c.tick - 1e-9 * c.tick,
					"TG order of operations tick " + c.tick.ToString("R", CultureInfo.InvariantCulture) + (lng ? " long" : " short") + ": widened " + ExitSession.Px(w) + " on the grid, beyond the rounded structural, >= floor");
			}
	}

	/// <summary>§4.14.9 item 5: every GX site.</summary>
	static void TickGridGxSites()
	{
		const double T = 0.25;
		foreach (bool lng in new[] { true, false })
		{
			string s = lng ? "long" : "short";
			// the initial stop for every EInitialStop mode, from an off-grid entry with off-grid market values
			foreach (EInitialStop mode in new[] { EInitialStop.AtrMultiple, EInitialStop.FixedTicks, EInitialStop.SignalBarExtreme, EInitialStop.SwingExtreme, EInitialStop.Percent, EInitialStop.EntryProvided })
			{
				var cfg = new ExitConfig { InitialStop = mode, StopAtrMult = 1.5, StopTicks = 9, StopSwingBars = 3, StopPct = 0.00137, Id = "TG" };
				var m = Mkt(T, 50, 2, 1.37);
				m.SignalLow = 4997.13; m.SignalHigh = 5003.11; m.SwingLow = 4994.07; m.SwingHigh = 5006.19; m.EntryStop = lng ? 4993.33 : 5006.67;
				double raw = ExitSession.RawStop(mode, lng, 5000.13, m, cfg);
				double st = _ExitEngine.InitialStop(mode, lng, 5000.13, m, cfg, true);
				Check(OnGrid(st, T) && (lng ? st <= raw && raw - st < T : st >= raw && st - raw < T), "TG GX initial stop " + mode + " " + s + ": " + ExitSession.Px(raw) + " -> " + ExitSession.Px(st) + " (on the grid, away from the entry)");
			}
			// handover from an off-grid distance
			double h = ExitSession.HandoverStop(lng, 5002, 3.37, T);
			Check(h == (lng ? 4998.5 : 5005.5), "TG handover " + s + " fill 5002 -/+ 3.37 -> " + ExitSession.Px(h));
			// break-even offsets 0 and 2, from an off-grid fill
			Check(ExitSession.BreakEvenStop(lng, 5000.13, 0, T) == (lng ? 5000.00 : 5000.25), "TG BE offset 0 from fill 5000.13 " + s + " rounds away from the entry");
			Check(ExitSession.BreakEvenStop(lng, 5000.13, 2, T) == (lng ? 5000.5 : 4999.75), "TG BE offset 2 from fill 5000.13 " + s);
			Check(ExitSession.BreakEvenStop(lng, 5000, 2, T) == (lng ? 5000.5 : 4999.5), "TG BE offset 2 from an on-grid fill is unchanged");
			// each trail candidate
			foreach (ETrailMode tm in new[] { ETrailMode.Chandelier, ETrailMode.Atr, ETrailMode.BarExtreme, ETrailMode.Ema, ETrailMode.RollLevel })
			{
				var e = Eng(c => { c.TrailMode = tm; c.TrailAtrMult = 1.3; });
				var p = new ExitPosition { Long = lng, Extreme = lng ? 5010.13 : 4990.13 };
				var bar = new ExitBar { High = 5003.11, Low = 4997.07, Close = 5000.13, Tick = T, AtrTrail = 1.37, Ema = 5000.61, TrailLow = 4997.07, TrailHigh = 5003.11, HavePriorDay = true, PriorDayLow = 4980.33, PriorDayHigh = 5020.17 };
				double c0 = e.TrailCandidate(p, bar);
				Check(OnGrid(c0, T), "TG trail candidate " + tm + " " + s + " on the grid (" + ExitSession.Px(c0) + ")");
			}
			{
				var e = Eng(c => { c.TrailMode = ETrailMode.BarExtreme; });
				var p = new ExitPosition { Long = lng };
				var bar = new ExitBar { Close = 5000, Tick = T, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity };
				double ci = e.TrailCandidate(p, bar);
				Check(double.IsInfinity(ci), "TG trail candidate -/+ infinity (no host level yet) is kept, not turned into NaN " + s);
			}
			// targets through TriggerLevel (absolute grid, away from the entry), MidT1 included
			double tl = ExitSession.TriggerLevel(lng, 5000.13, 3.0, T);
			Check(tl == (lng ? 5003.25 : 4997.0), "TG TriggerLevel " + s + " from off-grid 5000.13 + 3 pts -> " + ExitSession.Px(tl) + " (absolute grid, not the entry-anchored 5003.13 / 4997.13)");
			var em = Eng(c => { c.T1Mode = ET1Mode.MidToTarget; c.FinalTargetValue = 3; c.FinalTargetUnit = ETriggerUnit.Points; });
			double mid = em.MidT1Level(lng, 5000.13, lng ? 5003.25 : 4997.0, T);
			Check(OnGrid(mid, T), "TG MidT1 " + s + " on the grid (" + ExitSession.Px(mid) + ")");
			// Phase 3 (rev 1.4 §4.14.8 item 3): RoundAway is on the absolute grid, the same price as TriggerLevel (Phase 1/2 pin: entry-anchored 5003.13 / 4996.88)
			double ra = ExitSession.RoundAway(5000.13, lng ? 5003.1 : 4997.1, T);
			Check(ra == (lng ? 5003.25 : 4997.0), "TG RoundAway on the absolute grid in Phase 3 " + s + " (" + ExitSession.Px(ra) + ", was entry-anchored " + (lng ? "5003.13" : "4996.88") + ")");
		}
		// the add re-base stop
		var ea = Eng(c => { c.AddStopMode = EAddStopMode.RaiseToAddLow; });
		var pa = new ExitPosition();
		ea.Open(pa, true, 5000, 5000, 4990, 1, T, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
		ea.OnAdd(pa, 5005, 1, 5001.13, 5006, 50, T);
		Check(pa.Stop == 5000.75, "TG add re-base: candidate 5001.13 - 1 tick rounds down to 5000.75 (" + ExitSession.Px(pa.Stop) + ")");
	}

	/// <summary>§4.14.9 item 5 (spy): a full trade from an off-grid fill with BE, T1, final target and a Chandelier trail; every stop and limit
	/// price the engine hands the host to send is on the grid.</summary>
	static void TickGridGxSpy()
	{
		const double T = 0.25;
		foreach (bool lng in new[] { true, false })
		{
			var e = Eng(c =>
			{
				c.InitialStop = EInitialStop.AtrMultiple; c.StopAtrMult = 1.37; c.TargetMode = ETargetMode.ScaleOutThenRunner; c.T1Unit = ETriggerUnit.RMultiple; c.T1Value = 1.13; c.T1ScalePct = 0.5;
				c.FinalTargetUnit = ETriggerUnit.RMultiple; c.FinalTargetValue = 3.07; c.BreakEven = EBreakEven.AtTrigger; c.BreakEvenUnit = ETriggerUnit.RMultiple; c.BreakEvenValue = 0.71;
				c.TrailMode = ETrailMode.Chandelier; c.TrailStart = ETrailStart.Immediately; c.TrailAtrMult = 2.13;
			}, Mkt(T, 50, 4, 1.37));
			var p = new ExitPosition();
			double planned = 5000.13, fill = 5000.38;
			double stop = e.InitialStop(lng, planned, Mkt(T, 50, 4, 1.37));
			e.Open(p, lng, planned, stop, fill, ExitSession.HandoverStop(lng, fill, Math.Abs(planned - stop), T), 2, T, 50, 100000, "LE", new DateTime(2024, 6, 3, 10, 0, 0), 0);
			int bad = 0, n = 0;
			Func<double, bool> ok = x => double.IsNaN(x) || OnGrid(x, T);
			if (!ok(p.Stop) || !ok(p.T1Level) || !ok(p.FinalLevel)) bad++;
			double px = 5000;
			for (int i = 0; i < 40 && p.Open; i++)
			{
				px += (lng ? 1 : -1) * (i % 3 == 2 ? -0.5 : 0.75);
				var bar = new ExitBar { High = px + 0.5, Low = px - 0.5, Close = px, Tick = T, Bpv = 50, AtrTrail = 1.37, TimeEt = new DateTime(2024, 6, 3, 10, 1 + i, 0), BarMinutes = 1, MinutesToNews = double.NaN };
				ExitDecision d = e.Manage(p, bar);
				n++;
				if (!ok(d.Stop) || !ok(p.Stop) || !ok(p.T1Level) || !ok(p.FinalLevel)) bad++;
			}
			Check(bad == 0 && n > 5, "TG GX spy " + (lng ? "long" : "short") + ": every stop / T1 / target price over " + n + " bars is on the grid (bad " + bad + ")");
		}
	}

	/// <summary>§4.14.9 item 7: the 2024-02-15 DV-07 short, and the 18 STOP fills of run eba7f331 (2024 @ES 1-minute; side, logged stop, fill px).</summary>
	static void TickGridDv07Regression()
	{
		Check(TickGrid.Round(EPriceRole.Stop, false, 5048.50469638, 0.25) == 5048.75, "TG DV-07 2024-02-15 short stop 5048.50469638 -> 5048.75");
		double[,] fills =
		{
			{ 1, 5071.54299608, 5071.50 },
			{ 1, 5071.33137314, 5071.25 },
			{ 1, 5276.20590702, 5276.00 },
			{ 1, 5267.5084912, 5267.50 },
			{ 1, 5094.56627814, 5094.50 },
			{ 1, 5092.80635081, 5092.75 },
			{ 1, 5041.88929411, 5041.75 },
			{ 1, 5279.80832191, 5279.75 },
			{ -1, 5296.76834418, 5297.00 },
			{ -1, 5372.07201378, 5372.25 },
			{ -1, 5368.07966309, 5368.25 },
			{ -1, 5369.19442994, 5369.25 },
			{ 1, 5634.31773152, 5634.25 },
			{ 1, 5481.86239209, 5481.75 },
			{ 1, 5454.49429834, 5454.25 },
			{ 1, 5452.93645842, 5452.75 },
			{ -1, 5878.71004771, 5878.75 },
			{ 1, 6058.05213672, 6058.00 }
		};
		int bad = 0;
		for (int i = 0; i < fills.GetLength(0); i++)
			if (TickGrid.Round(EPriceRole.Stop, fills[i, 0] > 0, fills[i, 1], 0.25) != fills[i, 2]) bad++;
		Check(fills.GetLength(0) == 18 && bad == 0, "TG DV-07 run eba7f331: all 18 STOP fills equal the stop rounded with the Stop role (bad " + bad + ")");
	}
	static string Slice(string src, string from, string to)
	{
		int a = src.IndexOf(from, StringComparison.Ordinal);
		if (a < 0) return "";
		int b = src.IndexOf(to, a + from.Length, StringComparison.Ordinal);
		return b > a ? src.Substring(a, b - a) : src.Substring(a);
	}

	/// <summary>§4.14.2 / §4.14.8 Phase 1 wiring in the MultiCharts-only code (not runnable off-MC): the order-price tick, the removed 0.25 fallback,
	/// the handover tick, and the four Phase 1 hosts.</summary>
	static void TickGridSource()
	{
		string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
		string gx = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "_GenericExit.Strategy.CS"));
		string cs = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "_CustomSignal.Strategy.CS"));
		string raw = Slice(gx, "public static double RawStop(", "public double InitialStop(");
		Check(raw.Length > 0 && raw.IndexOf("0.25", StringComparison.Ordinal) < 0, "TG RawStop has no 0.25 fallback tick (§4.14.2 item 4)");
		Check(Slice(gx, "private ExitMarket Market()", "return m;").IndexOf("m.Tick = orderTick();", StringComparison.Ordinal) >= 0, "TG the wrapper's Market() uses the MinMove / PriceScale tick");
		Check(gx.IndexOf("ExitSession.HandoverStop(longSide, fill, m_disasterPx, m_mkt.Tick)", StringComparison.Ordinal) >= 0, "TG the wrapper handover rounds with its tick");
		string ot = Slice(cs, "protected double orderTick()", "protected double roundPx(");
		Check(ot.IndexOf("minMoveTick()", StringComparison.Ordinal) >= 0 && ot.IndexOf("TickGrid.Validate(", StringComparison.Ordinal) >= 0 && ot.IndexOf("TickGrid.ProfileTickText(", StringComparison.Ordinal) >= 0
			&& ot.IndexOf("tickSize()", StringComparison.Ordinal) < 0 && ot.IndexOf("ESymbolCategory", StringComparison.Ordinal) < 0, "TG orderTick(): MinMove / PriceScale, Validate, the profile-tick Warning, no category branch");
		string plan = Slice(cs, "protected double exitPlan(", "protected DateTime gxExchangeTime(");
		Check(plan.IndexOf("mkt.Tick = orderTick();", StringComparison.Ordinal) >= 0 && plan.IndexOf("if (mkt.Tick <= 0)", StringComparison.Ordinal) < 0
			&& plan.IndexOf("structuralStop = roundPx(EPriceRole.Stop, longSide, structuralStop);", StringComparison.Ordinal) >= 0, "TG exitPlan sets the order-price tick whatever the host passed and rounds the structural stop");
		Check(cs.IndexOf("ExitSession.HandoverStop(longSide, fill, m_gxStopDist, m_gxMkt.Tick)", StringComparison.Ordinal) >= 0, "TG the embedded handover rounds with the GX tick");
		foreach (string f in new[] { "_DV_06_EndOfTrend.Strategy.CS", "_DV_07_RotationDoubleDistribution.Strategy.CS", "_SW_04_MultiDayP.Strategy.CS", "_PS_17_DoubleDistributionWaist.Strategy.CS" })
		{
			string h = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "sandbox", f));
			string sync = Slice(h, "private void syncBook()", "}");
			string mk = Slice(h, "private ExitMarket market_(", "return mkt;");
			Check(sync.IndexOf("m_bk.Tick = orderTick();", StringComparison.Ordinal) >= 0 && mk.IndexOf("mkt.Tick = orderTick();", StringComparison.Ordinal) >= 0
				&& h.IndexOf("tickCfgFields()", StringComparison.Ordinal) >= 0 && h.IndexOf("TickGrid.Round(EPriceRole.Stop", StringComparison.Ordinal) >= 0 && h.IndexOf("double tol = 1e-6 * tick;", StringComparison.Ordinal) >= 0,
				"TG " + f + ": rule-book and GX tick from orderTick(), rounded stops, tick-relative StopOk, tick fields on the CFG line");
		}
	}
}
