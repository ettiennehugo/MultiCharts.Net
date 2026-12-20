using ATCenterProxy.interop;
using PowerLanguage.Function;
using System;
using System.Collections.Generic;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// M-PORT money-management signal for Portfolio Trader (specs/m-port-spec.md §5). Apply it as the portfolio's Money Management
	/// signal. Each calculation it denies entries for every strategy, then re-allows and sizes the chosen ones (EntryContracts is
	/// always set explicitly: RiskParity size, or -1 = code size), applies the Starter profile (1.5% heat, 0.75% per occupied correlation
	/// cluster, 2 positions, drawdown throttles 3/6/10%; _PortfolioRiskManager_ScaledBook: 4% / 2% / 6 / 5/10/15%), a daily loss stop (-2% deny, -3% flatten), per-strategy session and weekly throttles (stratDailyLosses losses in a session
	/// = session stop; weekly closed-trade R <= weeklyHalveR (-3) halves size, <= weeklyObserveR (-6) = observe only) and per-strategy
	/// kill switches (ForceClosePosition, then Paused once flat). It never blocks exits. Logic lives in _PortMM (_PortMM.Function.CS, unit-tested off-MC).
	/// One [Input] (Ettienne, 2026-10-31): TotalRiskCapPct = outer ceiling on the combined widened open risk of all strategies,
	/// fraction of book, (0, 1], default 0.1 (10%; 0-to-1 rule, Ettienne 2026-12-09). Rev 2.9 (M-PORT §5.3b item 6, Ettienne 2026-11-30): TieBreakSeed = seed of the same-step tie
	/// order under sizing MinOfProposed (default 1; same seed = same order on a rerun). Everything else: subclass and override Config.
	/// </summary>
	public class _PortfolioRiskManager : PortfolioSignalObject
	{
		private _PortMM m_mm;
		private bool m_runLogged, m_currencyLogged;
		private readonly HashSet<string> m_logged = new HashSet<string>();
		private readonly BookPublishLog m_bookLog = new BookPublishLog();   // P7: the per-step pm.book Info line (on change + first publish)

		/// <summary>Total open-risk cap, fraction of book (0, 1], default 0.1 (10%): a new entry whose widened risk would push the combined total
		/// over it is skipped (never size-cut). Applies on top of heatCap; the tighter binds. Invalid values: warning, then default/clamp.</summary>
		[Input] public double TotalRiskCapPct { get; set; }

		/// <summary>Rev 2.9 (§5.3b item 6): seed for breaking a tie between entries that arm on the same step under sizing MinOfProposed
		/// (deterministic _Rng, never System.Random). Default 1; a rerun with the same seed gives the same order. Unused by other sizing modes.</summary>
		[Input] public int TieBreakSeed { get; set; }

		/// <summary>Add legs (specs/m-port-add-legs-spec.md rev 2.10): Refuse (default) = behaviour before rev 2.10, same-direction adds refused;
		/// AllowWithinCap = an add is approved only if the position's risk after the add fits every cap. Under RiskParity/VolTarget/CodeSize
		/// a failing cap skips the add; under MinOfProposed the add is first sized down to fit (min(proposed, nBookRem, nAllocAdd)).</summary>
		[Input] public EAddPolicy AddPolicy { get; set; }

		/// <summary>Cluster risk cap as a fraction of book (0 to 1). 0 (default) = use the profile / Config / JSON clusterCap; &gt; 0 overrides it.
		/// A value above the heat cap raises the heat cap to match; above the total risk cap it raises the total cap to match.
		/// Applies to new entries and to add legs alike.</summary>
		[Input] public double ClusterCapPct { get; set; }

		public _PortfolioRiskManager(object _ctx) : base(_ctx) { TotalRiskCapPct = _PortRiskCap.DefaultPct; TieBreakSeed = 1; AddPolicy = EAddPolicy.Refuse; ClusterCapPct = 0; }

		/// <summary>Risk profile (spec §5.1a). Starter here; _PortfolioRiskManager_ScaledBook overrides. Switching is manual only.</summary>
		protected virtual EPortProfile Profile { get { return EPortProfile.Starter; } }

		/// <summary>Effective configuration (code defaults of Profile). Override in a subclass to change fields.</summary>
		protected virtual PortMmConfig Config { get { return PortMmConfig.ForProfile(Profile); } }

		/// <summary>
		/// Optional JSON file that overrides Config field by field (spec §5.1; example samples/PortMmConfig.example.json).
		/// Null/empty (default) = Config as is. Override in a subclass. A bad field value logs a Warning and keeps that field's
		/// default; a rejected file logs a Warning and uses ForProfile(Profile) (config=fallback); a missing/unreadable file, or a
		/// ConfigPath that throws, logs a Warning and uses the code Config (config=fallback; rev 2.7). The signal never throws because of the file.
		/// #160: return the configured path EVEN WHEN THE FILE IS MISSING - null/empty means "no file intended" (config=ok, silent), so a
		/// subclass that returns null for a missing file hides the problem. The Warning names the resolved absolute path. For a file under
		/// the user's Documents use MyDocumentsPath (on a OneDrive PC that is OneDrive\Documents).
		/// </summary>
		protected virtual string ConfigPath { get { return null; } }

		/// <summary>#160: a path under the Windows Documents known folder (System.Environment.SpecialFolder.MyDocuments), for ConfigPath overrides.</summary>
		protected static string MyDocumentsPath(params string[] parts)
		{
			string p = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
			foreach (string x in parts) p = System.IO.Path.Combine(p, x);
			return p;
		}

		protected override void StartCalc()
		{
			var warnings = new List<string>(); var info = new List<string>();
			EPortProfile prof = Profile;
			PortMmConfig code = null;
			try { code = Config; } catch (Exception ex) { warnings.Add($"PortMmConfig: Config failed ({ex.Message})"); }
			string path = null, pathError = null;
			try { path = ConfigPath; } catch (Exception ex) { pathError = $"{ex.GetType().Name}: {ex.Message}"; }   // Resolve logs the one Warning
			PortMmConfig cfg; bool fb;
			try { cfg = PortMmConfigLoader.Resolve(code, prof, path, pathError, warnings, info, out fb); }
			catch (Exception ex) { warnings.Add($"PortMmConfig: load failed ({ex.GetType().Name}: {ex.Message}), using ForProfile({prof})"); cfg = PortMmConfig.ForProfile(prof); fb = true; }
			m_fallback = fb;
			foreach (string w in warnings) Output.WriteLine("PORT Warning: " + w);
			foreach (string i in info) Output.WriteLine("PORT Info: " + i);
			string capWarn;
			cfg = cfg.Copy(); cfg.totalRiskCap = _PortRiskCap.Fraction(TotalRiskCapPct, out capWarn);
			cfg.tieBreakSeed = TieBreakSeed;
			if (capWarn != null) Output.WriteLine("PORT Warning: " + capWarn);
			cfg.addPolicy = AddPolicy;   // add legs rev 2.10: set only from the Input
			// ClusterCapPct override (add legs §7)
			string clSrc = "profile", heatSrc = "profile", totalSrc = "input";
			if (ClusterCapPct > 0 && ClusterCapPct <= 1)
			{
				cfg.clusterCap = ClusterCapPct; clSrc = "input";
				if (cfg.clusterCap > cfg.heatCap)
				{
					double old = cfg.heatCap; cfg.heatCap = cfg.clusterCap; heatSrc = "raised-to-clusterCap";
					Output.WriteLine($"PORT Info: heatCap raised from {old} to {cfg.heatCap} to match ClusterCapPct({ClusterCapPct})");
				}
				if (cfg.clusterCap > cfg.totalRiskCap)
				{
					double old = cfg.totalRiskCap; cfg.totalRiskCap = cfg.clusterCap; totalSrc = "raised-to-clusterCap";
					Output.WriteLine($"PORT Info: TotalRiskCapPct raised from {old} to {cfg.totalRiskCap} to match ClusterCapPct({ClusterCapPct})");
				}
			}
			else if (ClusterCapPct != 0)
				Output.WriteLine($"PORT Warning: ClusterCapPct({ClusterCapPct}) out of range (0 < pct <= 1): using the profile value {cfg.clusterCap}");
			Output.WriteLine($"PORT config clusterCap={cfg.clusterCap} source={clSrc} heatCap={cfg.heatCap} source={heatSrc} totalRiskCap={cfg.totalRiskCap} source={totalSrc}");
			m_mm = new _PortMM { config = cfg, configFallback = fb };
			m_mm.journal = s => Output.WriteLine(s);
			m_runLogged = m_currencyLogged = false; m_logged.Clear();
		}

		private bool m_fallback;

		protected override void StopCalc()
		{   // rev 2.9 §5.3c item 6: once per strategy, a publisher that never armed (or a strategy that never published pm.ver) trades nothing with the MM
			if (m_mm != null) foreach (string w in m_mm.StopCalcLines()) Output.WriteLine(w);
			m_mm = null;
		}

		protected override void CalcBar()
		{
			if (m_mm == null || Environment.ApplicationCode != EApplicationCode.Portfolio) return;
			int n = PortfolioStrategies.Count;
			if (n == 0) return;
			var views = new List<PortStratView>(n);
			DateTime day = DateTime.MinValue;
			double initialCapital = double.NaN;
			for (int i = 0; i < n; i++)
			{
				IPortfolioStrategy ps = PortfolioStrategies[i];
				views.Add(view(ps, ref day));
				if (double.IsNaN(initialCapital) && ps.Signals != null && ps.Signals.Length > 0) initialCapital = ps.Signals[0].InitialCapital;
			}
			if (day == DateTime.MinValue) for (int i = 0; i < n && day == DateTime.MinValue; i++) { IStrategy sg = PortfolioStrategies[i].Signals != null && PortfolioStrategies[i].Signals.Length > 0 ? PortfolioStrategies[i].Signals[0] : null; if (sg != null) day = sg.Bars.Time[0].Date; }
			if (day == DateTime.MinValue) return;
			bool usd = PortfolioCurrency == MTPA_MCSymbolCurrency.eMTPA_MCSC_USD;
			if (!usd && !m_currencyLogged) { m_currencyLogged = true; Output.WriteLine($"PORT portfolio currency {PortfolioCurrency} is not USD: all entries denied"); }
			if (!m_runLogged)
			{
				m_runLogged = true;
				Output.WriteLine($"PORT RUN strategies({n}) initialCapital({initialCapital}) currency({PortfolioCurrency}) signal({GetType().Name}) config={(m_fallback ? "fallback" : "ok")} {m_mm.config}");
			}

			PortDecision[] d = m_mm.Decide(day, double.IsNaN(initialCapital) ? 0 : initialCapital, usd, views);

			CommonPortfolioData[_PortKeys.Mult] = m_mm.Mult;
			CommonPortfolioData[_PortKeys.Heat] = m_mm.Heat;
			CommonPortfolioData[_PortKeys.Dd] = m_mm.Drawdown;
			CommonPortfolioData[_PortKeys.Rho] = m_mm.Rho;
			CommonPortfolioData[_PortKeys.Profile] = m_mm.config.profile.ToString();
			CommonPortfolioData[_PortKeys.Uncorr] = m_mm.Uncorr;
			CommonPortfolioData[_PortKeys.Uncorr03] = m_mm.Uncorr03;
			CommonPortfolioData[_PortKeys.Book] = m_mm.Book;   // #159 (Ettienne 2026-12-07 item 8): the shared sizer's equity in Portfolio Trader
			DateTime stepBar = DateTime.MinValue; for (int i = 0; i < n; i++) if (views[i].stamp > stepBar) stepBar = views[i].stamp;   // P7: the latest publisher bar time (pm.stamp) seen on this step
			string bookLine = m_bookLog.Next(m_mm.Book, m_mm.Step, stepBar);
			if (bookLine != null) Output.WriteLine(bookLine);

			for (int i = 0; i < n; i++)
			{
				IPortfolioStrategy ps = PortfolioStrategies[i];
				PortDecision x = d[i];
				ps.AllowEntries = x.allowEntries;
				ps.AllowEntriesLong = x.allowEntries && x.allowLong;
				ps.AllowEntriesShort = x.allowEntries && x.allowShort;
				ps.EntryContracts = x.entryContracts;   // always explicit and never 0: Check 7 L2 (2026-11-10) the default is -1 (code size) and 0 blocks every entry
				if (x.forceClose) ps.ForceClosePosition();
				if (x.pause && !ps.Paused) { ps.Paused = true; Output.WriteLine($"PORT paused {views[i].id}#{ps.MyIndex} (flat)"); }
				ps.Status = x.status;
				if (x.forceClose) logOnce($"fc|{ps.MyIndex}|{day:yyyyMMdd}|{x.reason}", $"PORT ForceClosePosition {views[i].id}#{ps.MyIndex} on {day:yyyy-MM-dd}: {x.reason}");
			}
		}

		private void logOnce(string key, string msg) { if (m_logged.Add(key)) Output.WriteLine(msg); }

		private PortStratView view(IPortfolioStrategy ps, ref DateTime day)
		{
			var v = new PortStratView { index = ps.MyIndex, paused = ps.Paused };
			IPortfolioData pd = ps.PortfolioData;
			IStrategy sig = ps.Signals != null && ps.Signals.Length > 0 ? ps.Signals[0] : null;
			if (sig != null)
			{
				v.position = sig.PositionSide;   // sign only; replaced by pm.pos when published
				v.currencyOk = sig.StrategyCurrencyCode == MTPA_MCSymbolCurrency.eMTPA_MCSC_USD;
			}
			if (!_PortView.Read(v, k => get(pd, k), ref day)) { v.id = sig != null ? sig.Name : "#" + ps.MyIndex; return v; }   // MC-free key parsing (_PortMM.Function.CS)
			if (v.stale) return v;   // no pm.stamp
			if (sig != null)
			{
				IInstrument b = sig.Bars;
				int back = Math.Min(m_mm.config.staleBars, Math.Max(0, b.CurrentBar - 1));
				v.stale = v.stamp < b.Time[back];
			}
			return v;
		}

		private static object get(IPortfolioData pd, string key) { return pd != null && pd.ContainsKey(key) ? pd[key] : null; }
	}
}
