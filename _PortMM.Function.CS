using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PowerLanguage.Function
{
	// ============================================================================================
	// M-PORT (specs/m-port-spec.md rev 2.7): portfolio money management for MultiCharts .NET Portfolio Trader.
	// Pure C# (no MultiCharts types) so the whole allocator is unit-tested off-MC (tests/PortMMTests).
	// _CustomSignal publishes the pm.* keys (_PortKeys) into MyPortfolioData; _PortfolioRiskManager (the PT money-management
	// signal) maps PortfolioStrategies to PortStratView, calls _PortMM.Decide and applies the PortDecisions
	// (AllowEntries*, EntryContracts, ForceClosePosition, Paused, Status). Exits are never blocked.
	// ============================================================================================

	/// <summary>Standard portfolio-data keys (spec §3).</summary>
	public static class _PortKeys
	{
		public const int Version = 1;
		public const string Ver = "pm.ver", Id = "pm.id", Family = "pm.family", Cluster = "pm.cluster";
		public const string Eq = "pm.eq", Pnl = "pm.pnl", Ret = "pm.ret", URet = "pm.uRet", Vol = "pm.vol";
		public const string RDollar = "pm.R$", QtyCode = "pm.qtyCode", RiskNew = "pm.riskNew", RiskOpen = "pm.riskOpen", OpenR = "pm.openR";
		/// <summary>Optional (rev 2 §3): $ per contract at the widened stop (cost floor); NaN/absent = pm.R$. Always written by portfolioArm.</summary>
		public const string RDollarW = "pm.R$w";
		public const string State = "pm.state", Side = "pm.side", Regime = "pm.regime", Score = "pm.score", Stamp = "pm.stamp", Day = "pm.day", Pos = "pm.pos";
		/// <summary>Optional (phase3 §3.3 / Q10): G-R filtered regime probabilities, double[] (empty = unknown), written at the session close
		/// only when RegimeConfig.publish is set; a new array each time (copy-on-write, never mutated after publishing).</summary>
		public const string RegimeP = "pm.regimeP";
		/// <summary>M-EVENT optional keys (EV-7.1), written only when PortfolioPublish &amp;&amp; EventConfig.publish &amp;&amp; the engine exists.
		/// EvtTier: max macro tier of the trading day (0 none, 1 T3, 2 T2, 3 T1), EvtMask: kinds bitmask (bits &lt; 53) — both once per
		/// trading day; EvtWin: 1 in a blackout window, else 0; EvtNext: minutes to the next blackoutTier event (NaN none) — every close.</summary>
		public const string EvtTier = "pm.evtTier";
		public const string EvtMask = "pm.evtMask";
		public const string EvtWin = "pm.evtWin";
		public const string EvtNext = "pm.evtNext";
		/// <summary>GX-2. Planned entry and planned widened stop, written by exitPlan / gxPublishPlan and cleared when flat and not armed.</summary>
		public const string GxPlanEntry = "pm.gxPlanEntry";
		public const string GxPlanStop = "pm.gxPlanStop";
		/// <summary>GX-3 wrapper. Active stop and the owner tag, written only while a position is open.</summary>
		public const string GxStop = "pm.gxStop";
		public const string GxOwner = "pm.gxOwner";
		/// <summary>M-PORT rev 2.9 §5.3b: capital one contract or share commits to the book (futures: the maintenance margin per contract, #159 / Ettienne 2026-12-07 item 7; stocks / ETFs:
		/// entry price per share). Written by portfolioArm with pm.qtyCode on every arm (NaN when the host gave none, so no stale value survives).
		/// The MM freezes it at the fill. Read only under EPortSizing.MinOfProposed.</summary>
		public const string UnitCost = "pm.unitCost";
		/// <summary>Rev 2.9 (M-PORT §5.3b item 1, overview §7.8.1 item 11; Ettienne 2026-11-30 on #160 Q2): the strategy's AllocationPct, a
		/// fraction in (0, 1] (0.5 = 50%; 0-to-1 rule, Ettienne 2026-12-09), written at the arm with pm.qtyCode. Under MinOfProposed the MM caps the entry at
		/// floor(allocPct × current book / pm.unitCost) as well as by the book's remaining capital. NaN = not published (book remainder only).</summary>
		public const string AllocPct = "pm.allocPct";
		// book-level values written by the MM into CommonPortfolioData
		/// <summary>#159 (Ettienne 2026-12-07, item 8): the shared portfolio book equity (initial capital plus every publisher's pm.pnl), written
		/// by _PortfolioRiskManager after each Decide. The shared sizer reads it in Portfolio Trader.</summary>
		public const string Book = "pm.book";
		public const string Mult = "pm.mult", Heat = "pm.heat", Dd = "pm.dd", Rho = "pm.rho";
		public const string Profile = "pm.profile", Uncorr = "pm.uncorr", Uncorr03 = "pm.uncorr03";
		// ---- add legs (specs/m-port-add-legs-spec.md rev 2.10 §2.2): additive optional keys, pm.ver stays 1 ----
		/// <summary>int, every bar: 0 = no add pending (reset with pm.side); k >= 1 = the pending entry is the k-th add of the open position.</summary>
		public const string Add = "pm.add";
		/// <summary>double, with pm.add: the whole-position stop after the add fills. NaN = the MM refuses ("add: no addStop").</summary>
		public const string AddStop = "pm.addStop";
		/// <summary>double, with pm.add: the add entry price e (resting stop price, or the last close for a market add). NaN or <= 0 = refused ("add: no addEntry").</summary>
		public const string AddEntry = "pm.addEntry";
		/// <summary>double, every bar: StrategyInfo.AvgEntryPrice while in a position (NaN when flat).</summary>
		public const string AvgPx = "pm.avgPx";
		/// <summary>double, StartCalc: Bars.Info.BigPointValue.</summary>
		public const string Bpv = "pm.bpv";
		/// <summary>DateTime, with every arm (initial, reversal, add): Bars.Time[0] at the arm.</summary>
		public const string ArmStamp = "pm.armStamp";
		/// <summary>double, every bar: Bars.Close[0]; the fill-sample price of the §3a R re-base (not the add entry price).</summary>
		public const string Px = "pm.px";
	}

	/// <summary>M6f. Portfolio cluster seed. A profile cluster wins (6E is FX_EUR). No profile, or a profile with no cluster, keeps the root groups. Not an [Input].</summary>
	public static class PortfolioClusters
	{
		public static string Seed(string profileCluster, string root)
		{
			if (!string.IsNullOrEmpty(profileCluster)) return profileCluster;
			string r = string.IsNullOrEmpty(root) ? "" : root.ToUpperInvariant();
			switch (r)
			{
				case "ES": case "MES": case "NQ": case "MNQ": case "NES": case "NNQ": case "YM": case "MYM": case "RTY": case "M2K": return "EQIDX";
				case "ZN": case "ZB": case "ZF": case "ZT": case "UB": case "TN": return "RATES";
				case "CL": case "MCL": case "NG": case "RB": case "HO": case "QM": return "ENERGY";
				case "GC": case "MGC": case "SI": case "SIL": case "HG": case "PL": return "METALS";
				default: return r;
			}
		}
	}

	public enum EPortState { Flat = 0, Armed = 1, Long = 2, Short = 3, Exiting = 4, Halted = 5 }
	/// <summary>MM sizing mode (spec §5.3). MinOfProposed (rev 2.9 §5.3a/§5.3b) = min(pm.qtyCode, RiskParity book size, book allocation);
	/// value 3, existing values not renumbered. MinOfProposed is the default for both profiles since the migration completed (Ettienne 2026-12-17); RiskParity stays selectable.</summary>
	public enum EPortSizing { CodeSize = 0, RiskParity = 1, VolTarget = 2, MinOfProposed = 3 }
	/// <summary>Risk profile (spec §5.1/§5.1a): Starter is the default until uncorr ≥ 3 and uncorr03 ≥ 3; switched manually only.</summary>
	public enum EPortProfile { Starter = 0, ScaledBook = 1 }
	/// <summary>Add legs (add-legs spec §7): Refuse (default) = same-direction adds refused as before; AllowWithinCap = an add is approved
	/// only if the position's risk after the add fits every cap. Under RiskParity/VolTarget/CodeSize a failing cap skips the add; under
	/// MinOfProposed the add is first sized down to fit (min(proposed, nBookRem, nAllocAdd)).</summary>
	public enum EAddPolicy { Refuse = 0, AllowWithinCap = 1 }
	/// <summary>Add sizing under RiskParity / VolTarget (add-legs spec §4). Ignored under MinOfProposed and CodeSize.</summary>
	public enum EAddSizing { ScaleWithInitial = 0, CodeQty = 1 }

	/// <summary>Immutable ring of (day, value) daily returns; Append returns a new instance (copy-on-write, safe to share).</summary>
	public sealed class _PortReturns
	{
		public const int DefaultCapacity = 260;
		private readonly DateTime[] m_day; private readonly double[] m_val;
		public int Count { get { return m_day.Length; } }
		public int Capacity { get; private set; }
		public DateTime LastDay { get { return m_day.Length == 0 ? DateTime.MinValue : m_day[m_day.Length - 1]; } }
		public _PortReturns(int capacity = DefaultCapacity) { Capacity = Math.Max(1, capacity); m_day = new DateTime[0]; m_val = new double[0]; }
		private _PortReturns(int capacity, DateTime[] d, double[] v) { Capacity = capacity; m_day = d; m_val = v; }
		public DateTime Day(int i) { return m_day[i]; }
		public double Value(int i) { return m_val[i]; }
		/// <summary>New instance with (day, value) appended (oldest dropped beyond Capacity). A day not after LastDay replaces nothing and returns this.</summary>
		public _PortReturns Append(DateTime day, double value)
		{
			if (double.IsNaN(value) || double.IsInfinity(value) || (m_day.Length > 0 && day <= LastDay)) return this;
			int keep = Math.Min(m_day.Length, Capacity - 1), skip = m_day.Length - keep;
			var d = new DateTime[keep + 1]; var v = new double[keep + 1];
			Array.Copy(m_day, skip, d, 0, keep); Array.Copy(m_val, skip, v, 0, keep);
			d[keep] = day.Date; v[keep] = value;
			return new _PortReturns(Capacity, d, v);
		}
		public Dictionary<DateTime, double> ToMap() { var m = new Dictionary<DateTime, double>(); for (int i = 0; i < m_day.Length; i++) m[m_day[i]] = m_val[i]; return m; }
	}

	public sealed class PortDdStep { public double dd; public double mult; public PortDdStep(double dd, double mult) { this.dd = dd; this.mult = mult; } }

	/// <summary>M-PORT configuration (spec §5.1). Code defaults; no [Input] on PortMmConfig; totalRiskCap comes from _PortfolioRiskManager.TotalRiskCapPct. Override _PortfolioRiskManager.Config in a subclass to change.</summary>
	public sealed class PortMmConfig
	{
		/// <summary>Base set of defaults (journalled). new PortMmConfig() = Starter; ForProfile(ScaledBook) = rev 1 numbers.</summary>
		public EPortProfile profile = EPortProfile.Starter;
		public EPortSizing sizing = EPortSizing.MinOfProposed;
		public double bookVolTarget = 0.12;
		/// <summary>Book fraction per new entry at m = 1 on the structural stop. Starter 0.01 (rev 2.9, Decided by Ettienne 2026-11-29 20:51 CT;
		/// was 0.005); ForProfile(ScaledBook) pins 0.005 explicitly (§5.3c item 5).</summary>
		public double riskPerTrade = 0.01;
		/// <summary>Hard per-trade cap (spec §5.1 P1): n × widened R$ (pm.R$w, else pm.R$) &gt; this × book ⇒ skip, never resize. ≤ 0.01.</summary>
		public double maxTradeRisk = 0.01;
		public double heatCap = 0.015;
		/// <summary>Checked only when the merged cluster already holds a position, an entry allowed earlier this step, or seeded open risk (P2 (c), v6.1).</summary>
		public double clusterCap = 0.0075;
		public double rhoMerge = 0.9;
		public int rhoWin = 60;
		public int rhoMinDays = 40;
		public int maxPositions = 2;
		public PortDdStep[] ddSteps = { new PortDdStep(0.03, 0.5), new PortDdStep(0.06, 0.25), new PortDdStep(0.10, 0.0) };
		public int ddRecoverHighDays = 20;
		public double dailyLossStop = 0.02;
		public double dailyLossFlatten = 0.03;
		public double stratKillR = -8;
		public int stratKillTrades = 20;
		/// <summary>§5.4 4a: losing closes (R &lt; -scratchR) in a strategy's own session (pm.day) that deny its entries for that session.</summary>
		public int stratDailyLosses = 2;
		/// <summary>|R| &lt;= scratchR is a scratch: not a loss for 4a, still summed into weekly R.</summary>
		public double scratchR = 0.05;
		/// <summary>§5.4 4b: weekly closed R &lt;= weeklyHalveR ⇒ size × weeklyHalveMult; &lt;= weeklyObserveR ⇒ entries denied (observe only).
		/// Both clear at the strategy's first session of the next ISO week (hard-coded; no Manual reset option).</summary>
		public double weeklyHalveR = -3, weeklyHalveMult = 0.5, weeklyObserveR = -6;
		public int staleBars = 3;
		public int minContracts = 1;
		/// <summary>MM evaluations after an approved entry with no position before the one-per-strategy "PT Max % Capital at Risk
		/// per Position" warning (MC does not expose that PT setting to studies; spec §8 step 5). 0 = off.</summary>
		public int fillCheckEvals = 3;   // #160: counted in the publisher's own bars (new pm.stamp), MM evaluations only when pm.stamp is absent
		public double idmCap = 2.5;
		/// <summary>Outer hard ceiling on the combined WIDENED open + new risk of all strategies, fraction of book (0.10 = 10%).
		/// Set by the _PortfolioRiskManager TotalRiskCapPct [Input] (spec §5.4 item 0); both it and heatCap apply, the tighter binds.</summary>
		public double totalRiskCap = 0.10;
		/// <summary>Live strategy ids (pm.id) for the uncorr advisory; null = every publishing strategy (JSON "liveIds").</summary>
		public string[] liveIds;
		/// <summary>M-PORT rev 2.9 §5.3b item 6: seed of the same-step tie-break under MinOfProposed. Set by the _PortfolioRiskManager
		/// TieBreakSeed [Input] (default 1); not a JSON field. Any integer.</summary>
		public int tieBreakSeed = 1;
		/// <summary>Add legs §7: set only from the _PortfolioRiskManager AddPolicy [Input]; not a JSON key.</summary>
		public EAddPolicy addPolicy = EAddPolicy.Refuse;
		/// <summary>Add legs §4: book-level backstop on add fills per position, 0..4 (0 with AllowWithinCap = every add skipped "max adds").</summary>
		public int maxAddsPerPosition = 2;
		/// <summary>Add legs §4: add sizing under RiskParity / VolTarget (JSON "addSizing").</summary>
		public EAddSizing addSizing = EAddSizing.ScaleWithInitial;

		/// <summary>Spec §5.1 defaults of a profile (a fresh instance).</summary>
		public static PortMmConfig ForProfile(EPortProfile p)
		{
			var c = new PortMmConfig();
			if (p == EPortProfile.ScaledBook)
			{
				c.profile = EPortProfile.ScaledBook; c.bookVolTarget = 0.10; c.heatCap = 0.04; c.clusterCap = 0.02; c.maxPositions = 6;
				c.riskPerTrade = 0.005;   // rev 2.9 §5.3c item 5: the Starter raise to 0.01 does not move ScaledBook
				c.ddSteps = new[] { new PortDdStep(0.05, 0.5), new PortDdStep(0.10, 0.25), new PortDdStep(0.15, 0.0) };
			}
			return c;
		}

		public string Validate()
		{
			var e = new List<string>();
			if (!(bookVolTarget > 0)) e.Add($"bookVolTarget={bookVolTarget}");
			if (!(riskPerTrade > 0 && riskPerTrade < 1)) e.Add($"riskPerTrade={riskPerTrade}");
			if (!(maxTradeRisk > 0 && maxTradeRisk <= 0.01 && riskPerTrade <= maxTradeRisk)) e.Add($"maxTradeRisk={maxTradeRisk} (0 < riskPerTrade <= maxTradeRisk <= 0.01)");
			if (!(heatCap > 0 && heatCap <= 1)) e.Add($"heatCap={heatCap}");
			if (!(clusterCap > 0 && clusterCap <= heatCap)) e.Add($"clusterCap={clusterCap} (0 < clusterCap <= heatCap)");
			if (!(rhoMerge > 0 && rhoMerge <= 1)) e.Add($"rhoMerge={rhoMerge}");
			if (rhoWin < 3 || rhoMinDays < 3 || rhoMinDays > rhoWin) e.Add($"rhoWin={rhoWin} rhoMinDays={rhoMinDays}");
			if (maxPositions < 1) e.Add($"maxPositions={maxPositions}");
			if (ddSteps == null) e.Add("ddSteps null");
			else for (int i = 0; i < ddSteps.Length; i++)
				if (!(ddSteps[i].dd > 0 && ddSteps[i].dd < 1) || ddSteps[i].mult < 0 || ddSteps[i].mult > 1 || (i > 0 && !(ddSteps[i].dd > ddSteps[i - 1].dd && ddSteps[i].mult <= ddSteps[i - 1].mult)))
				{ e.Add($"ddSteps[{i}]=({ddSteps[i].dd},{ddSteps[i].mult}) (dd ascending in (0,1), mult non-increasing in [0,1])"); break; }
			if (ddRecoverHighDays < 1) e.Add($"ddRecoverHighDays={ddRecoverHighDays}");
			if (!(dailyLossStop > 0) || !(dailyLossFlatten > dailyLossStop) || !(dailyLossFlatten < 1)) e.Add($"dailyLossStop={dailyLossStop} dailyLossFlatten={dailyLossFlatten} (0 < stop < flatten < 1)");
			if (!(stratKillR < 0) || stratKillTrades < 1) e.Add($"stratKillR={stratKillR} stratKillTrades={stratKillTrades}");
			if (stratDailyLosses < 1) e.Add($"stratDailyLosses={stratDailyLosses}");
			if (!(scratchR >= 0 && scratchR < 1)) e.Add($"scratchR={scratchR}");
			if (!(weeklyObserveR < weeklyHalveR && weeklyHalveR < 0)) e.Add($"weeklyObserveR={weeklyObserveR} weeklyHalveR={weeklyHalveR} (observe < halve < 0)");
			if (!(weeklyHalveMult > 0 && weeklyHalveMult < 1)) e.Add($"weeklyHalveMult={weeklyHalveMult}");
			if (staleBars < 1) e.Add($"staleBars={staleBars}");
			if (minContracts < 1) e.Add($"minContracts={minContracts}");
			if (fillCheckEvals < 0) e.Add($"fillCheckEvals={fillCheckEvals}");
			if (!(idmCap >= 1)) e.Add($"idmCap={idmCap}");
			if (!(totalRiskCap > 0 && totalRiskCap <= 1)) e.Add($"totalRiskCap={totalRiskCap} (0 < cap <= 1)");
			if (maxAddsPerPosition < 0 || maxAddsPerPosition > 4) e.Add($"maxAddsPerPosition={maxAddsPerPosition} (0..4)");
			return e.Count == 0 ? null : "PortMmConfig invalid: " + string.Join(", ", e);
		}

		/// <summary>Deep copy (ddSteps cloned).</summary>
		public PortMmConfig Copy()
		{
			var c = (PortMmConfig)MemberwiseClone();
			if (liveIds != null) c.liveIds = (string[])liveIds.Clone();
			if (ddSteps != null) { c.ddSteps = new PortDdStep[ddSteps.Length]; for (int i = 0; i < ddSteps.Length; i++) c.ddSteps[i] = new PortDdStep(ddSteps[i].dd, ddSteps[i].mult); }
			return c;
		}

		public override string ToString()
		{
			var dd = new List<string>(); if (ddSteps != null) foreach (var s in ddSteps) dd.Add($"{s.dd.ToString("0.########", CultureInfo.InvariantCulture)}->{s.mult.ToString("0.########", CultureInfo.InvariantCulture)}");
			return $"profile({profile}) sizing({sizing}) riskPerTrade({riskPerTrade}) maxTradeRisk({maxTradeRisk}) volTarget({bookVolTarget}) heatCap({heatCap}) clusterCap({clusterCap}) rhoMerge({rhoMerge}) rhoWin({rhoWin}) " +
				$"maxPositions({maxPositions}) dd({string.Join(" ", dd)}) dailyStop({dailyLossStop}) dailyFlatten({dailyLossFlatten}) kill({stratKillR}R/{stratKillTrades}) session({stratDailyLosses} losses, scratch {scratchR}R) weekly(halve {weeklyHalveR}R x{weeklyHalveMult}, observe {weeklyObserveR}R) stale({staleBars}) minContracts({minContracts}) fillCheck({fillCheckEvals}) totalRiskCap({totalRiskCap}) tieBreakSeed({tieBreakSeed})" + (addPolicy != EAddPolicy.Refuse ? $" adds({addPolicy} max {maxAddsPerPosition} size {addSizing})" : "");
		}
	}

	/// <summary>
	/// M-PORT JSON configuration (spec §5.1 "Loaded from ConfigPath JSON if given; else defaults"). Field names are the
	/// PortMmConfig field names (case-insensitive); see samples/PortMmConfig.example.json. Partial JSON overrides only the
	/// fields present. Unknown fields, bad values and unreadable files produce warnings and fall back to the defaults: a bad
	/// field keeps its default; if the merged result fails PortMmConfig.Validate() the whole file is rejected (defaults).
	/// Never throws.
	/// </summary>
	public static class PortMmConfigLoader
	{
		/// <summary>Load from a file. Empty path = defaults (no warning). Returns the config to use (never null).</summary>
		public static PortMmConfig LoadFile(string path, PortMmConfig defaults, List<string> warnings, List<string> info)
		{ bool rejected; return LoadFile(path, defaults, warnings, info, out rejected); }

		/// <summary>As LoadFile; rejected = the file was read but failed as a whole (not JSON / not an object / Validate failed).</summary>
		public static PortMmConfig LoadFile(string path, PortMmConfig defaults, List<string> warnings, List<string> info, out bool rejected)
		{ bool unreadable; return LoadFile(path, defaults, warnings, info, out rejected, out unreadable); }

		/// <summary>As LoadFile; unreadable = a path was given but the file is missing or could not be read (defaults returned).
		/// The warnings name the problem only; Resolve logs the limits it actually uses.</summary>
		public static PortMmConfig LoadFile(string path, PortMmConfig defaults, List<string> warnings, List<string> info, out bool rejected, out bool unreadable)
		{
			rejected = false; unreadable = false;
			if (string.IsNullOrWhiteSpace(path)) return defaults;
			string json;
			try
			{
				if (!File.Exists(path)) { warnings.Add($"PortMmConfig: file not found '{path}'"); unreadable = true; return defaults; }
				json = File.ReadAllText(path);
			}
			catch (Exception ex) { warnings.Add($"PortMmConfig: cannot read '{path}' ({ex.GetType().Name}: {ex.Message})"); unreadable = true; return defaults; }
			PortMmConfig c = Parse(json, defaults, warnings, out rejected, path);
			if (!ReferenceEquals(c, defaults)) info.Add($"PortMmConfig loaded from '{path}': {c}");
			return c;
		}

		/// <summary>Merge the JSON text onto a copy of the defaults. Returns defaults itself when the text is rejected as a whole.</summary>
		public static PortMmConfig Parse(string json, PortMmConfig defaults, List<string> warnings, string source = "json")
		{ bool rejected; return Parse(json, defaults, warnings, out rejected, source); }

		/// <summary>As Parse; rejected = true when the text was rejected as a whole (defaults returned).</summary>
		public static PortMmConfig Parse(string json, PortMmConfig defaults, List<string> warnings, out bool rejected, string source = "json")
		{
			rejected = true;
			JObject o;
			try
			{
				JToken t;
				// Floats are read as decimal: Newtonsoft's boxed double for a 0.0 literal evaluates 1.0 / value, which throws
				// DivideByZeroException when the MultiCharts host unmasks FPU divide-by-zero exceptions. tryNum converts decimal -> double.
				using (var sr = new StringReader(json ?? ""))
				using (var jr = new JsonTextReader(sr))
				{
					jr.FloatParseHandling = FloatParseHandling.Decimal;
					t = JToken.ReadFrom(jr);
					while (jr.Read())   // trailing whitespace and comments are fine (as JToken.Parse); anything else is extra content
						if (jr.TokenType != Newtonsoft.Json.JsonToken.Comment) throw new JsonReaderException("Additional text encountered after finished reading JSON content: " + jr.Value + ". Path '', line " + jr.LineNumber + ", position " + jr.LinePosition + ".");
				}
				o = t as JObject;
				if (o == null) { warnings.Add($"PortMmConfig: {source} rejected (not a JSON object)"); return defaults; }
			}
			catch (JsonException ex) { warnings.Add($"PortMmConfig: {source} rejected (not valid JSON: {ex.Message})"); return defaults; }

			PortMmConfig c = Clone(defaults);
			foreach (JProperty pp in o.Properties())
			{   // "profile" is applied first and replaces the base; other fields then override (spec §5.1a, P8)
				if (pp.Name.ToLowerInvariant() != "profile") continue;
				EPortProfile pf;
				if (pp.Value.Type == JTokenType.String && Enum.TryParse((string)pp.Value, true, out pf) && Enum.IsDefined(typeof(EPortProfile), pf)) c = PortMmConfig.ForProfile(pf);
				else warnings.Add($"PortMmConfig: unknown profile '{pp.Value}', keeping the {defaults.profile} base");
			}
			foreach (JProperty p in o.Properties())
			{
				string n = p.Name.ToLowerInvariant();
				JToken v = p.Value;
				switch (n)
				{
					case "sizing":
						{
							EPortSizing sz;
							if (v.Type == JTokenType.String && Enum.TryParse((string)v, true, out sz) && Enum.IsDefined(typeof(EPortSizing), sz)) c.sizing = sz;
							else bad(warnings, p, "CodeSize | RiskParity | VolTarget | MinOfProposed");
							break;
						}
					case "bookvoltarget": num(warnings, p, 0, 5, false, ref c.bookVolTarget); break;
					case "riskpertrade": num(warnings, p, 0, 1, false, ref c.riskPerTrade); break;
					case "maxtraderisk": num(warnings, p, 0, 1, false, ref c.maxTradeRisk); break;
					case "heatcap": num(warnings, p, 0, 1, true, ref c.heatCap); break;
					case "clustercap": num(warnings, p, 0, 1, true, ref c.clusterCap); break;
					case "rhomerge": num(warnings, p, 0, 1, true, ref c.rhoMerge); break;
					case "rhowin": integer(warnings, p, 3, 10000, ref c.rhoWin); break;
					case "rhomindays": integer(warnings, p, 3, 10000, ref c.rhoMinDays); break;
					case "maxpositions": integer(warnings, p, 1, 1000, ref c.maxPositions); break;
					case "ddsteps": ddSteps(warnings, p, c); break;
					case "ddrecoverhighdays": integer(warnings, p, 1, 1000, ref c.ddRecoverHighDays); break;
					case "dailylossstop": num(warnings, p, 0, 1, false, ref c.dailyLossStop); break;
					case "dailylossflatten": num(warnings, p, 0, 1, false, ref c.dailyLossFlatten); break;
					case "stratkillr":
						{
							double x = c.stratKillR;
							if (tryNum(v, out x) && x < 0) c.stratKillR = x; else bad(warnings, p, "a negative number of R");
							break;
						}
					case "stratkilltrades": integer(warnings, p, 1, 10000, ref c.stratKillTrades); break;
					case "stratdailylosses": integer(warnings, p, 1, 1000, ref c.stratDailyLosses); break;
					case "scratchr": num(warnings, p, 0, true, 1, false, ref c.scratchR); break;   // [0, 1): 0 = no scratch band
					case "weeklyhalvemult": num(warnings, p, 0, 1, false, ref c.weeklyHalveMult); break;
					case "weeklyhalver":
					case "weeklyobserver":
						{
							double x;
							if (tryNum(v, out x) && x < 0) { if (n == "weeklyhalver") c.weeklyHalveR = x; else c.weeklyObserveR = x; } else bad(warnings, p, "a negative number of R");
							break;
						}
					case "stalebars": integer(warnings, p, 1, 10000, ref c.staleBars); break;
					case "mincontracts": integer(warnings, p, 1, 100000, ref c.minContracts); break;
					case "profile": break;   // applied above
					case "liveids":
						{
							var a = v as JArray; var ids = new List<string>();
							if (a != null) foreach (var t in a) if (t.Type == JTokenType.String) ids.Add((string)t);
							if (a == null || ids.Count != a.Count) bad(warnings, p, "an array of pm.id strings"); else c.liveIds = ids.ToArray();
							break;
						}
					case "fillcheckevals": integer(warnings, p, 0, 1000, ref c.fillCheckEvals); break;
					case "maxaddsperposition": integer(warnings, p, 0, 4, ref c.maxAddsPerPosition); break;
					case "addsizing":
						{
							EAddSizing az;   // project enum, parsed by name like EPortSizing above
							if (v.Type == JTokenType.String && Enum.TryParse((string)v, true, out az) && Enum.IsDefined(typeof(EAddSizing), az)) c.addSizing = az;
							else bad(warnings, p, "ScaleWithInitial | CodeQty");
							break;
						}
					case "addpolicy":
						warnings.Add("PortMmConfig: addPolicy is the AddPolicy [Input] on the risk manager; JSON value ignored");
						break;
					case "idmcap": { double x; if (tryNum(v, out x) && x >= 1 && x <= 10) c.idmCap = x; else bad(warnings, p, "a number in [1, 10]"); break; }
					default:
						if (!n.StartsWith("_") && !n.StartsWith("$")) warnings.Add($"PortMmConfig: unknown field '{p.Name}' ignored");   // "_comment"-style keys are allowed
						break;
				}
			}
			string err = c.Validate();
			if (err != null) { warnings.Add($"PortMmConfig: {source} rejected ({err})"); return defaults; }
			rejected = false;
			return c;
		}

		/// <summary>Spec §5.1a resolution: the subclass Config (invalid ⇒ ForProfile(profile)), then the JSON file (rejected ⇒
		/// ForProfile(profile)); a set ConfigPath whose file is missing or unreadable ⇒ the code Config (rev 2.7, Analyst ruling approved
		/// by Ettienne 2026-11-01). Never another profile. fallback = true in all three cases (RUN line / Status "config=fallback").</summary>
		public static PortMmConfig Resolve(PortMmConfig code, EPortProfile profile, string path, List<string> warnings, List<string> info, out bool fallback)
		{ return Resolve(code, profile, path, null, warnings, info, out fallback); }

		/// <summary>As Resolve; pathError != null = the ConfigPath property threw ("{type}: {msg}"): treated like an unreadable file,
		/// i.e. the code Config with fallback = true and ONE Warning naming the error and the limits used.</summary>
		public static PortMmConfig Resolve(PortMmConfig code, EPortProfile profile, string path, string pathError, List<string> warnings, List<string> info, out bool fallback)
		{
			fallback = false;
			string err = code == null ? "null" : code.Validate();
			if (err != null) { warnings.Add($"PortMmConfig: code Config invalid ({err}), using ForProfile({profile})"); code = PortMmConfig.ForProfile(profile); fallback = true; }
			string used = fallback ? $"ForProfile({profile})" : "code Config";
			if (pathError != null) { warnings.Add($"PortMmConfig: ConfigPath failed ({pathError}), using {used} (config=fallback)"); fallback = true; return code; }
			if (string.IsNullOrWhiteSpace(path)) return code;   // ConfigPath intentionally empty: the code Config, config=ok, silent
			bool rejected, unreadable;
			string full = FullPath(path);   // #160 native check: name the path as resolved (MyDocuments may be OneDrive\Documents)
			var lw = new List<string>();
			PortMmConfig c = LoadFile(full, code, lw, info, out rejected, out unreadable);
			if (unreadable)
			{   // missing or unreadable: ONE Warning naming the resolved path and the limits used
				string why = lw.Count > 0 ? lw[0].Replace("PortMmConfig: ", "") : "not loaded";
				warnings.Add($"PortMmConfig: ConfigPath {why}{(full != path ? $" (ConfigPath '{path}')" : "")}, using {used} (config=fallback)");
				fallback = true;
				return c;
			}
			warnings.AddRange(lw);
			if (rejected) { warnings.Add($"PortMmConfig: '{full}' rejected, using ForProfile({profile}) (config=fallback)"); c = PortMmConfig.ForProfile(profile); fallback = true; }
			return c;
		}

		/// <summary>The absolute path a ConfigPath resolves to (Path.GetFullPath); the text as given when it cannot be resolved.</summary>
		public static string FullPath(string path)
		{
			try { return Path.GetFullPath(path); } catch (Exception) { return path; }
		}

		public static PortMmConfig Clone(PortMmConfig d)
		{
			return d.Copy();
		}

		private static bool tryNum(JToken v, out double x)
		{
			x = double.NaN;
			if (v.Type == JTokenType.Float || v.Type == JTokenType.Integer) { x = v.Value<double>(); return !double.IsNaN(x) && !double.IsInfinity(x); }
			return false;
		}

		private static void num(List<string> w, JProperty p, double lo, double hi, bool hiInclusive, ref double field)
		{ num(w, p, lo, false, hi, hiInclusive, ref field); }

		private static void num(List<string> w, JProperty p, double lo, bool loInclusive, double hi, bool hiInclusive, ref double field)
		{
			double x;
			if (tryNum(p.Value, out x) && (loInclusive ? x >= lo : x > lo) && (hiInclusive ? x <= hi : x < hi)) field = x;
			else bad(w, p, string.Format(CultureInfo.InvariantCulture, "a number in {0}{1}, {2}{3}", loInclusive ? "[" : "(", lo, hi, hiInclusive ? "]" : ")"));
		}

		private static void integer(List<string> w, JProperty p, int lo, int hi, ref int field)
		{
			if (p.Value.Type == JTokenType.Integer)
			{
				long x = p.Value.Value<long>();
				if (x >= lo && x <= hi) { field = (int)x; return; }
			}
			bad(w, p, $"an integer in [{lo}, {hi}]");
		}

		private static void ddSteps(List<string> w, JProperty p, PortMmConfig c)
		{
			var a = p.Value as JArray;
			if (a == null) { bad(w, p, "an array of { \"dd\": x, \"mult\": y }"); return; }
			var steps = new List<PortDdStep>();
			foreach (JToken t in a)
			{
				var s = t as JObject; double dd, mult;
				if (s == null || s["dd"] == null || s["mult"] == null || !tryNum(s["dd"], out dd) || !tryNum(s["mult"], out mult))
				{ bad(w, p, "an array of { \"dd\": x, \"mult\": y }"); return; }
				steps.Add(new PortDdStep(dd, mult));
			}
			var tmp = new PortMmConfig { ddSteps = steps.ToArray() };
			string err = tmp.Validate();
			if (err != null && err.Contains("ddSteps")) { bad(w, p, "dd ascending in (0,1), mult non-increasing in [0,1]"); return; }
			c.ddSteps = steps.ToArray();
		}

		private static void bad(List<string> w, JProperty p, string expected)
		{
			w.Add($"PortMmConfig: bad value for '{p.Name}' ({p.Value.ToString(Formatting.None)}); expected {expected}; keeping the default");
		}
	}

	/// <summary>The MC-free part of _PortfolioRiskManager.view: fills a PortStratView from a strategy's published keys (get = the
	/// IPortfolioData lookup, null when the key is absent). Shared with tests/PortMMTests so a host-free publisher fixture exercises the
	/// same key parsing as Portfolio Trader. Returns v.publishes (pm.ver == _PortKeys.Version); the caller sets index, paused, position
	/// (sign from IStrategy, replaced by pm.pos), currencyOk, the id of a non-publisher and the stale check (needs the strategy's bars).</summary>
	public static class _PortView
	{
		public static bool Read(PortStratView v, Func<string, object> get, ref DateTime day)
		{
			object ver = get(_PortKeys.Ver);
			v.publishes = ver is int && (int)ver == _PortKeys.Version;
			if (!v.publishes) return false;
			v.id = get(_PortKeys.Id) as string ?? "";
			v.cluster = get(_PortKeys.Cluster) as string ?? "";
			object o;
			o = get(_PortKeys.State); v.state = o is int ? (EPortState)(int)o : EPortState.Flat;
			o = get(_PortKeys.Side); v.side = o is int ? (int)o : 0;
			o = get(_PortKeys.Pos); if (o is int) v.position = (int)o;
			v.rDollar = Num(get, _PortKeys.RDollar);
			v.rDollarW = Num(get, _PortKeys.RDollarW);
			o = get(_PortKeys.QtyCode); v.qtyCode = o is int ? (int)o : 0;
			v.unitCost = Num(get, _PortKeys.UnitCost);   // rev 2.9 §5.3b: margin (future) or price (stock) per unit; NaN = not published
			v.allocPct = Num(get, _PortKeys.AllocPct);   // rev 2.9 §5.3b item 1: AllocationPct (fraction 0 to 1); NaN = not published
			v.riskOpen = Num(get, _PortKeys.RiskOpen); if (double.IsNaN(v.riskOpen)) v.riskOpen = 0;
			v.vol = Num(get, _PortKeys.Vol);
			v.pnl = Num(get, _PortKeys.Pnl); if (double.IsNaN(v.pnl)) v.pnl = 0;
			v.score = Num(get, _PortKeys.Score);
			v.ret = get(_PortKeys.Ret) as _PortReturns;
			v.uRet = get(_PortKeys.URet) as _PortReturns;
			o = get(_PortKeys.Day); if (o is DateTime) { v.day = (DateTime)o; if (day == DateTime.MinValue) day = v.day; }
			o = get(_PortKeys.Stamp);
			if (o is DateTime) v.stamp = (DateTime)o;   // the publisher's own bar time: tie bar label, stale check, fill check (own bars)
			else v.stale = true;
			// add legs (rev 2.10 §2.2): optional keys, absent = defaults
			o = get(_PortKeys.Add); v.add = o is int ? (int)o : 0;
			v.addStop = Num(get, _PortKeys.AddStop);
			v.addEntry = Num(get, _PortKeys.AddEntry);
			v.avgPx = Num(get, _PortKeys.AvgPx);
			v.bpv = Num(get, _PortKeys.Bpv);
			v.px = Num(get, _PortKeys.Px);
			o = get(_PortKeys.ArmStamp); v.armStamp = o is DateTime ? (DateTime)o : DateTime.MinValue;
			return true;
		}

		public static double Num(Func<string, object> get, string key)
		{
			object o = get(key);
			if (o is double) return (double)o;
			if (o is int) return (int)o;
			return double.NaN;
		}
	}

	/// <summary>One strategy as the MM sees it this calculation (built by _PortfolioRiskManager from the published keys + IStrategy).</summary>
	public sealed class PortStratView
	{
		public int index;
		public string id = "";
		public bool publishes;          // pm.ver == _PortKeys.Version
		public bool stale;              // pm.stamp older than staleBars of its own bars
		public bool currencyOk = true;  // StrategyCurrencyCode == USD
		public bool paused;
		public EPortState state;
		public int side;                // pending entry side (+1/-1)
		public double rDollar = double.NaN;   // $ per contract of 1R
		public double rDollarW = double.NaN;  // pm.R$w: $ per contract at the widened stop (NaN = rDollar)
		public int qtyCode;
		/// <summary>pm.unitCost (rev 2.9 §5.3b): $ committed per contract or share; NaN = not published.</summary>
		public double unitCost = double.NaN;
		/// <summary>pm.allocPct (rev 2.9 §5.3b item 1): AllocationPct as a fraction in (0, 1]; NaN = not published.</summary>
		public double allocPct = double.NaN;
		/// <summary>pm.stamp (bar time of the last publish); MinValue = unknown. Journal only (tie line).</summary>
		public DateTime stamp = DateTime.MinValue;
		public double riskOpen;
		public double vol = double.NaN; // $ daily vol per contract
		public string cluster = "";
		public int position;            // signed contracts (PositionSide x |CurrentPosition|), from IStrategy
		public double pnl;              // closed + open P&L in $
		public DateTime day = DateTime.MinValue;   // pm.day: the strategy's own trading day (4a/4b); MinValue ⇒ the book day
		public double score = double.NaN;
		public _PortReturns ret, uRet;
		// add legs (rev 2.10 §2.2)
		public int add;                                   // pm.add
		public double addStop = double.NaN;               // pm.addStop
		public double addEntry = double.NaN;              // pm.addEntry
		public double avgPx = double.NaN;                 // pm.avgPx
		public double bpv = double.NaN;                   // pm.bpv
		public DateTime armStamp = DateTime.MinValue;     // pm.armStamp
		public double px = double.NaN;                    // pm.px
	}

	public sealed class PortDecision
	{
		public int index;
		public bool allowEntries, allowLong, allowShort;
		public int entryContracts = -1;  // ALWAYS applied. Check 7 L2 (MC .NET64 16.0, 2026-11-10): the untouched value is -1 (code size). 0 blocks every entry; it is not the Strategy Properties size.
		public bool forceClose, pause;
		public string status = "";
		public string reason = "";
	}

	/// <summary>M-PORT rev 2 (spec §3, §5.1 step 5): pure publisher-side helpers for pm.R$w and the sizeForRisk 1% skip.
	/// _CustomSignal calls these so the off-MC tests (T-P19, T-P21) run the shipped logic.</summary>
	public static class _PortArm
	{
		/// <summary>Per-trade budget of the chart-side skip: a fixed 1% of equity (never the MM's riskPerTrade).</summary>
		public const double TradeBudgetFraction = 0.01;

		/// <summary>$ per contract at the widened stop; NaN when widenedStop is not given/finite or is closer to entry than the structural stop.</summary>
		public static double RDollarW(double entry, double stop, double widenedStop, double bpv)
		{
			if (double.IsNaN(widenedStop) || double.IsInfinity(widenedStop)) return double.NaN;
			double ds = Math.Abs(entry - stop), dw = Math.Abs(entry - widenedStop);
			if (!(dw >= ds)) return double.NaN;
			double r = dw * bpv;
			return r > 0 && !double.IsInfinity(r) ? r : double.NaN;
		}

		/// <summary>True for a finite widened stop closer to entry than the structural stop (a strategy bug: it is ignored, R$w = NaN).</summary>
		public static bool WidenedCloser(double entry, double stop, double widenedStop)
		{
			if (double.IsNaN(widenedStop) || double.IsInfinity(widenedStop)) return false;
			return Math.Abs(entry - widenedStop) < Math.Abs(entry - stop);
		}

		/// <summary>One warning per strategy instance: true (and sets the flag) the first time a closer widened stop is seen.</summary>
		public static bool WarnCloserOnce(ref bool warned, double entry, double stop, double widenedStop)
		{
			if (warned || !WidenedCloser(entry, stop, widenedStop)) return false;
			warned = true;
			return true;
		}

		/// <summary>rev 2.7 (PR-E, Ettienne 2026-11-01: "arming should use the widened stop"): the stop portfolioArm makes active
		/// (pm.riskOpen once filled) = widenedStop when it is valid (RDollarW finite), else the structural stop.</summary>
		public static double ActiveStop(double entry, double stop, double widenedStop, double bpv)
		{
			return double.IsNaN(RDollarW(entry, stop, widenedStop, bpv)) ? stop : widenedStop;
		}

		/// <summary>pm.riskOpen = |price - active stop| x BPV x |pos|; 0 when flat, with no stop, or when the stop is at/beyond breakeven; never negative.</summary>
		public static double RiskOpen(int pos, double avgEntry, double price, double activeStop, double bpv)
		{
			if (pos == 0 || double.IsNaN(activeStop) || !(bpv > 0)) return 0;
			bool beyondBe = pos > 0 ? activeStop >= avgEntry : activeStop <= avgEntry;
			return beyondBe ? 0 : Math.Max(0, (pos > 0 ? price - activeStop : activeStop - price)) * bpv * Math.Abs((double)pos);
		}

		/// <summary>pm.riskNew = Rw x qtyCode, Rw = R$ when R$w is NaN.</summary>
		public static double RiskNew(double rDollar, double rDollarW, int qtyCode)
		{
			return (double.IsNaN(rDollarW) ? rDollar : rDollarW) * Math.Max(0, qtyCode);
		}

		/// <summary>True when qty x widened R$ is strictly above the $ budget (exactly at the budget is allowed).</summary>
		public static bool OverTradeBudget(int qty, double rDollarW, double budget)
		{
			return qty > 0 && !double.IsNaN(rDollarW) && (double)qty * rDollarW > budget;
		}

		/// <summary>sizeForRisk skip: only when it will not arm (chart run or Data2); qty is the final qty (after maxQty, notional cap, round lots).</summary>
		public static bool SkipForBudget(bool willArm, int qty, double entry, double stop, double widenedStop, double bpv, double budget)
		{
			if (willArm) return false;
			return OverTradeBudget(qty, RDollarW(entry, stop, widenedStop, bpv), budget);
		}

		/// <summary>The keys portfolioArm writes; pm.R$w and pm.unitCost are always written (NaN when not given) so no stale value survives.</summary>
		public static void Write(Action<string, object> set, double rDollar, double rDollarW, int qtyCode, double unitCost = double.NaN, double allocPct = double.NaN)
		{
			set(_PortKeys.RDollar, rDollar);
			set(_PortKeys.RDollarW, rDollarW);
			set(_PortKeys.QtyCode, qtyCode);
			set(_PortKeys.RiskNew, RiskNew(rDollar, rDollarW, qtyCode));
			set(_PortKeys.UnitCost, UnitCostOrNaN(unitCost));
			set(_PortKeys.AllocPct, AllocPctOrNaN(allocPct));
		}

		/// <summary>Overview §7.8.1 AllocationPct defaults (Decided by Ettienne 2026-11-29 20:51 CT): futures 50%, stocks and ETFs 30%; stored as fractions (0.5, 0.3).</summary>
		public const double AllocPctFuture = 0.5, AllocPctStock = 0.3;
		/// <summary>Confirmed by Ettienne 2026-12-07 (P16): spot FX and crypto use the same AllocationPct default as stocks and ETFs (30%, stored as 0.3).</summary>
		public const double AllocPctSpotFx = 0.3, AllocPctCrypto = 0.3;

		/// <summary>pm.allocPct as published: the fraction when in (0, 1], else NaN (the MM then caps by the book remainder only).</summary>
		public static double AllocPctOrNaN(double allocPct)
		{
			return allocPct > 0 && allocPct <= 1 ? allocPct : double.NaN;
		}

		/// <summary>The default AllocationPct portfolioArm publishes when the host passes none: 0.5 for a future, 0.3 for a stock or ETF, NaN for
		/// any other class (no own ceiling; the book remainder still applies).</summary>
		public static double DefaultAllocPct(bool isFuture, bool isStock)
		{
			return isFuture ? AllocPctFuture : isStock ? AllocPctStock : double.NaN;
		}

		/// <summary>pm.unitCost as published: the value when finite and &gt; 0, else NaN (the MM then denies "no unitCost" under MinOfProposed).</summary>
		public static double UnitCostOrNaN(double unitCost)
		{
			return unitCost > 0 && !double.IsInfinity(unitCost) ? unitCost : double.NaN;
		}

		/// <summary>startPortfolio initialisation of pm.R$w and pm.unitCost.</summary>
		public static void Init(Action<string, object> set) { set(_PortKeys.RDollarW, double.NaN); set(_PortKeys.UnitCost, double.NaN); set(_PortKeys.AllocPct, double.NaN); }
	}

	/// <summary>#159 shared sizer mode (programme overview rev 1.12 §7.8.1 item 8): ThreeCap = min(allocation, risk, ADV); FixedContracts =
	/// a fixed size for mechanics tests (order routing, the T1 split, SingleLotMode); the three caps are not applied.</summary>
	public enum ESizingMode { ThreeCap = 0, FixedContracts = 1 }

	/// <summary>#159: the cap that set q, or why q is 0. AdvWarmup = fewer than _PortSize.AdvDays completed daily bars of volume;
	/// Fixed = FixedContracts (no caps, no risk check; Ettienne 2026-12-07 P9); Invalid = a bad input (named in SizeProposal.invalid).</summary>
	public enum ESizeBind { Allocation = 0, Risk = 1, Adv = 2, AdvWarmup = 3, Fixed = 4, Invalid = 5 }

	/// <summary>#159: one proposal. qA / qR / qV are -1 when not applied (FixedContracts, Invalid).</summary>
	public struct SizeProposal
	{
		public int qA, qR, qV, q;
		public ESizeBind bind;
		/// <summary>True when qR (or the fixed-mode risk check) used the widened stop distance.</summary>
		public bool widened;
		/// <summary>The stop distance in price used for the risk cap.</summary>
		public double riskDistance;
		/// <summary>D-10 §10 D12: dollar risk per contract, riskDistance x BigPointValue (NaN when no valid stop). Log text only.</summary>
		public double riskPerContract;
		public string invalid;
		public bool Skipped { get { return q < 1; } }
	}

	/// <summary>
	/// All three percentage inputs are fractions 0 to 1 (1 = 100%; Ettienne 2026-12-09): AllocationPct 0.5 = 50%, RiskPct 0.01 = 1%, MaxAdvPct 0.2 = 20%.
	/// #159 shared sizer, pure C# (tests/PortMMTests). Programme overview rev 1.12 §7.8.1; M-INSTR §9.3; Ettienne 2026-12-07 confirmations.
	/// q = min(qA, qR, qV), every cap floored, never forced to 1:
	///   qA = floor(AllocationPct × E / unitCost)   unitCost = maintenance margin per contract (future) or entry price × BPV (stock / ETF)
	///   qR = floor(RiskPct × E / (stopDistance × BPV))   stopDistance = the widened stop when it is valid, else the structural stop
	///   qV = floor(MaxAdvPct × ADV20)   ADV20 from a separate daily data series; warm-up (fewer than 20 completed days) gives q = 0
	/// </summary>
	public static class _PortSize
	{
		/// <summary>Confirmed by Ettienne 2026-12-07 (item 2): ADV is the mean of the last 20 completed daily bars; until 20 exist, q = 0 (AdvWarmup).</summary>
		public const int AdvDays = 20;
		/// <summary>Confirmed by Ettienne 2026-12-07 (item 4).</summary>
		public const int FixedContractsDefault = 2;
		/// <summary>Confirmed by Ettienne 2026-12-07 (item 5, P16): AllocationPct 0 = the asset-class default (_PortArm.AllocPctFuture 0.5, AllocPctStock / AllocPctSpotFx / AllocPctCrypto 0.3).</summary>
		public const double AllocationPctClassDefault = 0;
		/// <summary>Decided 2026-11-29 (overview §7.8.1): RiskPct 0.01 (1%), MaxAdvPct 0.2 (20%); fractions since 2026-12-09.</summary>
		public const double RiskPctDefault = 0.01, MaxAdvPctDefault = 0.2;
		/// <summary>Upper bound of RiskPct: 1 = 100% of equity (0-to-1 rule; Ettienne widened the range from (0, 0.01] to (0, 1] on 2026-12-13, default stays 0.01).</summary>
		public const double RiskPctMax = 1.0;
		/// <summary>Floor tolerance, the same as _PortMath.BookSize (a value one ulp under an integer still counts as that integer).</summary>
		public const double FloorEpsilon = 1e-9;
		/// <summary>Confirmed by Ettienne 2026-12-07 (P5): the AdvDataStream input has no default. 0 = not set, and ThreeCap refuses to run
		/// (Error naming the strategy and instrument, then a throw at StartCalc) until the strategy names its daily series.</summary>
		public const int AdvDataStreamDefault = 0;
		/// <summary>Confirmed by Ettienne 2026-12-07 (P6): in Portfolio Trader before pm.book exists (the first step, or no _PortfolioRiskManager
		/// in the portfolio), size from InitialCapital + Portfolio.NetProfit, with ONE warning per run (not per bar).</summary>
		public const string EquityFallbackPortfolio = "portfolio";

		/// <summary>The published pm.book as a usable equity: the value when it is a double, finite and &gt; 0, else NaN (use the fallback).</summary>
		public static double BookEquity(object book)
		{
			if (!(book is double)) return double.NaN;
			double b = (double)book;
			return b > 0 && !double.IsInfinity(b) ? b : double.NaN;
		}

		/// <summary>Confirmed by Ettienne 2026-12-07 (item 3): floor, so a cap is never exceeded. 0 for NaN, infinity or a value below 1.</summary>
		public static int Floor(double x)
		{
			if (double.IsNaN(x) || x <= 0) return 0;
			if (x >= int.MaxValue) return int.MaxValue;
			return (int)Math.Floor(x + FloorEpsilon);
		}

		/// <summary>Confirmed by Ettienne 2026-12-07 (item 5, P16): input 0 = the class default (0.5 future, 0.3 stock / ETF / spot FX / crypto);
		/// a value in (0, 1] is used as is. NaN for a class with no default (index and the rest) or an out-of-range input (the caller validates first).</summary>
		public static double ResolveAllocationPct(double input, bool isFuture, bool isStock)
		{
			return ResolveAllocationPct(input, isFuture, isStock, false, false);
		}

		/// <summary>Same as the two-flag overload, with explicit spot FX and crypto class flags (P16).</summary>
		public static double ResolveAllocationPct(double input, bool isFuture, bool isStock, bool isSpotFx, bool isCrypto)
		{
			if (input == AllocationPctClassDefault)
			{
				if (isFuture) return _PortArm.AllocPctFuture;
				if (isStock) return _PortArm.AllocPctStock;
				if (isSpotFx) return _PortArm.AllocPctSpotFx;
				if (isCrypto) return _PortArm.AllocPctCrypto;
				return double.NaN;
			}
			return input > 0 && input <= 1 ? input : double.NaN;
		}

		/// <summary>Overview §7.8.1 item 5 validation: 0 &lt; RiskPct ≤ 1 (a fraction, default 0.01), AllocationPct 0 (class default) or in (0, 1], 0 &lt; MaxAdvPct ≤ 1,
		/// FixedContracts ≥ 1. An invalid value is replaced by its default and named in the returned warning (null = all valid).</summary>
		public static string Validate(ref double allocationPct, ref double riskPct, ref double maxAdvPct, ref int fixedContracts)
		{
			var w = new List<string>();
			if (!(allocationPct == AllocationPctClassDefault || (allocationPct > 0 && allocationPct <= 1))) { w.Add("AllocationPct(" + Num(allocationPct) + ") not 0 or in (0, 1] -> 0 (class default)"); allocationPct = AllocationPctClassDefault; }
			if (!(riskPct > 0 && riskPct <= RiskPctMax)) { w.Add("RiskPct(" + Num(riskPct) + ") not in (0, " + Num(RiskPctMax) + "] -> " + Num(RiskPctDefault)); riskPct = RiskPctDefault; }
			if (!(maxAdvPct > 0 && maxAdvPct <= 1)) { w.Add("MaxAdvPct(" + Num(maxAdvPct) + ") not in (0, 1] -> " + Num(MaxAdvPctDefault)); maxAdvPct = MaxAdvPctDefault; }
			if (fixedContracts < 1) { w.Add("FixedContracts(" + fixedContracts.ToString(CultureInfo.InvariantCulture) + ") < 1 -> " + FixedContractsDefault.ToString(CultureInfo.InvariantCulture)); fixedContracts = FixedContractsDefault; }
			return w.Count == 0 ? null : string.Join("; ", w);
		}

		/// <summary>Capital one unit commits (the allocation cap's divisor and pm.unitCost): the maintenance margin row in dollars for the
		/// trade's direction (Ettienne 2026-12-07 item 7 and P2) for a future, spot FX or crypto (marginBased; a missing row is NaN, never a
		/// fallback), a stock's or ETF's entry price × BPV on either side (P13: no short-sale margin). NaN for other classes.</summary>
		public static double UnitCost(bool marginBased, bool isStock, long marginCents, double entry, double bpv)
		{
			if (marginBased) return marginCents > 0 ? marginCents / 100.0 : double.NaN;
			if (isStock) { double u = entry * bpv; return u > 0 && !double.IsInfinity(u) ? u : double.NaN; }
			return double.NaN;
		}

		/// <summary>
		/// One proposal. side +1 / -1; equity E (chart: InitialCapital + NetProfit; Portfolio Trader: pm.book); allocPct already resolved
		/// (ResolveAllocationPct); adv = ADV20 or NaN in warm-up; widenedStop NaN = none. A stop on the wrong side of the entry is Invalid.
		/// Confirmed by Ettienne 2026-12-07 (item 6): the risk cap is measured on the widened stop when it is valid (wider than the
		/// structural stop), so the trade is resized to keep risk within RiskPct; it is skipped only when the floored q is 0.
		/// </summary>
		public static SizeProposal Propose(ESizingMode mode, int fixedContracts, double equity, double allocPct, double riskPct, double maxAdvPct,
			int side, double entry, double structuralStop, double widenedStop, double bpv, double unitCost, double adv)
		{
			var p = new SizeProposal { qA = -1, qR = -1, qV = -1, q = 0, bind = ESizeBind.Invalid, riskDistance = double.NaN, riskPerContract = double.NaN };
			if (side != 1 && side != -1) { p.invalid = "side(" + side.ToString(CultureInfo.InvariantCulture) + ") not +1/-1"; return p; }
			if (!(entry > 0) || double.IsInfinity(entry)) { p.invalid = "entry(" + Num(entry) + ") not > 0"; return p; }
			if (!(bpv > 0) || double.IsInfinity(bpv)) { p.invalid = "BigPointValue(" + Num(bpv) + ") not > 0"; return p; }
			if (double.IsNaN(structuralStop) || double.IsInfinity(structuralStop) || (side > 0 ? structuralStop >= entry : structuralStop <= entry))
			{ p.invalid = "stop(" + Num(structuralStop) + ") on the wrong side of entry(" + Num(entry) + ") for side(" + (side > 0 ? "+1" : "-1") + ")"; return p; }
			if (!(equity > 0) || double.IsInfinity(equity)) { p.invalid = "equity(" + Num(equity) + ") not > 0"; return p; }
			double rw = _PortArm.RDollarW(entry, structuralStop, widenedStop, bpv);
			p.widened = !double.IsNaN(rw) && Math.Abs(entry - widenedStop) > Math.Abs(entry - structuralStop);
			p.riskDistance = p.widened ? Math.Abs(entry - widenedStop) : Math.Abs(entry - structuralStop);
			p.riskPerContract = p.riskDistance * bpv;   // D-10 §10 D12: risk $ per contract on the skipped line
			if (mode == ESizingMode.FixedContracts)
			{   // Confirmed by Ettienne 2026-12-07 (P9): no risk check, no caps; the size is always FixedContracts
				p.q = fixedContracts >= 1 ? fixedContracts : FixedContractsDefault; p.bind = ESizeBind.Fixed;
				return p;
			}
			if (!(unitCost > 0) || double.IsInfinity(unitCost)) { p.invalid = "unitCost(" + Num(unitCost) + ") unknown"; return p; }
			if (!(allocPct > 0 && allocPct <= 1)) { p.invalid = "AllocationPct(" + Num(allocPct) + ") unresolved"; return p; }
			if (!(riskPct > 0 && riskPct <= RiskPctMax)) { p.invalid = "RiskPct(" + Num(riskPct) + ") not in (0, " + Num(RiskPctMax) + "]"; return p; }
			if (!(maxAdvPct > 0 && maxAdvPct <= 1)) { p.invalid = "MaxAdvPct(" + Num(maxAdvPct) + ") not in (0, 1]"; return p; }
			p.qA = Floor(allocPct * equity / unitCost);
			p.qR = Floor(riskPct * equity / (p.riskDistance * bpv));
			bool warm = double.IsNaN(adv);
			p.qV = warm ? 0 : Floor(maxAdvPct * adv);
			p.q = Math.Min(p.qA, Math.Min(p.qR, p.qV));
			p.bind = warm ? ESizeBind.AdvWarmup : BindOf(p.qA, p.qR, p.qV);
			return p;
		}

		// PROPOSED (#159 §7.8): confirm with Ettienne. When two caps give the same q, bind names the first in the overview §7.8.1 table
		// order: Allocation, then Risk, then Adv. Log text only; q does not depend on it.
		public static ESizeBind BindOf(int qA, int qR, int qV)
		{
			int q = Math.Min(qA, Math.Min(qR, qV));
			return qA == q ? ESizeBind.Allocation : qR == q ? ESizeBind.Risk : ESizeBind.Adv;
		}

		public static string BindName(ESizeBind b)
		{
			switch (b)
			{
				case ESizeBind.Allocation: return "Allocation";
				case ESizeBind.Risk: return "Risk";
				case ESizeBind.Adv: return "Adv";
				case ESizeBind.AdvWarmup: return "AdvWarmup";
				case ESizeBind.Fixed: return "Fixed";
				default: return "Invalid";
			}
		}

		/// <summary>The skip key for the rate-limited skip log: one fixed reason per bind ("size 0 (AdvWarmup)").</summary>
		public static string SkipReason(ESizeBind b) { return "size 0 (" + BindName(b) + ")"; }

		/// <summary>Overview §7.8.1 item 3 line, plus the inputs that explain it. skipped: "SIZE Info: &lt;id&gt; skipped side(…) qA(…) qR(…) qV(…) bind(…) …";
		/// sized: "SIZE Info: &lt;id&gt; side(…) qA(…) qR(…) qV(…) q(…) bind(…) …".</summary>
		public static string Line(string id, int side, SizeProposal p, ESizingMode mode, double equity, string equitySource, double unitCost, double adv, int advDays)
		{
			var sb = new System.Text.StringBuilder("SIZE Info: ");
			sb.Append(id ?? "?").Append(p.Skipped ? " skipped" : "").Append(" side(").Append(side > 0 ? "+1" : side < 0 ? "-1" : "0").Append(')');
			sb.Append(" qA(").Append(Int(p.qA)).Append(") qR(").Append(Int(p.qR)).Append(") qV(").Append(Int(p.qV)).Append(')');
			if (!p.Skipped) sb.Append(" q(").Append(Int(p.q)).Append(')');
			sb.Append(" bind(").Append(BindName(p.bind)).Append(')');
			if (p.bind == ESizeBind.Invalid) sb.Append(" invalid(").Append(p.invalid ?? "?").Append(')');
			sb.Append(" mode(").Append(mode == ESizingMode.FixedContracts ? "Fixed" : "ThreeCap").Append(')');
			sb.Append(" E(").Append(Money(equity)).Append(" src=").Append(equitySource ?? "?").Append(')');
			sb.Append(" unit(").Append(Money(unitCost)).Append(") stop(").Append(p.widened ? "widened" : "structural").Append(' ').Append(Num(p.riskDistance)).Append(')');
			sb.Append(" adv(").Append(double.IsNaN(adv) ? "warmup " + Int(advDays) + "/" + Int(AdvDays) : Num(Math.Round(adv, 2))).Append(')');
			// D-10 §10 D12 (standing skip-log rule): the skipped line names the dollar risk per contract (NA when no valid stop)
			if (p.Skipped) sb.Append(" risk$/ct(").Append(double.IsNaN(p.riskPerContract) || double.IsInfinity(p.riskPerContract) ? "NA" : p.riskPerContract.ToString("0.00", CultureInfo.InvariantCulture)).Append(')');
			return sb.ToString();
		}

		static string Int(int v) { return v.ToString(CultureInfo.InvariantCulture); }
		static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.########", CultureInfo.InvariantCulture); }
		static string Money(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00", CultureInfo.InvariantCulture); }
	}

	/// <summary>P7 (Analyst MiniPC check on #178, Ettienne t624s2964): _PortfolioRiskManager journals the pm.book it publishes, so a sizer
	/// `SIZE Info ... E(x src=pm.book)` line can be matched to the MM step that published x. One line at the first publish, then one line
	/// only when the published value changes (never per bar). The money text is _PortSize.Line's E(...), so equal values print identically
	/// (no redaction anywhere in the logs). step = the MM evaluation count (_PortMM.Step); stepBar = the latest pm.stamp (a publisher's own
	/// bar time) the MM saw on this step, MinValue when no strategy published one.</summary>
	public sealed class BookPublishLog
	{
		private double m_last = double.NaN; private bool m_any;
		/// <summary>Lines written so far (tests and diagnostics).</summary>
		public int Lines { get; private set; }

		/// <summary>The line to write for this step's published book, or null when the value is unchanged since the previous publish.</summary>
		public string Next(double book, long step, DateTime stepBar)
		{
			// compared as printed (2 decimals), so a change too small to show in E(..) writes no line
			if (m_any && Money(book) == Money(m_last)) return null;
			string why = m_any ? "changed" : "first";
			string prev = m_any ? "; prev E(" + Money(m_last) + ")" : "";
			m_any = true; m_last = book; Lines++;
			string bar = stepBar != DateTime.MinValue ? stepBar.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "unknown";
			return "PORT Info: book publish E(" + Money(book) + " src=pm.book) step(" + step.ToString(CultureInfo.InvariantCulture) + ") stepBar(" + bar + ") " + why + prev;
		}

		static string Money(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00", CultureInfo.InvariantCulture); }
	}

	/// <summary>CS-4 round lots under the hard caps (M-PORT rev 2.7, PR-E; Ettienne 2026-11-01: "roundLots should not override the maxQty
	/// and notional caps - log a warning and keep the maxQty and notional caps if this happens"). Pure C# so tests/PortMMTests runs it.</summary>
	public static class _PortLots
	{
		public const int LotSize = 100;
		public const string CapMaxQty = "maxQty";
		public const string CapNotional = "notional cap";

		/// <summary>Round-lot policy: floor to a multiple of 100 when qty >= 100; below 100 keep the odd lot (never 0 for qty > 0).</summary>
		public static int Floor(int qty) { return qty < LotSize ? qty : (qty / LotSize) * LotSize; }

		/// <summary>The hard cap that set the final qty: the notional cap when it lowered the maxQty result, else maxQty when it lowered
		/// the risk qty, else null (no cap bound).</summary>
		public static string CapWon(int riskQty, int afterMaxQty, int afterNotional)
		{
			if (afterNotional < afterMaxQty) return CapNotional;
			if (afterMaxQty < riskQty) return CapMaxQty;
			return null;
		}

		/// <summary>Final qty. roundLots off: qty. No cap bound: Floor(qty) (unchanged CS-4 rounding). A cap bound: the capped qty is kept,
		/// roundLots never replaces it; conflict = true when roundLots would have given a different qty (rounded).</summary>
		public static int Apply(int qty, bool roundLots, string capWon, out int rounded, out bool conflict)
		{
			rounded = roundLots ? Floor(qty) : qty;
			conflict = capWon != null && rounded != qty;
			return capWon != null ? qty : rounded;
		}

		/// <summary>The Warning traced by sizeForRisk on a conflict.</summary>
		public static string ConflictWarning(string symbol, string capWon, int capped, int rounded)
		{
			return $"sizeForRisk - roundLots ignored on {symbol}: {capWon} qty({capped}) kept, roundLots would give qty({rounded})";
		}

		/// <summary>Dedupe for the conflict Warning (Analyst review of PR-E): true the first time a (cap, capped, rounded) triple is seen
		/// in this set (the caller keeps one set per signal instance), false afterwards.</summary>
		public static bool FirstConflict(HashSet<string> seen, string capWon, int capped, int rounded)
		{
			return seen != null && seen.Add(capWon + "|" + capped.ToString(CultureInfo.InvariantCulture) + "|" + rounded.ToString(CultureInfo.InvariantCulture));
		}
	}

	/// <summary>M-PORT total open-risk cap (spec §5.4 item 0): the TotalRiskCapPct [Input] and the widened-risk check.</summary>
	public static class _PortRiskCap
	{
		/// <summary>Default TotalRiskCapPct as a fraction: 0.1 = 10% (0-to-1 rule, Ettienne 2026-12-09).</summary>
		public const double DefaultPct = 0.1;

		/// <summary>Input fraction (0, 1] -> the cap fraction. NaN/inf/<= 0 -> default 10% with a warning; > 1 -> clamped to 100% with a warning.</summary>
		public static double Fraction(double pct, out string warning)
		{
			warning = null;
			if (double.IsNaN(pct) || double.IsInfinity(pct) || pct <= 0)
			{ warning = $"TotalRiskCapPct({pct}) must be in (0, 1]: using the default {DefaultPct}"; return DefaultPct; }
			if (pct > 1) { warning = $"TotalRiskCapPct({pct}) > 1: clamped to 1 (100%)"; return 1.0; }
			return pct;
		}

		/// <summary>Widened $ per contract: pm.R$w when finite and >= pm.R$, else pm.R$.</summary>
		public static double Rw(double rDollar, double rDollarW)
		{
			return double.IsNaN(rDollarW) || double.IsInfinity(rDollarW) || !(rDollarW >= rDollar) ? rDollar : rDollarW;
		}

		/// <summary>True when the new widened risk would push the combined total strictly over the cap (exactly at the cap is allowed). Unknown risk (NaN) breaks it.</summary>
		public static bool Breaks(double total, double newRisk, double capDollar)
		{
			if (double.IsNaN(newRisk) || newRisk < 0) return true;
			return total + newRisk > capDollar + 1e-9;
		}
	}

	/// <summary>Pure M-PORT math (spec §5.3, §5.5).</summary>
	public static class _PortMath
	{
		/// <summary>Pearson rho over the last `win` common days of two return maps (needs >= minDays common days, else NaN).</summary>
		public static double Pearson(_PortReturns a, _PortReturns b, int win, int minDays, Func<DateTime, bool> dayFilter = null)
		{
			if (a == null || b == null) return double.NaN;
			var mb = b.ToMap(); var xs = new List<double>(); var ys = new List<double>();
			for (int i = a.Count - 1; i >= 0 && xs.Count < win; i--)
			{
				double y; DateTime d = a.Day(i);
				if (mb.TryGetValue(d, out y) && (dayFilter == null || dayFilter(d))) { xs.Add(a.Value(i)); ys.Add(y); }
			}
			if (xs.Count < minDays) return double.NaN;
			return Corr(xs, ys);
		}

		public static double Corr(IList<double> x, IList<double> y)
		{
			int n = x.Count; if (n < 2) return double.NaN;
			double mx = 0, my = 0; for (int i = 0; i < n; i++) { mx += x[i]; my += y[i]; } mx /= n; my /= n;
			double sxy = 0, sxx = 0, syy = 0; for (int i = 0; i < n; i++) { double dx = x[i] - mx, dy = y[i] - my; sxy += dx * dy; sxx += dx * dx; syy += dy * dy; }
			return sxx > 0 && syy > 0 ? sxy / Math.Sqrt(sxx * syy) : double.NaN;
		}

		/// <summary>Union-find cluster ids: same seed always merges; pairs with rho[i,j] >= threshold merge (NaN never merges).</summary>
		public static int[] Clusters(string[] seeds, double[,] rho, double threshold)
		{
			int n = seeds.Length; var p = new int[n]; for (int i = 0; i < n; i++) p[i] = i;
			Func<int, int> find = null; find = i => p[i] == i ? i : (p[i] = find(p[i]));
			for (int i = 0; i < n; i++)
				for (int j = i + 1; j < n; j++)
					if ((!string.IsNullOrEmpty(seeds[i]) && seeds[i] == seeds[j]) || (rho != null && rho[i, j] >= threshold)) p[find(i)] = find(j);
			var id = new int[n]; for (int i = 0; i < n; i++) id[i] = find(i);
			return id;
		}

		/// <summary>Instrument diversification multiplier 1/sqrt(w'Rw), equal weights; missing rho = 0 (same cluster id = 1); capped.</summary>
		public static double Idm(int[] active, double[,] rho, int[] cluster, double cap)
		{
			int k = active.Length; if (k <= 1) return 1;
			double w = 1.0 / k, s = 0;
			for (int a = 0; a < k; a++)
				for (int b = 0; b < k; b++)
				{
					int i = active[a], j = active[b];
					double r = i == j ? 1 : (rho != null && !double.IsNaN(rho[i, j]) ? rho[i, j] : (cluster != null && cluster[i] == cluster[j] ? 1 : 0));
					s += w * w * r;
				}
			return s > 0 ? Math.Min(cap, 1 / Math.Sqrt(s)) : cap;
		}

		/// <summary>Drawdown stage implied by dd (0 = no throttle, i = ddSteps[i-1] hit).</summary>
		public static int DdStage(PortDdStep[] steps, double dd)
		{
			int st = 0; for (int i = 0; i < steps.Length; i++) if (dd >= steps[i].dd - 1e-12) st = i + 1; return st;
		}

		/// <summary>Contracts for a new entry (spec §5.3); -1 = code size; 0 = none.</summary>
		public static int Size(PortMmConfig c, double mult, double book, double rDollar, int qtyCode, double vol, int k, double idm)
		{
			switch (c.sizing)
			{
				case EPortSizing.CodeSize: return mult > 0 ? -1 : 0;
				case EPortSizing.MinOfProposed:   // rev 2.9 §5.3a without the book allocation (Decide applies nAlloc on top)
					return Math.Min(Math.Max(0, qtyCode), BookSize(c, mult, book, rDollar));
				case EPortSizing.VolTarget:
					if (!(vol > 0) || k < 1) return 0;
					return (int)Math.Floor(mult * (c.bookVolTarget / Math.Sqrt(252)) * book * idm / (k * vol) + 1e-9);
				default:
					if (!(rDollar > 0)) return 0;
					return (int)Math.Floor(mult * c.riskPerTrade * book / rDollar + 1e-9);
			}
		}

		/// <summary>The RiskParity book size nBook = floor(mult × riskPerTrade × book / pm.R$) on the structural R$ (0 when R$ is unknown).</summary>
		public static int BookSize(PortMmConfig c, double mult, double book, double rDollar)
		{
			if (!(rDollar > 0) || !(mult > 0) || !(book > 0)) return 0;
			return (int)Math.Floor(mult * c.riskPerTrade * book / rDollar + 1e-9);
		}

		/// <summary>Per-strategy allocation ceiling in units: floor(allocPct × book / unitCost); int.MaxValue when allocPct is not published.</summary>
		public static int CeilingSize(double allocPct, double book, double unitCost)
		{
			double a = _PortArm.AllocPctOrNaN(allocPct);
			if (double.IsNaN(a)) return int.MaxValue;
			if (!(unitCost > 0) || double.IsInfinity(unitCost) || !(book > 0)) return 0;
			double q = Math.Floor(a * book / unitCost + 1e-9);
			return q >= int.MaxValue ? int.MaxValue : (int)q;
		}

		/// <summary>rev 2.9 §5.3b item 3: nAlloc = floor(max(0, book − committed) / unitCost); 0 for an unknown unit cost.</summary>
		public static int AllocSize(double book, double committed, double unitCost)
		{
			if (!(unitCost > 0) || double.IsInfinity(unitCost)) return 0;
			double rem = Math.Max(0, book - committed);
			double q = Math.Floor(rem / unitCost + 1e-9);
			return q >= int.MaxValue ? int.MaxValue : (int)q;
		}

		/// <summary>rev 2.9 §5.3b item 6: the counter-based same-step tie key. SplitMix64 over (TieBreakSeed, arm step, PT index), so a
		/// rerun with the same seed gives the same order, a different seed can change it, and no draw depends on how many ties came before.
		/// Never System.Random (its algorithm is not fixed across .NET versions; _Rng header).</summary>
		public static ulong TieKey(int seed, long armStep, int index)
		{
			return _Rng.Seed(seed, armStep, index);
		}
	}

	/// <summary>Add legs (specs/m-port-add-legs-spec.md rev 2.10 §3): pure helpers for the risk of a position after an add.</summary>
	public static class _PortAdd
	{
		/// <summary>Average entry after adding nAdd contracts at e to pos contracts at avgPx.</summary>
		public static double AvgNew(int pos, double avgPx, double e, int nAdd)
		{
			double p = Math.Abs((double)pos);
			return (avgPx * p + e * nAdd) / (p + nAdd);
		}

		/// <summary>§3 riskAfter(n): the whole post-add position priced at the add entry e to the whole-position stop the add sets
		/// (same formula as pm.riskOpen: 0 when the stop is at/beyond the new break-even, never negative). NaN when BPV is bad or inputs are missing.</summary>
		public static double RiskAfter(int pos, double avgPx, double e, int nAdd, double addStop, double bpv)
		{
			if (pos == 0 || nAdd < 0) return double.NaN;
			if (!(bpv > 0) || double.IsInfinity(bpv)) return double.NaN;
			if (double.IsNaN(avgPx) || double.IsInfinity(avgPx) || double.IsNaN(e) || double.IsNaN(addStop) || double.IsInfinity(addStop)) return double.NaN;
			int sign = Math.Sign(pos);
			return _PortArm.RiskOpen(sign * (Math.Abs(pos) + nAdd), AvgNew(pos, avgPx, e, nAdd), e, addStop, bpv);
		}

		/// <summary>§3a new 1R after an add fill: max(0, side x (px - stopNew)) x bpv x |posNew|; NaN on bad inputs.</summary>
		public static double RebasedR(int posNew, double px, double stopNew, double bpv)
		{
			if (posNew == 0 || !(bpv > 0) || double.IsInfinity(bpv) || double.IsNaN(px) || double.IsNaN(stopNew)) return double.NaN;
			int side = Math.Sign(posNew);
			return Math.Max(0, side * (px - stopNew)) * bpv * Math.Abs((double)posNew);
		}
	}

	/// <summary>M-PORT allocator state + per-calc decision (spec §5.2, §5.4). One instance per MM run.</summary>
	internal sealed class _PortMM
	{
		public PortMmConfig config = new PortMmConfig();
		/// <summary>True when the config resolution fell back (RUN line config=fallback); appended to every Status (spec §5.1, rev 2.7).</summary>
		public bool configFallback;

		/// <summary>PT Status column: "{state} n={n} mult={book mult} cl={cluster} {reason}" + " config=fallback" when the MM fell back.</summary>
		public static string StatusLine(EPortState state, string n, double mult, int cluster, string reason, bool configFallback)
		{
			string st = $"{state} n={n} mult={mult:0.00} cl={cluster} {reason}";   // unchanged format (trailing space when no reason)
			return configFallback ? (string.IsNullOrEmpty(reason) ? st + "config=fallback" : st + " config=fallback") : st;
		}
		public Action<string> journal;

		private double m_peak = double.NaN, m_lastBook = double.NaN, m_dayOpenBook = double.NaN;
		private DateTime m_day = DateTime.MinValue;
		private int m_ddStage;
		private bool m_dayStopped, m_dayFlattened;
		private _PortReturns m_bookRet = new _PortReturns();
		private readonly List<double> m_dailyCloses = new List<double>();
		private readonly Dictionary<int, KillTracker> m_kill = new Dictionary<int, KillTracker>();
		private double[,] m_rho; private int[] m_clusterId; private string[] m_seeds; private DateTime m_rhoDay = DateTime.MinValue; private int m_rhoN = -1;

		private sealed class KillTracker
		{
			public int lastPos; public double pnlAtOpen; public double riskAtOpen; public readonly Queue<double> r = new Queue<double>(); public bool killed; public string reason = "";
			public DateTime sessDay = DateTime.MinValue, week = DateTime.MinValue; public int sessLosses; public double weekR;
		}

		public double Mult { get; private set; } = 1;
		public double Heat { get; private set; }
		public double Drawdown { get; private set; }
		/// <summary>§5.1a advisory (never changes profile or limits): merged clusters with ≥ 1 live strategy, and a greedy set of live
		/// strategies with pairwise max(ρ, stressed ρ) &lt; 0.3. -1 until the first evaluation.</summary>
		public int Uncorr { get; private set; } = -1;
		public int Uncorr03 { get; private set; } = -1;
		public double Book { get; private set; }
		public double[,] Rho { get { return m_rho; } }
		public int DdStageNow { get { return m_ddStage; } }
		public bool DayStopped { get { return m_dayStopped; } }

		public string Configure() { return config.Validate(); }
		/// <summary>Combined widened open + accepted-new risk after the last Decide, $.</summary>
		public double TotalRisk { get; private set; }
		private readonly Dictionary<int, string> m_skipLogged = new Dictionary<int, string>();
		private readonly HashSet<int> m_skippedNow = new HashSet<int>();
		private readonly HashSet<int> m_rwWarned = new HashSet<int>();
		// approved-but-unfilled entries (lazy: allocated on the first approval); PT drops orders silently when its
		// "Max % Capital at Risk per Position" is below the approved risk, and studies cannot read that setting
		/// <summary>evals = the publisher's OWN new bars seen since the approval (#160 native check: a Daily MSFT armed in a 5-minute book
		/// must not be counted on the portfolio clock). lastStamp = the pm.stamp last counted; DateTime.MinValue = no pm.stamp, so every
		/// MM evaluation counts (the pre-#160 behaviour).</summary>
		private sealed class PendingFill { public int qty; public double risk; public int evals; public bool approved; public DateTime lastStamp = DateTime.MinValue; }
		private Dictionary<int, PendingFill> m_pendingFill;
		private HashSet<int> m_fillWarned;

		// ---- rev 2.9 §5.3b / §5.3c (MinOfProposed book allocation, arm order, never-Armed detection) ----
		/// <summary>MM evaluations so far (1 on the first Decide). "The same bar at the same time" (§5.3b item 6) = the same step.</summary>
		private long m_step;
		/// <summary>Step on which each strategy's current pending entry first appeared (Armed, or a reversal); removed when it is not pending.</summary>
		private readonly Dictionary<int, long> m_armSince = new Dictionary<int, long>();
		/// <summary>Open position per strategy with its pm.unitCost frozen at the fill (§5.3b items 2, 3, 5). Kept only under MinOfProposed.</summary>
		private sealed class Commitment { public int pos; public double unitCost = double.NaN; }
		private readonly Dictionary<int, Commitment> m_commit = new Dictionary<int, Commitment>();
		private HashSet<int> m_unitWarned;
		private readonly HashSet<int> m_allocWarned = new HashSet<int>();
		private bool m_belowCommitted;
		private readonly Dictionary<int, string> m_allowLogged = new Dictionary<int, string>();
		private readonly SortedDictionary<int, string> m_publisherIds = new SortedDictionary<int, string>();
		private readonly SortedDictionary<int, string> m_nonPublisherIds = new SortedDictionary<int, string>();   // never published pm.ver
		private readonly HashSet<int> m_everArmed = new HashSet<int>();

		/// <summary>Capital committed by open positions (|pos| × frozen pm.unitCost) at the start of the last Decide; 0 unless MinOfProposed.</summary>
		public double Committed { get; private set; }
		/// <summary>True while book equity is below the committed capital (§5.3b item 5): open positions kept, new MinOfProposed entries denied.</summary>
		public bool BelowCommitted { get { return m_belowCommitted; } }
		/// <summary>MM evaluations so far.</summary>
		public long Step { get { return m_step; } }

		/// <summary>§5.3c item 6: one PORT Warning per publisher that was never Armed (nor a reversal) in any evaluation of the run.
		/// _PortfolioRiskManager journals these at StopCalc. Table order.</summary>
		public List<string> NeverArmedWarnings()
		{
			var l = new List<string>();
			foreach (var kv in m_publisherIds)
				if (!m_everArmed.Contains(kv.Key))
					l.Add($"PORT Warning: {kv.Value}#{kv.Key} was never Armed in this run ({m_step} MM evaluations): with the MM it trades nothing in Portfolio Trader - an entry must arm through portfolioArm, sizeForRisk or exitPlan (M-PORT §5.3c item 6)");
			return l;
		}

		/// <summary>#160 native check (Analyst 2026-11-30): a strategy that never published a valid pm.ver in any evaluation (e.g.
		/// _TestPortArm, a signal with PortfolioPublish off, or a pm.ver mismatch) is denied every entry by the MM ("no pm.ver") and so
		/// trades nothing; one PORT Warning per such strategy at the end of the run. Warning only: nothing about its handling changes.</summary>
		public List<string> NeverPublishedWarnings()
		{
			var l = new List<string>();
			foreach (var kv in m_nonPublisherIds)
				l.Add($"PORT Warning: {kv.Value}#{kv.Key} never published pm.ver {_PortKeys.Version} in this run ({m_step} MM evaluations): the MM denied all its entries (no pm.ver) - turn PortfolioPublish on, or run it without the MM");
			return l;
		}

		/// <summary>What _PortfolioRiskManager.StopCalc journals: nothing before the first evaluation, else the never-Armed warnings
		/// (§5.3c item 6) then the never-published warnings, each once per strategy, table order.</summary>
		public List<string> StopCalcLines()
		{
			var l = new List<string>();
			if (m_step <= 0) return l;
			l.AddRange(NeverArmedWarnings());
			l.AddRange(NeverPublishedWarnings());
			return l;
		}

		// ================= add legs (specs/m-port-add-legs-spec.md rev 2.10) =================
		private sealed class AddTrack
		{
			public int fills;                 // add fills of the open position
			public int serial;                // position serial (increments on open / flip)
			public int nInitial;              // contracts the MM approved for the initial entry
			public int qtyCodeInitial;        // pm.qtyCode on the initial entry's arm
			public bool pendingApproved;      // an approved add is pending (not yet filled)
			public int pendLeg; public double pendStop = double.NaN; public int pendN; public double pendE = double.NaN;
			public bool mismatchWarned;
			// R segments
			public int segs; public double segR, segStartPnl, tradeR, origR0; public double pnlAtOpen;
			public readonly List<string> segList = new List<string>();
			public double lastStop = double.NaN;
			public double pendOldStop = double.NaN;   // the position's stop before the approved add (as shown by "add ... allowed")
			// fill check
			public bool fcActive; public int fcEvals; public int fcLeg; public DateTime fcLastStamp = DateTime.MinValue;
		}
		private readonly Dictionary<int, AddTrack> m_add = new Dictionary<int, AddTrack>();
		private HashSet<string> m_addFillWarned;
		private readonly Dictionary<int, int> m_approvedInitialN = new Dictionary<int, int>();
		private readonly Dictionary<int, int> m_approvedInitialQty = new Dictionary<int, int>();
		private readonly Dictionary<int, string> m_addStatus = new Dictionary<int, string>();
		private bool addsOn { get { return config.addPolicy == EAddPolicy.AllowWithinCap; } }
		private AddTrack addTrack(int index) { AddTrack t; if (!m_add.TryGetValue(index, out t)) { t = new AddTrack(); m_add[index] = t; } return t; }

		/// <summary>§2.1 points 1-4 (policy not included): same-direction arm in a position declared as an add leg on the current bar.</summary>
		private static bool isAddDeclared(PortStratView s)
		{
			if (s.position == 0 || (s.side != 1 && s.side != -1) || s.side != Math.Sign(s.position) || s.add < 1) return false;
			bool st = (s.state == EPortState.Long && s.position > 0) || (s.state == EPortState.Short && s.position < 0) || s.state == EPortState.Armed;
			return st;
		}
		/// <summary>§4a: an add candidate for trackArming = §2.1 points 1-4.</summary>
		private bool isAddPending(PortStratView s) { return addsOn && isAddDeclared(s) && s.armStamp == s.stamp; }

		private static string sideTxt(int side) { return side > 0 ? "long" : "short"; }
		/// <summary>Stop price for journal lines: "n/a" when unknown, never "NaN".</summary>
		private static string stopTxt(double x) { return double.IsNaN(x) || double.IsInfinity(x) ? "n/a" : nTxt(x); }
		private static string nTxt(double x) { return double.IsNaN(x) ? "NaN" : x.ToString("0.##", CultureInfo.InvariantCulture); }

		/// <summary>Result of one add evaluation, for logging.</summary>
		private sealed class AddEval
		{
			public int nAdd, nBookRem = -1, nAllocAdd = -1; public double rel, riskAfter = double.NaN, avgNew = double.NaN, stopEff = double.NaN;
			public string bind = "";
		}

		private string addSkipDetail(PortStratView s, AddTrack t, AddEval a, string capName, double sum, double cap, bool mop)
		{
			string d = $"leg {s.add}/{config.maxAddsPerPosition} n {a.nAdd} riskOpen ${a.rel:0.00} after ${a.riskAfter:0.00}";
			if (capName != null) d += $" {capName} ${sum:0.00} cap ${cap:0.00}";
			if (mop) d += $" proposed {s.qtyCode} nBookRem {(a.nBookRem < 0 ? "-" : a.nBookRem.ToString(CultureInfo.InvariantCulture))} nAllocAdd {(a.nAllocAdd < 0 ? "-" : a.nAllocAdd.ToString(CultureInfo.InvariantCulture))}";
			return d;
		}

		/// <summary>§3: does riskAfter(n) pass all four caps? failCap = first failing cap in §3 order (null when it fits).</summary>
		private bool addFits(double riskAfter, double rel, double book, double heat, double clH, double total, double capDollar, out string failCap, out double sum, out double cap)
		{
			failCap = null; sum = double.NaN; cap = double.NaN;
			if (double.IsNaN(riskAfter)) { failCap = "add per-position budget"; return false; }
			if (riskAfter > config.maxTradeRisk * book + 1e-9) { failCap = "add per-position budget"; sum = riskAfter; cap = config.maxTradeRisk * book; return false; }
			if (heat - rel + riskAfter > config.heatCap * book + 1e-9) { failCap = "heat cap"; sum = heat - rel + riskAfter; cap = config.heatCap * book; return false; }
			if (clH - rel + riskAfter > config.clusterCap * book + 1e-9) { failCap = "cluster cap"; sum = clH - rel + riskAfter; cap = config.clusterCap * book; return false; }
			if (_PortRiskCap.Breaks(total - rel, riskAfter, capDollar)) { failCap = "total risk cap"; sum = total - rel + riskAfter; cap = capDollar; return false; }
			return true;
		}

		/// <summary>Evaluate one add candidate (§2.1-§6) and write its decision.</summary>
		private void decideAdd(PortStratView s, PortDecision di, bool mop, double book, double mult, int ddStage,
			ref double committed, ref double heat, Dictionary<int, double> clHeat, ref double total, int c, double capDollar)
		{
			AddTrack t = addTrack(s.index);
			bool codeSize = config.sizing == EPortSizing.CodeSize;
			int qtyAdd = s.qtyCode;
			double rel = s.riskOpen > 0 ? s.riskOpen : 0;
			var a = new AddEval { rel = rel, nAdd = qtyAdd };
			double e = s.addEntry;
			int sign = Math.Sign(s.position);
			// widened stop (cost floor) published as pm.R$w for the add leg: stop = e -/+ R$w / bpv
			double stopEff = s.addStop;
			if (!double.IsNaN(s.rDollarW) && !double.IsInfinity(s.rDollarW) && s.rDollarW >= s.rDollar && s.bpv > 0 && !double.IsNaN(s.addStop))
				stopEff = e - sign * s.rDollarW / s.bpv;
			a.stopEff = stopEff;
			double oldStopNow = double.NaN;   // current whole-position stop, from riskOpen (NaN = unknown, shown as n/a)
			if (rel > 0 && s.bpv > 0 && !double.IsNaN(s.px) && !double.IsInfinity(s.px)) oldStopNow = s.px - sign * rel / (s.bpv * Math.Abs((double)s.position));
			m_addStatus[s.index] = $" add {s.add}/{config.maxAddsPerPosition}";

			// identity (§2.1 point 4, §2.2, §3)
			if (s.armStamp != s.stamp) { skip(di, s, "add: stale arm", addSkipDetail(s, t, a, null, 0, 0, mop)); return; }
			if (double.IsNaN(s.addStop) || double.IsInfinity(s.addStop)) { skip(di, s, "add: no addStop", addSkipDetail(s, t, a, null, 0, 0, mop)); return; }
			if (!(e > 0) || double.IsInfinity(e)) { skip(di, s, "add: no addEntry", addSkipDetail(s, t, a, null, 0, 0, mop)); return; }
			if (double.IsNaN(s.avgPx) || double.IsInfinity(s.avgPx)) { skip(di, s, "add: no avgPx", addSkipDetail(s, t, a, null, 0, 0, mop)); return; }
			if (!(s.bpv > 0) || double.IsInfinity(s.bpv)) { skip(di, s, "add: bad bpv", addSkipDetail(s, t, a, null, 0, 0, mop)); return; }

			// gates (§6): throttles block, never scale
			string tw; double sm = throttle(s, out tw);
			double m = mult * sm;
			if (m < 1)
			{
				string reason;
				if (m_dayStopped) reason = "dailyStop";
				else if (mult <= 0) reason = "ddStop";
				else if (sm <= 0) reason = tw == "session stop" ? "sessionStop" : "weeklyObserve";
				else if (mult < 1 && sm < 1) reason = "ddStep+weeklyHalve";
				else if (mult < 1) reason = "ddStep";
				else reason = "weeklyHalve";
				KillTracker tk = tracker(s.index);
				di.reason = "ADD-BLOCKED " + reason;
				string key = $"ADD-BLOCKED|{reason}|{m:0.###}|{s.add}";
				m_skippedNow.Add(s.index);
				string last;
				if (!(m_skipLogged.TryGetValue(s.index, out last) && last == key))
				{
					m_skipLogged[s.index] = key;
					journal?.Invoke($"PORT Warning: ADD-BLOCKED reason={reason} mult={m:0.###} strat={s.id}#{s.index} side={sideTxt(sign)} leg={s.add}/{config.maxAddsPerPosition} dd={Drawdown * 100:0.0}% ddStage={ddStage} weekR={tk.weekR:0.0} pos={s.position} n={qtyAdd}");
				}
				t.fcActive = false;
				return;
			}

			// max adds (§4)
			if (s.add != t.fills + 1 && !t.mismatchWarned)
			{
				t.mismatchWarned = true;
				journal?.Invoke($"PORT Warning: {s.id}#{s.index} pm.add {s.add} disagrees with the MM add count {t.fills} - the MM count wins (warned once per position)");
			}
			if (t.fills + 1 > config.maxAddsPerPosition) { skip(di, s, "max adds", addSkipDetail(s, t, a, "maxAdds", t.fills, config.maxAddsPerPosition, mop)); t.fcActive = false; return; }

			// sizing (§4)
			double clH; clHeat.TryGetValue(c, out clH);
			int nAdd; int q;   // q = EntryContracts written
			double unit = double.NaN;
			if (qtyAdd <= 0) { skip(di, s, "no qtyCode", addSkipDetail(s, t, a, null, 0, 0, mop)); t.fcActive = false; return; }
			if (mop)
			{
				if (qtyAdd < config.minContracts) { skip(di, s, "size < minContracts", addSkipDetail(s, t, a, null, 0, 0, mop)); t.fcActive = false; return; }
				Commitment cm; double frozen = m_commit.TryGetValue(s.index, out cm) ? _PortArm.UnitCostOrNaN(cm.unitCost) : double.NaN;
				unit = !double.IsNaN(frozen) ? frozen : _PortArm.UnitCostOrNaN(s.unitCost);
				if (double.IsNaN(unit)) { skip(di, s, "no unitCost", addSkipDetail(s, t, a, null, 0, 0, mop)); t.fcActive = false; return; }
				// nBookRem: downward scan (§4 point 2)
				int nb = 0;
				for (int nn = qtyAdd; nn >= 1; nn--)
				{
					string fc; double sm2, cp;
					if (addFits(_PortAdd.RiskAfter(s.position, s.avgPx, e, nn, stopEff, s.bpv), rel, book, heat, clH, total, capDollar, out fc, out sm2, out cp)) { nb = nn; break; }
				}
				a.nBookRem = nb;
				if (nb < config.minContracts)
				{
					int chk = Math.Max(1, config.minContracts);
					double ra = _PortAdd.RiskAfter(s.position, s.avgPx, e, chk, stopEff, s.bpv);
					string fc; double sm2, cp;
					addFits(ra, rel, book, heat, clH, total, capDollar, out fc, out sm2, out cp);
					a.nAdd = chk; a.riskAfter = ra;
					skip(di, s, fc ?? "add per-position budget", addSkipDetail(s, t, a, fc, sm2, cp, true));
					t.fcActive = false; return;
				}
				double ownCommit = commitmentOf(s.index);
				int nRem = _PortMath.AllocSize(book, committed, unit);
				double pct = _PortArm.AllocPctOrNaN(s.allocPct);
				int nCeil;
				if (double.IsNaN(pct)) nCeil = int.MaxValue;
				else { double qq = Math.Floor(Math.Max(0, pct * book - ownCommit) / unit + 1e-9); nCeil = qq >= int.MaxValue ? int.MaxValue : (int)qq; }
				a.nAllocAdd = Math.Min(nCeil, nRem);
				if (nRem < config.minContracts) { skipLine(di, s, "book allocation", AllocationSkipLine(s.id, s.index, book, committed, unit)); t.fcActive = false; return; }
				if (nCeil < config.minContracts) { skipLine(di, s, "allocation ceiling", CeilingSkipLine(s.id, s.index, pct, book, unit)); t.fcActive = false; return; }
				nAdd = Math.Min(qtyAdd, Math.Min(nb, a.nAllocAdd));
				a.bind = nAdd == qtyAdd ? "Proposal" : nAdd == nb ? "BookRisk" : (nCeil < nRem ? "AllocationCeiling" : "BookAllocation");
				q = nAdd;
			}
			else if (codeSize) { nAdd = qtyAdd; q = -1; }
			else if (config.addSizing == EAddSizing.CodeQty) { nAdd = qtyAdd; q = qtyAdd; }
			else
			{
				if (t.qtyCodeInitial <= 0 || t.nInitial <= 0) { nAdd = qtyAdd; }
				else nAdd = (int)Math.Floor((double)t.nInitial * qtyAdd / t.qtyCodeInitial + 1e-9);
				q = nAdd;
			}
			a.nAdd = nAdd;
			if (!mop && nAdd < config.minContracts) { skip(di, s, "size < minContracts", addSkipDetail(s, t, a, null, 0, 0, false)); t.fcActive = false; return; }

			// caps on the resulting nAdd (§3)
			double riskAfter = _PortAdd.RiskAfter(s.position, s.avgPx, e, nAdd, stopEff, s.bpv);
			a.riskAfter = riskAfter; a.avgNew = _PortAdd.AvgNew(s.position, s.avgPx, e, nAdd);
			{
				string fc; double sm2, cp;
				if (!addFits(riskAfter, rel, book, heat, clH, total, capDollar, out fc, out sm2, out cp))
				{ skip(di, s, fc, addSkipDetail(s, t, a, fc, sm2, cp, mop)); t.fcActive = false; return; }
			}

			// allowed
			double heatBefore = heat, clBefore = clH, totBefore = total;
			heat = heat - rel + riskAfter; clHeat[c] = clH - rel + riskAfter; total = total - rel + riskAfter;
			if (mop) committed += nAdd * unit;
			double oldStop = oldStopNow;
			string line = $"PORT Info: add {s.id}#{s.index} leg {s.add}/{config.maxAddsPerPosition} {sideTxt(sign)} allowed: pos {s.position} n {nAdd} avg {nTxt(s.avgPx)} -> {a.avgNew:0.##} stop {stopTxt(oldStop)} -> {nTxt(stopEff)} riskOpen ${rel:0.00} after ${riskAfter:0.00} delta ${riskAfter - rel:0.00} heat ${heat:0.00} cap ${config.heatCap * book:0.00} cluster ${clHeat[c]:0.00} cap ${config.clusterCap * book:0.00} total ${total:0.00} cap ${capDollar:0.00}";
			if (mop && nAdd < qtyAdd) line += $" bind({a.bind}) proposed {qtyAdd} nBookRem {a.nBookRem} nAllocAdd {a.nAllocAdd}";
			string lastA;
			if (!m_allowLogged.TryGetValue(s.index, out lastA) || lastA != line) { m_allowLogged[s.index] = line; journal?.Invoke(line); }
			di.allowEntries = true; di.allowLong = sign > 0; di.allowShort = sign < 0; di.entryContracts = q; di.reason = "allowed";
			t.pendingApproved = true; t.pendLeg = s.add; t.pendStop = stopEff; t.pendN = nAdd; t.pendE = e; t.pendOldStop = oldStopNow;
			if (config.fillCheckEvals > 0)
			{
				if (!t.fcActive || t.fcLeg != s.add) { t.fcActive = true; t.fcEvals = 0; t.fcLeg = s.add; t.fcLastStamp = s.stamp; }
			}
		}


		/// <summary>§3a / §4 / §6: per strategy, called from updateKills BEFORE k.lastPos is updated. prev = k.lastPos.</summary>
		private void addPositionStep(PortStratView s, int prev)
		{
			if (!addsOn) return;
			AddTrack t = addTrack(s.index);
			int pos = s.position;
			bool flip = prev != 0 && pos != 0 && Math.Sign(prev) != Math.Sign(pos);
			// trade close: journal trade R when the trade had a re-base (the R value itself is computed in closeTradeR)
			if (prev != 0 && (pos == 0 || flip))
			{
				if (t.segs > 0)
				{
					double segPnl = s.pnl - t.segStartPnl;
					double tr = t.tradeR + (t.segR > 0 ? segPnl / t.segR : 0);
					double orig = t.origR0 > 0 ? (s.pnl - t.pnlAtOpen) / t.origR0 : double.NaN;
					var segs = new List<string>(t.segList);
					segs.Add($"{(t.segR > 0 ? segPnl / t.segR : 0):0.00} @ ${t.segR:0.00}");
					journal?.Invoke($"PORT Info: trade R {s.id}#{s.index} closed at {s.stamp:yyyy-MM-dd HH:mm}: R(rebased) {tr:0.00} R(original 1R) {orig:0.00} segments {t.segs + 1} [{string.Join(", ", segs)}]");
				}
				t.fills = 0; t.mismatchWarned = false; t.pendingApproved = false; t.fcActive = false;
			}
			if (pos != 0 && (prev == 0 || flip))
			{
				t.serial++;
				t.fills = 0; t.mismatchWarned = false; t.pendingApproved = false; t.fcActive = false;
				t.segs = 0; t.tradeR = 0; t.segList.Clear();
				t.pnlAtOpen = s.pnl;
				t.segStartPnl = s.pnl;
				KillTracker k = tracker(s.index);
				t.origR0 = s.rDollar > 0 ? s.rDollar * Math.Abs((double)pos) : double.NaN;
				t.segR = t.origR0;
				int ni; t.nInitial = m_approvedInitialN.TryGetValue(s.index, out ni) ? ni : Math.Abs(pos);
				int qi; t.qtyCodeInitial = m_approvedInitialQty.TryGetValue(s.index, out qi) ? qi : 0;
			}
			else if (prev != 0 && pos != 0 && !flip && Math.Abs(pos) > Math.Abs(prev) && t.pendingApproved)
			{
				// add fill
				t.fills++;
				t.pendingApproved = false; t.fcActive = false;
				journal?.Invoke($"PORT Info: add filled {s.id}#{s.index} leg {t.pendLeg} pos {prev} -> {pos}");
				double r1 = _PortAdd.RebasedR(pos, s.px, t.pendStop, s.bpv);
				if (!(r1 > 0) || double.IsInfinity(r1))
				{
					journal?.Invoke($"PORT Warning: R rebase skipped {s.id}#{s.index} leg {t.pendLeg}: 1R ${r1:0.00} not positive (px {nTxt(s.px)} stop {nTxt(t.pendStop)}) - segment keeps 1R ${t.segR:0.00}");
				}
				else
				{
					double segPnl = s.pnl - t.segStartPnl;
					double segR = t.segR > 0 ? segPnl / t.segR : 0;
					t.tradeR += segR;
					t.segList.Add($"{segR:0.00} @ ${t.segR:0.00}");
					double prevR = t.segR;
					t.segs++;
					t.segR = r1; t.segStartPnl = s.pnl;
					double orig = t.origR0 > 0 ? (s.pnl - t.pnlAtOpen) / t.origR0 : double.NaN;
					journal?.Invoke($"PORT Info: R rebase {s.id}#{s.index} leg {t.pendLeg} at {s.stamp:yyyy-MM-dd HH:mm}: pos {prev} -> {pos} avg {nTxt(s.avgPx)} stop {stopTxt(t.segs == 1 ? t.pendOldStop : t.lastStop)} -> {stopTxt(t.pendStop)} px {nTxt(s.px)} 1R ${prevR:0.00} -> ${r1:0.00} segR(prev) {segR:0.00} tradeR(rebased) {t.tradeR:0.00} tradeR(original) {orig:0.00}");
				}
				t.lastStop = t.pendStop;
			}
			// fill check (§6): count own bars while an approved add stays pending and should have filled
			if (config.fillCheckEvals > 0 && t.fcActive && pos != 0 && prev != 0 && !flip && Math.Abs(pos) <= Math.Abs(prev))
			{
				bool stillPending = isAddDeclared(s);
				if (!stillPending) { t.fcActive = false; }
				else
				{
					bool ownBars = s.stamp != DateTime.MinValue;
					bool count = true;
					if (ownBars) { if (s.stamp <= t.fcLastStamp) count = false; else t.fcLastStamp = s.stamp; }
					bool through = double.IsNaN(s.px) || double.IsNaN(t.pendE) || (pos > 0 ? s.px >= t.pendE : s.px <= t.pendE);
					if (count && through && ++t.fcEvals >= config.fillCheckEvals)
					{
						if (m_addFillWarned == null) m_addFillWarned = new HashSet<string>();
						if (m_addFillWarned.Add(s.index + "|" + t.serial + "|" + t.fcLeg))
							journal?.Invoke($"PORT Warning: {s.id}#{s.index} add leg {t.fcLeg}/{config.maxAddsPerPosition} {sideTxt(Math.Sign(pos))} approved (qty {t.pendN}) but position did not grow after {t.fcEvals} {(ownBars ? "of its own bars" : "MM evaluations")} - check Strategy Properties Position Limits (same-direction entries) and PT 'Max % Capital at Risk per Position' >= 1%");
					}
				}
			}
			if (pos == 0) { t.pendingApproved = false; t.fcActive = false; }
		}

		/// <summary>§3a: the trade's R for the kill / session / weekly counts. Without a re-base this is rr (unchanged).</summary>
		private double closeTradeR(PortStratView s, double rr, out double orig, out bool rebased)
		{
			orig = rr; rebased = false;
			if (!addsOn) return rr;
			AddTrack t = addTrack(s.index);
			if (t.segs == 0) return rr;
			rebased = true;
			double segPnl = s.pnl - t.segStartPnl;
			return t.tradeR + (t.segR > 0 ? segPnl / t.segR : 0);
		}

		/// <summary>All modes: remember publishers, the strategies that ever armed, and the step each current pending entry first appeared.</summary>
		private void trackArming(IList<PortStratView> v)
		{
			foreach (var s in v)
			{
				if (!s.publishes) { m_armSince.Remove(s.index); if (!m_publisherIds.ContainsKey(s.index)) m_nonPublisherIds[s.index] = s.id; continue; }
				m_publisherIds[s.index] = s.id; m_nonPublisherIds.Remove(s.index);
				bool pending = s.state == EPortState.Armed || isReversal(s) || isAddPending(s);   // §4a: resting adds keep armSince (AllowWithinCap only)
				if (!pending) { m_armSince.Remove(s.index); continue; }
				m_everArmed.Add(s.index);
				if (!m_armSince.ContainsKey(s.index)) m_armSince[s.index] = m_step;
			}
		}

		private long armSince(int index) { long a; return m_armSince.TryGetValue(index, out a) ? a : m_step; }

		/// <summary>MinOfProposed only (§5.3b): freeze pm.unitCost when a position first appears (or flips), keep it while the position shrinks
		/// (a partial exit releases |Δpos| × unitCost), drop it when flat (a full exit releases all). Returns Σ |pos| × unitCost and journals
		/// the equity-below-committed Warning when that state starts and one Info line when it ends (item 5; nothing is done to positions).</summary>
		private double updateCommitments(IList<PortStratView> v, double book)
		{
			double total = 0;
			foreach (var s in v)
			{
				Commitment c; bool had = m_commit.TryGetValue(s.index, out c);
				if (!s.publishes || s.position == 0) { if (had) m_commit.Remove(s.index); continue; }
				if (!had || Math.Sign(c.pos) != Math.Sign(s.position))
				{
					c = new Commitment { unitCost = _PortArm.UnitCostOrNaN(s.unitCost) };
					m_commit[s.index] = c;
					if (double.IsNaN(c.unitCost))
					{
						if (m_unitWarned == null) m_unitWarned = new HashSet<int>();
						if (m_unitWarned.Add(s.index)) journal?.Invoke($"PORT Warning: {s.id}#{s.index} position {s.position} opened without pm.unitCost - not counted in the book allocation (warned once)");
					}
				}
				c.pos = s.position;
				if (c.unitCost > 0) total += Math.Abs((double)s.position) * c.unitCost;
			}
			Committed = total;
			bool below = total > book + 1e-9;
			if (below && !m_belowCommitted)
				journal?.Invoke($"PORT Warning: book equity below committed allocation: committed ${total:0.00} > book ${book:0.00} - open positions kept (no trim, no forced close), new entries denied until exits free capital or equity recovers");
			else if (!below && m_belowCommitted)
				journal?.Invoke($"PORT Info: book equity back above committed allocation: committed ${total:0.00} <= book ${book:0.00} - new entries allowed up to the remainder");
			m_belowCommitted = below;
			return total;
		}

		private double commitmentOf(int index) { Commitment c; return m_commit.TryGetValue(index, out c) && c.unitCost > 0 ? Math.Abs((double)c.pos) * c.unitCost : 0; }

		/// <summary>The §5.3b item 4 / item 5 deny line.</summary>
		public static string AllocationSkipLine(string id, int index, double book, double committed, double unitCost)
		{
			double rem = Math.Max(0, book - committed);
			return committed > book + 1e-9
				? $"PORT Info: {id}#{index} skipped: book allocation remaining $0 (committed ${committed:0.00} > book ${book:0.00})"
				: $"PORT Info: {id}#{index} skipped: book allocation remaining ${rem:0.00} < unit ${unitCost:0.00} (committed ${committed:0.00} of book ${book:0.00})";
		}

		/// <summary>The per-strategy ceiling deny line (§5.3b item 1): AllocationPct x current book is below one unit.</summary>
		public static string CeilingSkipLine(string id, int index, double allocPct, double book, double unitCost)
		{
			return $"PORT Info: {id}#{index} skipped: allocation ceiling {allocPct * 100:0.##}% of book ${book:0.00} = ${allocPct * book:0.00} < unit ${unitCost:0.00}";
		}

		/// <summary>Deny with a full journal line (deduped like skip: once per strategy and reason).</summary>
		private void skipLine(PortDecision di, PortStratView s, string reason, string line)
		{
			di.reason = reason; m_skippedNow.Add(s.index);
			string last;
			if (m_skipLogged.TryGetValue(s.index, out last) && last == reason) return;
			m_skipLogged[s.index] = reason;
			journal?.Invoke(line);
		}

		/// <summary>§5.3b item 6: journal each same-step tie once, on the step the tied entries first armed.</summary>
		private void logTies(DateTime day, IList<PortStratView> v, List<int> cand)
		{
			int k = 0;
			while (k < cand.Count)
			{
				long a = armSince(v[cand[k]].index);
				int e = k + 1; while (e < cand.Count && armSince(v[cand[e]].index) == a) e++;
				if (e - k >= 2 && a == m_step)
				{
					var ids = new List<string>(); DateTime bar = DateTime.MinValue;
					for (int x = k; x < e; x++) { var s = v[cand[x]]; ids.Add(s.id + "#" + s.index); if (s.stamp > bar) bar = s.stamp; }
					string when = bar != DateTime.MinValue ? bar.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " step " + m_step.ToString(CultureInfo.InvariantCulture);
					journal?.Invoke($"PORT Info: tie on {when} seed({config.tieBreakSeed}): {string.Join(" > ", ids)}");
				}
				k = e;
			}
		}

		private void notePending(PortStratView s, int qty, double risk)
		{
			if (m_pendingFill == null) { m_pendingFill = new Dictionary<int, PendingFill>(); m_fillWarned = new HashSet<int>(); }
			PendingFill p;
			if (!m_pendingFill.TryGetValue(s.index, out p)) { p = new PendingFill { lastStamp = s.stamp }; m_pendingFill[s.index] = p; }   // the arm bar itself is not counted
			p.qty = qty; p.risk = risk; p.approved = true;   // latest approval; evals keeps counting while it stays unfilled
		}

		/// <summary>One Warning per strategy when approved entries never turn into a position; re-armed after a fill.</summary>
		private void checkFills(IList<PortStratView> v)
		{
			if (m_pendingFill == null) return;
			foreach (var s in v)
			{
				if (s.position != 0) { m_pendingFill.Remove(s.index); m_fillWarned.Remove(s.index); continue; }   // filled -> re-arm
				PendingFill p;
				if (!m_pendingFill.TryGetValue(s.index, out p)) continue;
				if (s.state != EPortState.Armed || !p.approved) { m_pendingFill.Remove(s.index); continue; }   // withdrew or no longer approved: not a drop
				p.approved = false;
				bool ownBars = s.stamp != DateTime.MinValue;
				if (ownBars)
				{   // count only when the publisher has a new bar of its own; MM steps on other instruments' bars are not fill chances
					if (s.stamp <= p.lastStamp) continue;
					p.lastStamp = s.stamp;
				}
				if (++p.evals >= config.fillCheckEvals && m_fillWarned.Add(s.index))
					journal?.Invoke($"PORT Warning: {s.id}#{s.index} entry approved (qty {(p.qty)}, risk ${p.risk:0.00}) but no position after {p.evals} {(ownBars ? "of its own bars" : "MM evaluations")} - " +
						"likely Portfolio Trader 'Max % Capital at Risk per Position' set below the approved risk; it must be >= 1% (maxTradeRisk)");
			}
		}


		/// <summary>rev 2.5: a pending entry opposite to the strategy's current position (pm.side = -sign(position)) is a reversal.</summary>
		private static bool isReversal(PortStratView s)
		{
			return s.position != 0 && (s.side == 1 || s.side == -1) && s.side != Math.Sign(s.position);
		}

		/// <summary>Deny one entry attempt and journal it at Info once per (strategy, reason); re-logged when the reason changes or the skip clears.</summary>
		private void skip(PortDecision di, PortStratView s, string reason, string detail)
		{
			di.reason = reason; m_skippedNow.Add(s.index);
			string last;
			if (m_skipLogged.TryGetValue(s.index, out last) && last == reason) return;
			m_skipLogged[s.index] = reason;
			journal?.Invoke($"PORT Info: skip {s.id}#{s.index} {reason}: {detail}");
		}

		/// <summary>
		/// One MM calculation. day = trading-day key of the step; initialCapital = book starting capital; currencyOk = portfolio
		/// currency is USD. Returns one decision per view (same order). Never touches exits.
		/// </summary>
		public PortDecision[] Decide(DateTime day, double initialCapital, bool currencyOk, IList<PortStratView> v)
		{
			int n = v.Count; var d = new PortDecision[n]; m_skippedNow.Clear();
			for (int i = 0; i < n; i++) d[i] = new PortDecision { index = v[i].index };   // deny-all (Rank/Rotation pattern)

			double book = initialCapital; foreach (var s in v) if (s.publishes && !double.IsNaN(s.pnl)) book += s.pnl;
			Book = book;
			newDay(day.Date, book);
			if (double.IsNaN(m_peak) || book > m_peak) m_peak = book;
			Drawdown = m_peak > 0 ? Math.Max(0, 1 - book / m_peak) : 0;
			updateDdStage();
			double dayPnl = book - m_dayOpenBook;
			if (!m_dayStopped && dayPnl <= -config.dailyLossStop * m_dayOpenBook) { m_dayStopped = true; journal?.Invoke($"PORT daily loss stop {day:yyyy-MM-dd}: dayPnL({dayPnl:0}) <= -{config.dailyLossStop:P1} of {m_dayOpenBook:0} -> entries denied for the session"); }
			if (!m_dayFlattened && dayPnl <= -config.dailyLossFlatten * m_dayOpenBook) { m_dayFlattened = true; journal?.Invoke($"PORT daily loss flatten {day:yyyy-MM-dd}: dayPnL({dayPnl:0}) <= -{config.dailyLossFlatten:P1} -> ForceClosePosition all"); }
			double mult = m_ddStage == 0 ? 1 : config.ddSteps[m_ddStage - 1].mult;
			if (m_dayStopped) mult = 0;
			Mult = mult;

			m_step++;
			updateKills(v, day);
			trackArming(v);
			bool mop = config.sizing == EPortSizing.MinOfProposed;
			double committed = mop ? updateCommitments(v, book) : 0;
			if (!mop) { Committed = 0; m_commit.Clear(); m_belowCommitted = false; }
			checkFills(v);
			updateClusters(day.Date, v);
			advisory(day.Date, v);

			double heat = 0; var clHeat = new Dictionary<int, double>(); var clCount = new Dictionary<int, int>(); int open = 0;
			double capDollar = config.totalRiskCap * book;   // outer ceiling, widened risk (pm.riskOpen already uses the active = widened stop)
			for (int i = 0; i < n; i++)
			{
				var s = v[i]; double r = s.publishes && s.riskOpen > 0 ? s.riskOpen : 0;
				heat += r; int c = m_clusterId[i]; double h; clHeat.TryGetValue(c, out h); clHeat[c] = h + r;
				if (s.position != 0) { open++; int cc; clCount.TryGetValue(c, out cc); clCount[c] = cc + 1; }
			}

			// kill switches first: flatten, pause once flat
			for (int i = 0; i < n; i++)
			{
				var s = v[i]; KillTracker k = tracker(s.index);
				bool kill = k.killed || (s.publishes && s.state == EPortState.Halted);
				if (m_dayFlattened && s.position != 0) { d[i].forceClose = true; d[i].reason = "daily flatten"; }
				if (kill)
				{
					if (!k.killed) { k.killed = true; k.reason = s.state == EPortState.Halted ? "own halt" : k.reason; journal?.Invoke($"PORT kill {s.id}#{s.index}: {k.reason}"); }
					if (s.position != 0) { d[i].forceClose = true; d[i].reason = "kill: " + k.reason; } else if (!s.paused) d[i].pause = true;
				}
			}

			// candidates: Armed, valid publisher, not stale, not paused/killed, flat
			var cand = new List<int>();
			for (int i = 0; i < n; i++)
			{
				var s = v[i];
				string why = s.publishes ? null : "no pm.ver";
				if (why == null && s.stale) why = "stale";
				if (why == null && (!currencyOk || !s.currencyOk)) why = "currency not USD";
				if (why == null && (s.paused || tracker(s.index).killed)) why = "paused/killed";
				bool rev = isReversal(s);   // rev 2.5: opposite entry while in position = reversal (close + open), not "in position"
				bool add = addsOn && isAddDeclared(s) && why == null;   // add-legs §2.1: declared add under AllowWithinCap (Refuse: never evaluated)
				if (why == null && s.state != EPortState.Armed && !rev && !add) why = s.state.ToString();
				if (why == null && s.position != 0 && !rev && !add) why = "in position";   // same-direction add stays refused
				if (why == null && (s.side != 1 && s.side != -1)) why = "no side";
				if (why == null && !(s.rDollar > 0)) why = "no R$";   // CodeSize too: unmeasurable risk cannot pass heat/cluster/total caps
				if (why != null)
				{
					bool entryAttempt = why == "stale" || why == "no R$" || why == "currency not USD" || why == "paused/killed";
					if (entryAttempt)
					{   // a rejected entry attempt: journal at Info (once per strategy+reason), keep an earlier reason (e.g. kill)
						string prior = d[i].reason;
						skip(d[i], s, why, $"risk ${(s.rDollar > 0 ? s.rDollar * Math.Max(0, s.qtyCode) : double.NaN):0.00} pm.R$ {s.rDollar} pm.R$w {s.rDollarW} heat ${heat:0.00} heat cap ${config.heatCap * book:0.00} total cap ${capDollar:0.00}");
						if (!string.IsNullOrEmpty(prior)) d[i].reason = prior;
					}
					else if (string.IsNullOrEmpty(d[i].reason)) d[i].reason = why;
					continue;
				}
				cand.Add(i);
			}
			double total = heat;
			if (mop)
			{   // §5.3b item 6: first come, first served by arm step; a same-step tie in seeded random order; pm.score and pm.id not used
				int seed = config.tieBreakSeed;
				cand.Sort((a, b) =>
				{
					long sa = armSince(v[a].index), sb = armSince(v[b].index);
					if (sa != sb) return sa.CompareTo(sb);
					ulong ka = _PortMath.TieKey(seed, sa, v[a].index), kb = _PortMath.TieKey(seed, sb, v[b].index);
					if (ka != kb) return ka.CompareTo(kb);
					return v[a].index.CompareTo(v[b].index);
				});
				logTies(day, v, cand);
			}
			else cand.Sort((a, b) =>
			{
				double sa = v[a].score, sb = v[b].score;
				bool na = double.IsNaN(sa), nb = double.IsNaN(sb);
				if (na != nb) return na ? 1 : -1;
				if (!na && sa != sb) return sb.CompareTo(sa);
				return v[a].index.CompareTo(v[b].index);
			});

			int[] active = activeIdx(v);
			double idm = config.sizing == EPortSizing.VolTarget ? _PortMath.Idm(active, m_rho, m_clusterId, config.idmCap) : 1;
			double tradeCap = config.maxTradeRisk * book, heatCapD = config.heatCap * book, clusterCapD = config.clusterCap * book;
			foreach (int i in cand)
			{
				var s = v[i];
				if (addsOn && isAddDeclared(s) && !isReversal(s))
				{
					decideAdd(s, d[i], mop, book, mult, m_ddStage, ref committed, ref heat, clHeat, ref total, m_clusterId[i], capDollar);
					continue;
				}
				double rw1 = _PortRiskCap.Rw(s.rDollar, s.rDollarW);   // widened $/contract; NaN/inf/closer-than-structural ⇒ structural
				if (!double.IsNaN(s.rDollarW) && !double.IsInfinity(s.rDollarW) && s.rDollarW < s.rDollar && m_rwWarned.Add(s.index))
					journal?.Invoke($"PORT Warning: {s.id}#{s.index} pm.R$w {s.rDollarW} < pm.R$ {s.rDollar} (bad publisher) - using pm.R$ (warned once)");
				if (mult <= 0) { skip(d[i], s, m_dayStopped ? "daily stop" : "dd throttle", $"mult({mult}) risk ${rw1 * Math.Max(0, s.qtyCode):0.00}/qtyCode total ${total:0.00} cap ${capDollar:0.00}"); continue; }
				string tw; double sm = throttle(s, out tw); KillTracker tk = tracker(s.index);
				if (sm <= 0)
				{
					skip(d[i], s, tw, tw == "session stop"
						? $"losses({tk.sessLosses}) >= {config.stratDailyLosses} on {tk.sessDay:yyyy-MM-dd} risk ${rw1 * Math.Max(0, s.qtyCode):0.00}/qtyCode budget ${tradeCap:0.00}"
						: $"PORT observe: week R {tk.weekR:0.00} <= {config.weeklyObserveR}R risk ${rw1 * Math.Max(0, s.qtyCode):0.00}/qtyCode budget ${tradeCap:0.00}");
					continue;
				}
				double m = mult * sm;   // approved throttles only (ddSteps x weekly halve); caps below never resize
				bool rv = isReversal(s);
				double rel = rv && s.riskOpen > 0 ? s.riskOpen : 0;   // reversal: the closing leg's open risk is released
				if (!rv && open >= config.maxPositions) { skip(d[i], s, "maxPositions", $"open({open}) >= maxPositions({config.maxPositions}) total ${total:0.00} cap ${capDollar:0.00}"); continue; }
				if (config.sizing == EPortSizing.CodeSize && m < 1)
				{   // T-P13: EntryContracts -1 cannot be scaled
					skip(d[i], s, "throttle under CodeSize", $"mult {m:0.###} (dd {mult:0.###} x {(tw ?? "none")} {sm:0.###}) qtyCode {s.qtyCode} risk ${rw1 * Math.Max(0, s.qtyCode):0.00} budget ${tradeCap:0.00}");
					continue;
				}
				int q;
				int nq;   // contracts whose risk is checked; never changed by any cap below (skip only)
				double unit = double.NaN, ownCommit = 0; string allowNote = null;
				if (mop)
				{   // rev 2.9 §5.3a / §5.3b: n = min(qtyCode, nBook, nAlloc); reduce or deny, never raise, never forced to 1
					if (s.qtyCode <= 0) { skip(d[i], s, "no qtyCode", $"qtyCode({s.qtyCode}) risk unknown cap ${tradeCap:0.00}"); continue; }
					unit = _PortArm.UnitCostOrNaN(s.unitCost);
					if (double.IsNaN(unit)) { skip(d[i], s, "no unitCost", $"pm.unitCost({s.unitCost}) qtyCode({s.qtyCode}) committed ${committed:0.00} book ${book:0.00}"); continue; }
					ownCommit = rv ? commitmentOf(s.index) : 0;   // reversal: its closing leg's commitment is released, like its open risk (rev 2.5)
					// Every equity-dependent cap is computed here from THIS step's book (#160 Q1, Ettienne 2026-11-30): the MM runs after all
					// strategies (Check 7 L1) and reads their same-step pm.pnl by reference (L6 sameRef), so book is current, not last step's.
					int nBook = _PortMath.BookSize(config, m, book, s.rDollar);
					double pct = _PortArm.AllocPctOrNaN(s.allocPct);
					if (double.IsNaN(pct) && m_allocWarned.Add(s.index))
						journal?.Invoke($"PORT Info: {s.id}#{s.index} no pm.allocPct - its allocation is capped by the book remainder only (noted once)");
					int nCeil = _PortMath.CeilingSize(pct, book, unit);   // own ceiling: AllocationPct x current book (§5.3b item 1)
					int nRem = _PortMath.AllocSize(book, committed - ownCommit, unit);   // first come, first served remainder
					int nAlloc = Math.Min(nCeil, nRem);
					if (nRem < config.minContracts) { skipLine(d[i], s, "book allocation", AllocationSkipLine(s.id, s.index, book, committed - ownCommit, unit)); continue; }
					if (nCeil < config.minContracts) { skipLine(d[i], s, "allocation ceiling", CeilingSkipLine(s.id, s.index, pct, book, unit)); continue; }
					q = Math.Min(s.qtyCode, Math.Min(nBook, nAlloc));
					if (q < config.minContracts) { skip(d[i], s, "size < minContracts", $"proposed({s.qtyCode}) book({nBook}) alloc({nAlloc}) n({q}) mult {m:0.###} R$ {s.rDollar}"); continue; }
					string bind = q == s.qtyCode ? "Proposal" : q == nBook ? "Book" : q == nCeil && nCeil < nRem ? "Allocation" : "BookAllocation";
					string ceilTxt = double.IsNaN(pct) ? "none" : $"{pct * 100:0.##}% = {nCeil}";
					allowNote = $"proposed({s.qtyCode}) book({nBook}) alloc({nAlloc}) n({q}) bind({bind}) ceiling({ceilTxt}) remaining({nRem}) unit ${unit:0.00} committed ${committed - ownCommit:0.00} of book ${book:0.00}";
					nq = q;
				}
				else
				{
					q = _PortMath.Size(config, m, book, s.rDollar, s.qtyCode, s.vol, Math.Max(1, active.Length), idm);
					if (q == -1)
					{   // CodeSize: the strategy's own qty
						if (s.qtyCode <= 0) { skip(d[i], s, "no qtyCode", $"qtyCode({s.qtyCode}) risk unknown cap ${tradeCap:0.00}"); continue; }
						nq = s.qtyCode;
					}
					else
					{
						if (q < config.minContracts) { skip(d[i], s, "size < minContracts", $"q({q}) risk ${q * rw1:0.00} total ${total:0.00} cap ${capDollar:0.00}"); continue; }
						nq = q;
					}
				}
				int c = m_clusterId[i];
				double r = nq * rw1;   // WIDENED risk for every check (spec §5.2)
				if (r > tradeCap + 1e-9) { skip(d[i], s, "per-trade budget", $"widened risk ${r:0.00} (n {nq} x Rw {rw1:0.00}) > budget ${tradeCap:0.00} ({config.maxTradeRisk:P2} of book)"); continue; }
				double hb = heat - rel, cb = clHeat[c] - rel, tb = total - rel;   // reversal: caps see the book without the closing leg
				string relTxt = rv ? $" released ${rel:0.00}" : "";
				if (hb + r > heatCapD + 1e-9) { skip(d[i], s, "heat cap", $"risk ${r:0.00} (n {nq}) heat ${hb:0.00}{relTxt} room ${Math.Max(0, heatCapD - hb):0.00} cap ${heatCapD:0.00}"); continue; }
				int clN; clCount.TryGetValue(c, out clN);
				int clOthers = rv ? Math.Max(0, clN - 1) : clN;   // a reversal does not occupy its cluster by its own closing leg
				bool occupied = clOthers > 0 || cb > 1e-9;   // P2 (c): a lone entry in an empty cluster is not checked against clusterCap
				if (occupied && cb + r > clusterCapD + 1e-9) { skip(d[i], s, "cluster cap", $"risk ${r:0.00} (n {nq}) cluster ${cb:0.00}{relTxt} room ${Math.Max(0, clusterCapD - cb):0.00} cap ${clusterCapD:0.00}"); continue; }
				if (_PortRiskCap.Breaks(tb, r, capDollar)) { skip(d[i], s, "total risk cap", $"risk ${r:0.00} total ${tb:0.00}{relTxt} cap ${capDollar:0.00}"); continue; }
				heat = hb + r; clHeat[c] = cb + r; total = tb + r; if (!rv) clCount[c] = clN + 1;
				if (rv) journal?.Invoke($"PORT Info: reversal {s.id}#{s.index} {(s.position > 0 ? "long->short" : "short->long")} allowed: pos {s.position} n {nq} risk ${r:0.00} released ${rel:0.00} heat ${heat:0.00} cap ${heatCapD:0.00} total ${total:0.00} cap ${capDollar:0.00}");
				if (config.fillCheckEvals > 0) notePending(s, nq, r);
				if (mop)
				{
					committed += nq * unit - ownCommit;   // §5.3b item 3: entries allowed earlier in the same step count
					string line = $"PORT Info: allow {s.id}#{s.index} {allowNote}", last;
					if (!m_allowLogged.TryGetValue(s.index, out last) || last != line) { m_allowLogged[s.index] = line; journal?.Invoke(line); }
				}
				d[i].allowEntries = true; d[i].allowLong = s.side > 0; d[i].allowShort = s.side < 0; d[i].entryContracts = q; d[i].reason = "allowed";
				if (addsOn) { m_approvedInitialN[s.index] = nq; m_approvedInitialQty[s.index] = s.qtyCode; }   // §4 ScaleWithInitial remembers the initial entry
				if (!rv) open++;   // a reversal replaces its position, it does not add one
			}
			Heat = book > 0 ? heat / book : double.NaN;
			foreach (int k in new List<int>(m_skipLogged.Keys)) if (!m_skippedNow.Contains(k)) m_skipLogged.Remove(k);   // cleared -> re-log next time
			foreach (int k in new List<int>(m_allowLogged.Keys)) if (!indexAllowed(d, k)) m_allowLogged.Remove(k);   // re-log on the next allow
			TotalRisk = total;

			for (int i = 0; i < n; i++)
			{
				var s = v[i];
				d[i].status = StatusLine(s.state, d[i].allowEntries ? d[i].entryContracts.ToString() : "-", mult, m_clusterId[i], d[i].reason, configFallback);
				string addSt; if (addsOn && m_addStatus.TryGetValue(s.index, out addSt) && isAddDeclared(s)) d[i].status += addSt;
			}
			m_lastBook = book;
			return d;
		}

		private static bool indexAllowed(PortDecision[] d, int index) { foreach (var x in d) if (x.index == index) return x.allowEntries; return false; }

		private int[] activeIdx(IList<PortStratView> v)
		{
			var a = new List<int>(); for (int i = 0; i < v.Count; i++) if (v[i].publishes && !tracker(v[i].index).killed) a.Add(i); return a.ToArray();
		}

		private KillTracker tracker(int index) { KillTracker k; if (!m_kill.TryGetValue(index, out k)) { k = new KillTracker(); m_kill[index] = k; } return k; }

		private void newDay(DateTime day, double book)
		{
			if (day == m_day) return;
			if (m_day != DateTime.MinValue && !double.IsNaN(m_lastBook))
			{
				if (m_dayOpenBook > 0) m_bookRet = m_bookRet.Append(m_day, m_lastBook / m_dayOpenBook - 1);
				m_dailyCloses.Add(m_lastBook); if (m_dailyCloses.Count > config.ddRecoverHighDays) m_dailyCloses.RemoveAt(0);
			}
			m_day = day; m_dayOpenBook = double.IsNaN(m_lastBook) ? book : m_lastBook; m_dayStopped = m_dayFlattened = false;
		}

		/// <summary>Stage rises immediately; falls to the dd-implied stage only at a new ddRecoverHighDays high or when dd is below half the current step.</summary>
		private void updateDdStage()
		{
			int implied = _PortMath.DdStage(config.ddSteps, Drawdown);
			if (implied > m_ddStage) { m_ddStage = implied; journal?.Invoke($"PORT drawdown {Drawdown:P1} -> stage {m_ddStage} mult {config.ddSteps[m_ddStage - 1].mult}"); return; }
			if (implied == m_ddStage || m_ddStage == 0) return;
			bool newHigh = m_dailyCloses.Count > 0 && Book >= max(m_dailyCloses);
			bool halfStep = Drawdown < config.ddSteps[m_ddStage - 1].dd / 2;
			if (newHigh || halfStep) { m_ddStage = implied; journal?.Invoke($"PORT drawdown recovered ({(newHigh ? "new high" : "dd < half step")}) dd {Drawdown:P1} -> stage {m_ddStage}"); }
		}

		private static double max(List<double> a) { double m = double.MinValue; foreach (var x in a) if (x > m) m = x; return m; }

		/// <summary>Closed-trade R per strategy: on position open remember pnl and initial risk (R$ x |position|); on flat, R = dPnl / risk.</summary>
		private void updateKills(IList<PortStratView> v, DateTime bookDay)
		{
			foreach (var s in v)
			{
				if (!s.publishes) continue;
				KillTracker k = tracker(s.index);
				if (s.day == DateTime.MinValue && s.position != k.lastPos)   // warn when 4a/4b actually key a trade on the book day
				{
					if (m_noDayWarned == null) m_noDayWarned = new HashSet<int>();
					if (m_noDayWarned.Add(s.index)) journal?.Invoke($"PORT Warning {s.id}#{s.index}: no pm.day, 4a/4b use book day (warned once)");
				}
				DateTime sd = (s.day != DateTime.MinValue ? s.day : bookDay).Date;
				if (sd != k.sessDay) { k.sessDay = sd; k.sessLosses = 0; }   // 4a resets on the strategy's own new session
				DateTime wk = IsoWeek(sd);
				if (wk != k.week) { k.week = wk; k.weekR = 0; }               // 4b halve and observe both clear on a new ISO week
				bool flip = k.lastPos != 0 && s.position != 0 && Math.Sign(k.lastPos) != Math.Sign(s.position);   // reversal = close + open
				int addPrev = k.lastPos;
				if (k.lastPos != 0 && (s.position == 0 || flip))
				{
					if (k.riskAtOpen > 0)
					{
						double rr0 = (s.pnl - k.pnlAtOpen) / k.riskAtOpen, origR; bool reb;
						double rr = closeTradeR(s, rr0, out origR, out reb);
						closed(s, k, rr, reb ? $" (original {origR:0.00})" : "");
					}
					else journal?.Invoke($"PORT kill-R missing {s.id}#{s.index}: trade opened without pm.R$, not recorded");
				}
				if (s.position != 0 && (k.lastPos == 0 || flip))
				{
					k.pnlAtOpen = s.pnl;
					k.riskAtOpen = s.rDollar > 0 ? s.rDollar * Math.Abs((double)s.position) : double.NaN;
				}
				addPositionStep(s, addPrev);
				k.lastPos = s.position;
			}
		}

		private HashSet<int> m_noDayWarned;   // lazy: strategies warned once for missing pm.day

		private void closed(PortStratView s, KillTracker k, double rr, string origTxt = "")
		{
			if (double.IsNaN(rr) || double.IsInfinity(rr)) return;
			k.r.Enqueue(rr); while (k.r.Count > config.stratKillTrades) k.r.Dequeue();
			double sum = 0; foreach (var x in k.r) sum += x;
			if (!k.killed && sum <= config.stratKillR) { k.killed = true; k.reason = $"cumulative {sum:0.0}R over last {k.r.Count} trades <= {config.stratKillR}R"; journal?.Invoke($"PORT kill {s.id}#{s.index}: {k.reason}{origTxt}"); }
			if (rr < -config.scratchR) k.sessLosses++;   // |R| <= scratchR is a scratch
			double before = k.weekR; k.weekR += rr;
			if (k.sessLosses == config.stratDailyLosses && rr < -config.scratchR) journal?.Invoke($"PORT session stop {s.id}#{s.index}: {k.sessLosses} losses on {k.sessDay:yyyy-MM-dd}, entries denied for the session{origTxt}");
			if (before > config.weeklyObserveR && k.weekR <= config.weeklyObserveR) journal?.Invoke($"PORT weekly observe {s.id}#{s.index}: week R {k.weekR:0.00} <= {config.weeklyObserveR}R, observe only until next ISO week{origTxt}");
			else if (before > config.weeklyHalveR && k.weekR <= config.weeklyHalveR) journal?.Invoke($"PORT weekly halve {s.id}#{s.index}: week R {k.weekR:0.00} <= {config.weeklyHalveR}R, size x{config.weeklyHalveMult} until next ISO week{origTxt}");
		}

		/// <summary>Monday of the ISO week of a trading day; a Sunday (evening ETH) key belongs to the following Monday's week.</summary>
		public static DateTime IsoWeek(DateTime d)
		{
			d = d.Date; if (d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1);
			return d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
		}

		/// <summary>Per-strategy throttle multiplier (§5.2 gates 3–5) and its reason: 0 = session stop / weekly observe, weeklyHalveMult, or 1.</summary>
		private double throttle(PortStratView s, out string why)
		{
			why = null; KillTracker k = tracker(s.index);
			if (k.sessLosses >= config.stratDailyLosses) { why = "session stop"; return 0; }
			if (k.weekR <= config.weeklyObserveR) { why = "weekly observe"; return 0; }
			if (k.weekR <= config.weeklyHalveR) { why = "weekly halve"; return config.weeklyHalveMult; }
			return 1;
		}

		private void updateClusters(DateTime day, IList<PortStratView> v)
		{
			int n = v.Count;
			if (n == m_rhoN && day == m_rhoDay && m_clusterId != null) return;
			m_rhoN = n; m_rhoDay = day;
			m_seeds = new string[n]; for (int i = 0; i < n; i++) m_seeds[i] = v[i].cluster ?? "";
			m_rho = new double[n, n];
			var bm = m_bookRet.ToMap(); double sd = 0, mean = 0; int bc = m_bookRet.Count;
			if (bc > 1) { for (int i = 0; i < bc; i++) mean += m_bookRet.Value(i); mean /= bc; for (int i = 0; i < bc; i++) sd += Math.Pow(m_bookRet.Value(i) - mean, 2); sd = Math.Sqrt(sd / bc); }
			Func<DateTime, bool> stressed = dd => { double r; return sd > 0 && bm.TryGetValue(dd, out r) && r < mean - sd; };
			for (int i = 0; i < n; i++)
			{
				m_rho[i, i] = 1;
				for (int j = i + 1; j < n; j++)
				{
					_PortReturns a = pick(v[i]), b = pick(v[j]);
					double r = _PortMath.Pearson(a, b, config.rhoWin, config.rhoMinDays);
					double rs = _PortMath.Pearson(a, b, config.rhoWin, 10, stressed);
					double m = double.IsNaN(rs) ? r : (double.IsNaN(r) ? rs : Math.Max(r, rs));
					m_rho[i, j] = m_rho[j, i] = m;
				}
			}
			m_clusterId = _PortMath.Clusters(m_seeds, m_rho, config.rhoMerge);
		}

		private DateTime m_advDay = DateTime.MinValue;

		/// <summary>Live = in liveIds (null = all), valid pm.ver, not stale, not paused/killed, not in weekly observe (spec §5.1a).</summary>
		private bool live(PortStratView s)
		{
			if (!s.publishes || s.stale || s.paused) return false;
			KillTracker k; if (m_kill.TryGetValue(s.index, out k) && (k.killed || k.weekR <= config.weeklyObserveR)) return false;
			if (config.liveIds != null && Array.IndexOf(config.liveIds, s.id) < 0) return false;
			return true;
		}

		private void advisory(DateTime day, IList<PortStratView> v)
		{
			if (day == m_advDay) return;   // daily, after the merge
			m_advDay = day;
			int u, u3, unk; List<int> picked;
			Counts(v.Count, i => live(v[i]), m_clusterId, m_seeds, m_rho, out u, out u3, out unk, out picked);
			Uncorr = u; Uncorr03 = u3;
			var ids = new List<string>(picked.Count); foreach (int i in picked) ids.Add(v[i].id);
			journal?.Invoke(AdvisoryLine(config.profile, config.rhoMerge, u, u3, unk, ids));
		}

		/// <summary>The daily advisory journal line; "eligible" only when uncorr ≥ 3 AND uncorr03 ≥ 3 (P9). Never switches anything.</summary>
		public static string AdvisoryLine(EPortProfile profile, double rhoMerge, int u, int u3, int unknownPairs = 0, IList<string> picked = null)
		{
			bool ok = u >= 3 && u3 >= 3;
			string unk = unknownPairs > 0 ? $", ρ unknown for {unknownPairs} pair(s) (counted as correlated until rhoMinDays)" : "";
			string ids = picked != null ? $" [{string.Join(",", picked)}]" : "";
			return $"PORT advisory: uncorr={u} (ρ≥{rhoMerge} clusters), uncorr03={u3}{ids} (greedy ρ<0.3{unk}) - scaled-book {(ok ? "eligible" : "not eligible")} when uncorr≥3 and uncorr03≥3; switch manually (profile {profile})";
		}

		/// <summary>uncorr = distinct merged clusters with ≥ 1 live strategy; uncorr03 = greedy (table order) set of live strategies with
		/// pairwise ρ &lt; 0.3 (NaN ρ = unknown ⇒ correlated; same pm.cluster seed ⇒ ρ 1).</summary>
		public static void Counts(int n, Func<int, bool> isLive, int[] clusterId, string[] seeds, double[,] rho, out int uncorr, out int uncorr03)
		{ int unk; List<int> picked; Counts(n, isLive, clusterId, seeds, rho, out uncorr, out uncorr03, out unk, out picked); }

		/// <summary>As Counts; unknownPairs = ALL live pairs (different pm.cluster seeds) whose ρ is NaN, not only pairs involving the picked set;
		/// picked = the greedy set (indices, table order).</summary>
		public static void Counts(int n, Func<int, bool> isLive, int[] clusterId, string[] seeds, double[,] rho, out int uncorr, out int uncorr03, out int unknownPairs, out List<int> picked)
		{
			unknownPairs = 0; var lv = new List<int>();
			var cl = new HashSet<int>(); var pick = new List<int>();
			for (int i = 0; i < n; i++)
			{
				if (!isLive(i)) continue;
				foreach (int j in lv) if (!(seeds != null && !string.IsNullOrEmpty(seeds[i]) && seeds[i] == seeds[j]) && (rho == null || double.IsNaN(rho[i, j]))) unknownPairs++;
				lv.Add(i);
				cl.Add(clusterId != null && i < clusterId.Length ? clusterId[i] : i);
				bool ok = true;
				foreach (int j in pick)
				{
					bool seed = seeds != null && !string.IsNullOrEmpty(seeds[i]) && seeds[i] == seeds[j];
					double x = rho != null ? rho[i, j] : double.NaN;
					if (seed || double.IsNaN(x) || x >= 0.3) { ok = false; break; }
				}
				if (ok) pick.Add(i);
			}
			uncorr = cl.Count; uncorr03 = pick.Count; picked = pick;
		}

		/// <summary>Strategy returns when it has >= rhoMinDays of them, else the underlying's (spec §5.5).</summary>
		private _PortReturns pick(PortStratView s) { return s.ret != null && s.ret.Count >= config.rhoMinDays ? s.ret : s.uRet; }
	}
}
