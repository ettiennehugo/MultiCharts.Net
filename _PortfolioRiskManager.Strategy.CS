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
	/// % of book, (0, 100], default 10. Rev 2.9 (M-PORT §5.3b item 6, Ettienne 2026-11-30): TieBreakSeed = seed of the same-step tie
	/// order under sizing MinOfProposed (default 1; same seed = same order on a rerun). Everything else: subclass and override Config.
	/// </summary>
	public class _PortfolioRiskManager : PortfolioSignalObject
	{
		private _PortMM m_mm;
		private bool m_runLogged, m_currencyLogged;
		private readonly HashSet<string> m_logged = new HashSet<string>();

		/// <summary>Total open-risk cap, % of book (0, 100], default 10: a new entry whose widened risk would push the combined total
		/// over it is skipped (never size-cut). Applies on top of heatCap; the tighter binds. Invalid values: warning, then default/clamp.</summary>
		[Input] public double TotalRiskCapPct { get; set; }

		/// <summary>Rev 2.9 (§5.3b item 6): seed for breaking a tie between entries that arm on the same step under sizing MinOfProposed
		/// (deterministic _Rng, never System.Random). Default 1; a rerun with the same seed gives the same order. Unused by other sizing modes.</summary>
		[Input] public int TieBreakSeed { get; set; }

		public _PortfolioRiskManager(object _ctx) : base(_ctx) { TotalRiskCapPct = _PortRiskCap.DefaultPct; TieBreakSeed = 1; }

		/// <summary>Risk profile (spec §5.1a). Starter here; _PortfolioRiskManager_ScaledBook overrides. Switching is manual only.</summary>
		protected virtual EPortProfile Profile { get { return EPortProfile.Starter; } }

		/// <summary>Effective configuration (code defaults of Profile). Override in a subclass to change fields.</summary>
		protected virtual PortMmConfig Config { get { return PortMmConfig.ForProfile(Profile); } }

		/// <summary>
		/// Optional JSON file that overrides Config field by field (spec §5.1; example samples/PortMmConfig.example.json).
		/// Null/empty (default) = Config as is. Override in a subclass. A bad field value logs a Warning and keeps that field's
		/// default; a rejected file logs a Warning and uses ForProfile(Profile) (config=fallback); a missing/unreadable file, or a
		/// ConfigPath that throws, logs a Warning and uses the code Config (config=fallback; rev 2.7). The signal never throws because of the file.
		/// </summary>
		protected virtual string ConfigPath { get { return null; } }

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
			m_mm = new _PortMM { config = cfg, configFallback = fb };
			m_mm.journal = s => Output.WriteLine(s);
			m_runLogged = m_currencyLogged = false; m_logged.Clear();
		}

		private bool m_fallback;

		protected override void StopCalc()
		{   // rev 2.9 §5.3c item 6: once per strategy, a publisher that never armed trades nothing with the MM
			if (m_mm != null && m_mm.Step > 0) foreach (string w in m_mm.NeverArmedWarnings()) Output.WriteLine(w);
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
			object ver = get(pd, _PortKeys.Ver);
			v.publishes = ver is int && (int)ver == _PortKeys.Version;
			if (!v.publishes) { v.id = sig != null ? sig.Name : "#" + ps.MyIndex; return v; }
			v.id = get(pd, _PortKeys.Id) as string ?? "";
			v.cluster = get(pd, _PortKeys.Cluster) as string ?? "";
			object o;
			o = get(pd, _PortKeys.State); v.state = o is int ? (EPortState)(int)o : EPortState.Flat;
			o = get(pd, _PortKeys.Side); v.side = o is int ? (int)o : 0;
			o = get(pd, _PortKeys.Pos); if (o is int) v.position = (int)o;
			v.rDollar = num(pd, _PortKeys.RDollar);
			v.rDollarW = num(pd, _PortKeys.RDollarW);
			o = get(pd, _PortKeys.QtyCode); v.qtyCode = o is int ? (int)o : 0;
			v.unitCost = num(pd, _PortKeys.UnitCost);   // rev 2.9 §5.3b: margin (future) or price (stock) per unit; NaN = not published
			v.allocPct = num(pd, _PortKeys.AllocPct);   // rev 2.9 §5.3b item 1: AllocationPct (percent); NaN = not published
			v.riskOpen = num(pd, _PortKeys.RiskOpen); if (double.IsNaN(v.riskOpen)) v.riskOpen = 0;
			v.vol = num(pd, _PortKeys.Vol);
			v.pnl = num(pd, _PortKeys.Pnl); if (double.IsNaN(v.pnl)) v.pnl = 0;
			v.score = num(pd, _PortKeys.Score);
			v.ret = get(pd, _PortKeys.Ret) as _PortReturns;
			v.uRet = get(pd, _PortKeys.URet) as _PortReturns;
			o = get(pd, _PortKeys.Day); if (o is DateTime) { v.day = (DateTime)o; if (day == DateTime.MinValue) day = v.day; }
			o = get(pd, _PortKeys.Stamp);
			if (o is DateTime) v.stamp = (DateTime)o;   // rev 2.9: names the bar of a same-step tie in the journal
			if (!(o is DateTime)) v.stale = true;
			else if (sig != null)
			{
				IInstrument b = sig.Bars;
				int back = Math.Min(m_mm.config.staleBars, Math.Max(0, b.CurrentBar - 1));
				v.stale = (DateTime)o < b.Time[back];
			}
			return v;
		}

		private static object get(IPortfolioData pd, string key) { return pd != null && pd.ContainsKey(key) ? pd[key] : null; }
		private static double num(IPortfolioData pd, string key)
		{
			object o = get(pd, key);
			if (o is double) return (double)o;
			if (o is int) return (int)o;
			return double.NaN;
		}
	}
}
