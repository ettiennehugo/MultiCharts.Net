using System;
using System.IO;
using System.Collections.Generic;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Strategy;

// Compiles the GX MultiCharts half (no GX_OFFMC) against McStubs, and also compiles every root
// study file touched by PR #168 or #171 (see stage-root.py) against the documented MC-shaped stubs.
// Real MultiCharts reference assemblies are not in this environment.
// Also runs host-free tests of the T-SR1 follow-up wrappers on _CustomSignal (SR-1 sideAllows, SR-2 RestingEntry,
// SR-3 entryGateNeeds/Allows, SR-6 ringAgo, SR-8 etToExchangeHhmm, SR-9 flatByDue) and of the removal of
// _SandboxRules.FlatBy / PastFlat / EarlyFlatDue / FlatByReason (the flat-by migration against golden/flatby-old.csv).
// A missing using or a wrong MC name still fails the build.
static class Program
{
	static int pass, fail;
	static void Check(bool ok, string what) { if (ok) pass++; else { fail++; Console.WriteLine("FAIL: " + what); } }

	sealed class ToolkitHost : _CustomSignal
	{
		public ToolkitHost() : base(null) { }
		public bool Side(ETradeSide s, bool buy) { return sideAllows(s, buy); }
		public void SetPos(int p) { StrategyInfo.MarketPosition = p; }
		public string RestWalk()
		{
			var r = new RestingEntry(this);
			var sb = new System.Text.StringBuilder();
			sb.Append(r.Step(0, true)).Append(r.On ? 1 : 0).Append(r.Filled ? 1 : 0);
			r.On = true;
			sb.Append(',').Append(r.Step(0, true)).Append(r.On ? 1 : 0);
			StrategyInfo.MarketPosition = 1;
			sb.Append(',').Append(r.Step(0, true)).Append(r.Filled ? 1 : 0).Append(r.FillAnchor).Append(r.On ? 1 : 0);
			sb.Append(',').Append(r.Step(0, true));
			StrategyInfo.MarketPosition = 0;
			sb.Append(',').Append(r.Step(0, true)).Append(r.On ? 1 : 0);
			r.Filled = false; r.SeenEntries = 0; r.On = true;
			sb.Append(',').Append(r.Step(1, false)).Append(r.On ? 1 : 0);
			return sb.ToString();
		}
		public RingBar Ago(int ds, int ago) { return ringAgo(ds, ago); }
		public void Require(int ds, int n) { requireRing(ds, n, "test"); }
		public _BarRing GetRing(int ds) { return Ring(ds); }
		public void Needs(EEntryGate g, bool cud) { entryGateNeeds(g, cud); }
		public bool Allows(EEntryGate g, bool buy) { return entryGateAllows(g, buy); }
		public bool Daily { get { return NeedsDaily; } set { NeedsDaily = value; } }
		public bool DvpOn { get { return DvpConfig.enabled; } set { DvpConfig.enabled = value; } }
		public int Et(int hhmm) { return etToExchangeHhmm(hhmm); }
		public int FlatEx(int etOverride) { return flatByExchangeHhmm(etOverride); }
		public void SetExchange(string e) { Bars.Info.Exchange = e; }
		public bool Due(out string r) { return flatByDue(out r); }
		public bool RowEt(string name, string exchange, ESymbolCategory cat, out string span)
		{
			var info = (InstrumentSettings)Bars.Info;
			info.Name = name; info.Exchange = exchange; info.Category = cat;
			TimeSpan s, v, e;
			bool ok = regularSessionRowEt(out s, out v, out e);
			span = ok ? InstrumentText.Hm(s) + "-" + InstrumentText.Hm(e) + "/" + InstrumentText.Hm(v) : "none";
			return ok;
		}
	}

	static void SideAndRest()
	{
		var h = new ToolkitHost();
		Check(h.Side(ETradeSide.Both, true) && h.Side(ETradeSide.Both, false), "sideAllows Both allows buy and sell");
		Check(h.Side(ETradeSide.Long, true) && !h.Side(ETradeSide.Long, false), "sideAllows Long allows a buy only");
		Check(!h.Side(ETradeSide.Short, true) && h.Side(ETradeSide.Short, false), "sideAllows Short allows a sell only");

		string walk = h.RestWalk(); Check(walk == "Look00,Resend1,InPosition100,InPosition,Done0,Done0", "RestingEntry walk got [" + walk + "]");
	}

	static void Ring()
	{
		var h = new ToolkitHost();
		RingBar nan = h.Ago(1, 0);
		Check(nan.bar == -1 && double.IsNaN(nan.c) && nan.time == DateTime.MinValue, "ringAgo without requireRing is NaNBar");
		h.Require(1, 8);
		_BarRing ring = h.GetRing(1);
		Check(ring != null && ring.Count == 0 && h.Ago(1, 0).bar == -1, "an empty required ring is still NaNBar at ago 0");
		ring.Add(new RingBar { bar = 10, time = new DateTime(2024, 6, 3, 10, 0, 0), tradingDay = new DateTime(2024, 6, 3), o = 1, h = 2, l = 0, c = 1.5, v = 4 });
		Check(h.Ago(1, 0).bar == 10 && h.Ago(1, 0).c == 1.5 && h.Ago(1, 1).bar == -1 && h.Ago(1, -1).bar == -1, "ringAgo reads ago 0 and returns NaNBar past the end or at a negative ago");
	}

	static void Gates()
	{
		var h = new ToolkitHost();
		Check(!h.Daily && !h.DvpOn, "NeedsDaily and DVP start off");
		h.Needs(EEntryGate.Off, false);
		Check(!h.Daily && !h.DvpOn, "entryGateNeeds(Off) turns nothing on");
		h.Needs(EEntryGate.Trend, false);
		Check(h.Daily && !h.DvpOn, "Trend forces NeedsDaily");
		h.Needs(EEntryGate.ThreeFamily, false);
		Check(!h.Daily && h.DvpOn, "ThreeFamily restores daily and forces DVP");
		h.Daily = true; h.Needs(EEntryGate.FitRegime, false);
		Check(h.Daily && !h.DvpOn, "already-on NeedsDaily is not forced, DVP is restored");
		h.Needs(EEntryGate.Off, false);
		Check(h.Daily && !h.DvpOn, "Off restores only what this method forced, so a pre-existing NeedsDaily stays on");
		h.Daily = false;
		h.Needs(EEntryGate.Compression, false);
		Check(!h.Daily, "Compression without compressionUsesDaily does not need daily");
		h.Needs(EEntryGate.Compression, true);
		Check(h.Daily, "Compression with compressionUsesDaily (PS-01) forces NeedsDaily");
		h.Needs(EEntryGate.Off, false);
		Check(!h.Daily, "Off restores the Compression daily force");

		Check(h.Allows(EEntryGate.Off, true) && h.Allows(EEntryGate.Off, false), "entryGateAllows(Off) always allows");
		Check(!h.Allows(EEntryGate.Balance, true), "Balance is not ready (ATR 0 on an empty stub) and blocks");
		Check(!h.Allows(EEntryGate.ValueMigration, true), "ValueMigration is not ready without a prior RTH profile and blocks");
		Check(!h.Allows(EEntryGate.Trend, true), "Trend is not ready without SMA200 and blocks");

		string fut = System.IO.File.ReadAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "_VolumeProfileFuturesBase.Strategy.CS")));
		Check(fut.IndexOf("protected override bool entryGateHasOwnRth()", StringComparison.Ordinal) >= 0
			&& fut.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) >= 0
			&& fut.IndexOf("protected override void entryGateLevels(out double sessionHigh, out double sessionLow, out double priorClose, out double priorPoc)", StringComparison.Ordinal) >= 0
			&& fut.IndexOf("priorClose = s.priorRthClose", StringComparison.Ordinal) >= 0
			&& fut.IndexOf("priorPoc = prior.poc", StringComparison.Ordinal) >= 0,
			"the futures base turns Own RTH on for entryGateNeeds and fills entryGateLevels from Session and PriorRthProfile");
	}

	static void ExchangeAndFlat()
	{
		DateTime summer = new DateTime(2024, 6, 3), winter = new DateTime(2024, 1, 15);
		foreach (DateTime d in new[] { summer, winter })
		{
			Check(_CustomSignal.EtToExchangeHhmm(1600, "CME", d) == 1500, "CME 16:00 ET is 15:00 CT on " + d.ToString("yyyy-MM-dd"));
			Check(_CustomSignal.EtToExchangeHhmm(930, "CME Globex", d) == 830, "a CME Globex token 09:30 ET is 08:30 CT");
			Check(_CustomSignal.EtToExchangeHhmm(1600, "NYMEX", d) == 1500 && _CustomSignal.EtToExchangeHhmm(1600, "COMEX", d) == 1500, "NYMEX and COMEX are Central");
			Check(_CustomSignal.EtToExchangeHhmm(1600, "CBOT", d) == 1500, "CBOT is Central");
			Check(_CustomSignal.EtToExchangeHhmm(1600, "NYSE", d) == 1600 && _CustomSignal.EtToExchangeHhmm(1600, "NASDAQ", d) == 1600, "NYSE and NASDAQ stay Eastern");
			Check(_CustomSignal.EtToExchangeHhmm(1600, "UNKNOWN", d) == 1600 && _CustomSignal.EtToExchangeHhmm(1600, "", d) == 1600, "an unknown or empty exchange leaves the clock unchanged");
			Check(_CustomSignal.EtToExchangeHhmm(0, "CME", d) == 2300, "00:00 ET is 23:00 CT the previous clock hour (wrap)");
		}
		// The removed sandbox LagMinutes table was a flat 60 minutes for these tokens; the helper must agree on every one.
		string[] central = { "CME", "XCME", "GLOBEX", "CBOT", "ECBOT", "CBT", "XCBT", "CBOE", "NYMEX", "COMEX", "XNYM", "XCEC" };
		int[] clocks = { 0, 820, 830, 900, 1330, 1430, 1500, 1555, 1600, 1615, 1800, 2359 };
		int bad = 0;
		foreach (string e in central)
			foreach (int hh in clocks)
				foreach (DateTime d in new[] { summer, winter, new DateTime(2023, 3, 12), new DateTime(2023, 11, 5) })
					if (_CustomSignal.EtToExchangeHhmm(hh, e, d) != Shift(hh, -60)) bad++;
		foreach (string e in new[] { "NYSE", "NASDAQ", "ARCA", "FOO", "", null })
			foreach (int hh in clocks)
				if (_CustomSignal.EtToExchangeHhmm(hh, e, summer) != hh) bad++;
		Check(bad == 0, "EtToExchangeHhmm matches the 60-minute Central lag (and a no-op on Eastern / unknown) on winter, summer and DST change dates");

		var h = new ToolkitHost();
		h.SetExchange("CME");
		Check(h.Et(1600) == 1500, "etToExchangeHhmm uses Bars.Info.Exchange (CME)");
		h.SetExchange("NYSE");
		Check(h.Et(1600) == 1600, "etToExchangeHhmm leaves an NYSE clock unchanged");
		string why;
		Check(!h.Due(out why) && why == null, "flatByDue is not due on a host with no instrument profile / no resolved cutoff");
	}



	// ---- SR-8 parity (Ettienne 2026-12-06 SR-8: GX resolves flat-by from the SR-7 row in the exchange zone via exchangeTimeZoneId) ----
	// Frozen reference: the removed _SandboxRules.LagMinutes / Token / Shift (bcc80b0), the hard-coded 60-minute ET to CT lag.
	static bool OldToken(string exchange, string token)
	{
		int n = token.Length, i = 0;
		while (i + n <= exchange.Length)
		{
			int at = exchange.IndexOf(token, i, StringComparison.Ordinal);
			if (at < 0) return false;
			bool left = at == 0 || !char.IsLetterOrDigit(exchange[at - 1]);
			bool right = at + n == exchange.Length || !char.IsLetterOrDigit(exchange[at + n]);
			if (left && right) return true;
			i = at + 1;
		}
		return false;
	}
	static int OldLag(string exchange)
	{
		if (string.IsNullOrEmpty(exchange)) return 0;
		string e = exchange.ToUpperInvariant();
		string[] central = { "CME", "XCME", "GLOBEX", "CBOT", "ECBOT", "CBT", "XCBT", "CBOE", "NYMEX", "COMEX", "XNYM", "XCEC" };
		for (int i = 0; i < central.Length; i++) if (OldToken(e, central[i])) return 60;
		return 0;
	}
	static int OldShift(int hhmm, int minutes)
	{
		int mins = (hhmm / 100) * 60 + (hhmm % 100) + minutes;
		mins %= 24 * 60;
		if (mins < 0) mins += 24 * 60;
		return (mins / 60) * 100 + (mins % 60);
	}

	static void Sr8Parity()
	{
		// 1. an explicit catalogue ET clock: the exchange-zone conversion (exchangeTimeZoneId) equals the removed 60-minute lag on every
		// exchange the old table knew, for every clock of the day, on winter, summer and both DST change weeks
		string[] exchanges = { "CME", "CME Globex", "XCME", "GLOBEX", "CBOT", "ECBOT", "CBT", "XCBT", "CBOE", "NYMEX", "COMEX", "XNYM", "XCEC", "NYSE", "NASDAQ", "ARCA", "", "IDEALPRO", "SMART" };
		DateTime[] dates = { new DateTime(2024, 1, 15), new DateTime(2024, 6, 3), new DateTime(2023, 3, 12), new DateTime(2023, 11, 5), new DateTime(2024, 3, 10), new DateTime(2024, 11, 3), new DateTime(2026, 3, 8), new DateTime(2026, 11, 1) };
		int n = 0, bad = 0, dstHour = 0; string first = null;
		foreach (string ex in exchanges)
			foreach (DateTime d in dates)
				for (int h = 0; h < 24; h++)
					for (int m = 0; m < 60; m++)
					{
						int hhmm = h * 100 + m; n++;
						if (_CustomSignal.EtToExchangeHhmm(hhmm, ex, d) == OldShift(hhmm, -OldLag(ex))) continue;
						// the only places the zones differ from a constant 60 minutes, both on a DST-change Sunday: ET 03:00-03:59 in March (01:00-01:59 CT, two
						// hours behind) and the ambiguous ET 01:00-01:59 hour in November. No flat-by clock lives there (weekday cutoffs).
						bool springHour = d.DayOfWeek == DayOfWeek.Sunday && OldLag(ex) == 60 && ((d.Month == 3 && hhmm >= 300 && hhmm <= 359) || (d.Month == 11 && hhmm >= 100 && hhmm <= 159));
						if (springHour) dstHour++; else { bad++; if (first == null) first = ex + " " + hhmm + " " + d.ToString("yyyy-MM-dd"); }
					}
		Check(bad == 0, "SR-8 explicit ET clock: exchange-zone conversion equals the removed 60-minute lag on CT roots and is unchanged on Eastern / unknown exchanges, except ET 03:00-03:59 (March) and 01:00-01:59 (November) on a DST-change Sunday (" + n + " checks, " + dstHour + " in that hour, first other diff " + first + ")");
		Check(dstHour > 0, "SR-8 the DST-change Sunday hours are a real difference of the old constant lag (the zone-based conversion is right there)");
		var h2 = new ToolkitHost();
		h2.SetExchange("CME");
		Check(h2.FlatEx(1130) == 1030 && h2.FlatEx(1555) == 1455 && h2.FlatEx(1) == 2301 && h2.FlatEx(0) == -1 && h2.FlatEx(-5) == -1, "SR-8 flatByExchangeHhmm on CME: a positive ET clock is converted (11:30 ET = 10:30 CT), zero or less is -1");
		h2.SetExchange("NYSE");
		Check(h2.FlatEx(1130) == 1130 && h2.FlatEx(1555) == 1555 && h2.FlatEx(0) == -1, "SR-8 flatByExchangeHhmm on NYSE: Eastern stays as given, zero is -1");
		// 2. -1: the regular-session row's value end minus the 5-minute lead, in the exchange zone, for every root in the SR-7 table
		var roots = new List<string[]>();
		foreach (RthRow r in RthRows.Rows)
		{
			if (r.assetClass == EAssetClass.Stock) { roots.Add(new[] { "SPY", "ARCA" }); roots.Add(new[] { "AMD", "NASDAQ" }); roots.Add(new[] { "PLTR", "NASDAQ" }); continue; }
			string ex = r.root == "CL" || r.root == "MCL" ? "NYMEX" : r.root == "GC" || r.root == "MGC" ? "COMEX" : r.root == "ZN" || r.root == "YM" || r.root == "MYM" ? "CBOT" : "CME";
			roots.Add(new[] { r.root, ex });
		}
		int rowBad = 0;
		foreach (string[] rs in roots)
		{
			bool stock = rs[1] == "ARCA" || rs[1] == "NASDAQ";
			RthRow row = RthRows.Find(stock ? EAssetClass.Stock : EAssetClass.Future, rs[0]);
			string kind; int end = _CustomSignal.RegularEndOf(ProfileOf(rs[0], rs[1]), out kind);
			int want = OldShift(row.valueEnd.Hours * 100 + row.valueEnd.Minutes, -5);   // the row is stored in exchange time
			string src; int got = NewFlat(0, rs[0], rs[1], new DateTime(2024, 6, 3), out src);
			if (kind != "rth" || got != want || src != "rth") { rowBad++; Console.WriteLine("FAIL: SR-8 -1 for " + rs[0] + "/" + rs[1] + " got " + got + " (" + src + "/" + kind + ") want " + want); }
			TimeSpan es, ev, ee; string why;   // and it is the same clock the old path built: the row in Eastern, minus 5, shifted by the exchange lag
			Check(RthRows.TryToEastern(row, _CustomSignal.ExchangeZoneFor(rs[1]), out es, out ev, out ee, out why), "SR-8 row " + rs[0] + " converts to Eastern");
			int oldPath = OldShift(OldShift(ev.Hours * 100 + ev.Minutes, -5), -OldLag(rs[1]));
			if (oldPath != got) { rowBad++; Console.WriteLine("FAIL: SR-8 -1 for " + rs[0] + "/" + rs[1] + " differs from the removed ET path: " + oldPath + " vs " + got); }
		}
		Check(rowBad == 0 && roots.Count >= 18, "SR-8 FlatByHHMM -1 equals row value end minus 5 minutes in exchange time, and the removed ET-then-lag path, for every SR-7 row (" + roots.Count + " roots)");
		// the ES / NQ / MES / MNQ flat-by does not move: 14:55 CT
		foreach (string r in new[] { "ES", "NQ", "MES", "MNQ", "NES", "NNQ" })
		{
			string src; Check(NewFlat(0, r, "CME", new DateTime(2024, 6, 3), out src) == 1455 && src == "rth", "SR-8 " + r + " flat-by stays 14:55 CT (15:55 ET)");
		}
		string s0; Check(NewFlat(0, "CL", "NYMEX", new DateTime(2024, 6, 3), out s0) == 1325 && NewFlat(0, "GC", "COMEX", new DateTime(2024, 6, 3), out s0) == 1225 && NewFlat(0, "ZN", "CBOT", new DateTime(2024, 6, 3), out s0) == 1355 && NewFlat(0, "6E", "CME", new DateTime(2024, 6, 3), out s0) == 1355 && NewFlat(0, "SPY", "ARCA", new DateTime(2024, 6, 3), out s0) == 1555, "SR-8 CL 13:25, GC 12:25, ZN and 6E 13:55 CT, SPY 15:55 ET");
		// 3. a root with no row: GX takes the latest weekday session end (kind sessions), not the old 16:00 ET default
		string nk; int ne = _CustomSignal.RegularEndOf(ProfileOf("NG", "NYMEX"), out nk);
		Check(nk == "sessions" && ne == 1600, "SR-8 a root with no row resolves from its latest session end (NG on a Globex list: 16:00 CT, flat 15:55 CT), source sessions");
	}

	// ---- flat-by migration: the removed _SandboxRules.FlatBy / PastFlat / EarlyFlatDue / FlatByReason vs their replacements ----
	// golden/flatby-old.csv holds the pre-T-SR1 outputs (bcc80b0; generator: golden/FlatByOldGen.cs.txt). The replacements are
	// a host's FlatByHHMM -1 (GX: _CustomSignal.RegularEndOf over the SR-7 row, ExitSession.ChooseFlatBy) or etToExchangeHhmm(explicit ET clock) for FlatBy, and _CustomSignal.FlatByDueAt (the pure core of flatByDue /
	// flatByEarlyCloseDue) for PastFlat / EarlyFlatDue, fed the exchange-zone clock and the instrument's calendar.
	static ECalendar CalendarOf(string sym)
	{
		switch (sym) { case "CL": return ECalendar.CmeEnergy; case "GC": return ECalendar.CmeMetals; case "ZN": return ECalendar.CmeRates; case "6E": return ECalendar.CmeFx; case "SPY": return ECalendar.Nyse; case "YM": case "RTY": return ECalendar.Observed; default: return ECalendar.CmeEquityIndex; }
	}

	/// <summary>SR-8: a profile for a symbol on an exchange the way a host has it at its first bar: the exchange zone from the built-in exchange table
	/// (_CustomSignal.ExchangeZoneFor, no hard-coded offset), a Globex-shaped Sun-Thu 17:00-16:00 list for futures and a Mon-Fri 09:30-16:00 day
	/// session for stocks, bar zone = exchange zone.</summary>
	static InstrumentProfile ProfileOf(string sym, string exch)
	{
		bool stock = exch == "NYSE" || exch == "NASDAQ" || exch == "ARCA";
		EAssetClass cls = stock ? EAssetClass.Stock : EAssetClass.Future;
		TimeZoneInfo zone = _CustomSignal.ExchangeZoneFor(exch);
		InstrumentPresetRow pr = InstrumentPresets.Find(sym, cls);
		double tick = pr != null ? pr.tick : 1, bpv = pr != null ? pr.bigPointValue : 1;
		var i = new InstrumentProfile.Inputs { name = (stock ? "" : "@") + sym, assetClass = cls, mcRoot = sym, minMove = tick * 100, infoPriceScale = 100, structPriceScale = 0.01,
			infoBigPointValue = bpv, structBigPointValue = bpv, currency = "USD", exchange = exch, sessionName = "test", symbolExpiry = new DateTime(2038, 1, 1),
			barZone = zone, exchangeZone = zone, barZoneSetting = "Exchange", exchangeZoneId = zone.Id };
		var list = new List<_MtfMath.Session>();
		if (stock) for (var d = DayOfWeek.Monday; d <= DayOfWeek.Friday; d++) list.Add(new _MtfMath.Session(d, new TimeSpan(9, 30, 0), d, new TimeSpan(16, 0, 0)));
		else for (var d = DayOfWeek.Sunday; d <= DayOfWeek.Thursday; d++) list.Add(new _MtfMath.Session(d, new TimeSpan(17, 0, 0), d + 1, new TimeSpan(16, 0, 0)));
		_MtfMath.Session[] ss = list.ToArray();
		return InstrumentProfile.Build(i, null, null).WithSessions(ss, ss, new DateTime(2026, 1, 5, 17, 0, 0), null);
	}

	/// <summary>SR-8: the flat-by clock (exchange zone) a host gets from the new path: an explicit Eastern clock through the exchange-zone conversion
	/// (etToExchangeHhmm), otherwise FlatByHHMM -1 resolved by GX: _CustomSignal.RegularEndOf over the profile (the SR-7 row), then
	/// ExitSession.ChooseFlatBy (five minutes before it). source is the GX log source.</summary>
	static int NewFlat(int etOverride, string sym, string exch, DateTime day, out string source)
	{
		source = "explicit";
		if (etOverride > 0) return _CustomSignal.EtToExchangeHhmm(etOverride, exch, day);
		string kind;
		int end = _CustomSignal.RegularEndOf(ProfileOf(sym, exch), out kind);
		ExitSession.FlatByChoice c = ExitSession.ChooseFlatBy(-1, true, kind, end);
		source = c.Source;
		return c.Hhmm;
	}

	static string Fmt(int count, int first, int last) { return count + "|" + first + "-" + last; }

	static void FlatByMigration()
	{
		string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "golden", "flatby-old.csv"));
		Check(System.IO.File.Exists(path), "golden/flatby-old.csv present");
		if (!System.IO.File.Exists(path)) return;
		TimeZoneInfo eastern = TZ("Eastern Standard Time"), central = TZ("Central Standard Time");
		var regular = new Dictionary<string, string>();
		var days = new Dictionary<string, Dictionary<string, string>>();
		int flatChecks = 0, flatBad = 0, sr7SixEFixed = 0;
		foreach (string line in System.IO.File.ReadAllLines(path))
		{
			if (line.Length == 0 || line[0] == '#') continue;
			string[] f = line.Split(',');
			if (f[0] == "flatby")
			{
				// FlatBy(override, exchange, symbol, listedEnd): the HHMM in the exchange zone, the same on any date (DST moves ET and CT together).
				int ov = int.Parse(f[3]), want = int.Parse(f[4]);
				// SR-7 wanted fix (Ettienne 2026-12-06, ZN and 6E 08:20-15:00 ET): the removed Root() parsed "6E" as "E" (it skipped the leading
				// digit), so the old sandbox table never matched 6E and 6E hosts flattened at 14:55 CT like an equity index. The row applies now: 13:55 CT.
				if (f[1] == "6E" && ov == 0) { want = 1355; sr7SixEFixed++; }
				foreach (DateTime d in new[] { new DateTime(2024, 1, 15), new DateTime(2024, 6, 3), new DateTime(2023, 3, 12), new DateTime(2023, 11, 5), new DateTime(2024, 3, 10), new DateTime(2024, 11, 3) })
				{
					flatChecks++;
					string src;
					if (NewFlat(ov, f[1], f[2], d, out src) != want || src != (ov > 0 ? "explicit" : "rth")) flatBad++;
				}
			}
			else if (f[0] == "regular") regular[f[1]] = f[2];
			else if (f[0] == "day") { string[] kv = f[2].Split(new[] { '|' }, 2); if (!days.ContainsKey(f[1])) days[f[1]] = new Dictionary<string, string>(); days[f[1]][kv[0]] = kv[1]; }
			else if (f[0] == "weekend") { /* handled below: weekend bars are never due on the new side */ }
		}
		Check(sr7SixEFixed == 1, "SR-7: exactly one golden row (6E, no override) is the wanted 6E fix");
		Check(flatChecks > 0 && flatBad == 0, "FlatBy replacement clock (FlatByHHMM -1 via GX, or the explicit ET clock via etToExchangeHhmm) equals the removed FlatBy for every golden (symbol, exchange, override) on winter, summer and DST dates (" + flatChecks + " checks, " + flatBad + " bad)");

		string[] roots = { "ES", "MES", "NQ", "MNQ", "YM", "RTY", "CL", "GC", "ZN", "6E", "SPY" };
		var diffLog = new List<string>();
		foreach (string sym in roots)
		{
			ECalendar cal = CalendarOf(sym);
			bool central60 = sym != "SPY";
			TimeZoneInfo zone = central60 ? central : eastern;
			string exch = sym == "SPY" ? "NYSE" : sym == "CL" ? "NYMEX" : sym == "GC" ? "COMEX" : sym == "ZN" || sym == "YM" ? "CBOT" : "CME";
			int diffs = 0, closedDiffs = 0, dates = 0;
			for (DateTime d = new DateTime(2016, 1, 1); d <= new DateTime(2024, 12, 31); d = d.AddDays(1))
			{
				if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
				string flatSrc;
				int flat = NewFlat(0, sym, exch, d, out flatSrc);
				int pc = 0, pf = -1, pl = -1, ec = 0, ef = -1, el = -1;
				for (int m = 0; m < 1440; m++)
				{
					DateTime exTime = d.AddMinutes(m - (central60 ? 60 : 0));
					string why; bool early;
					if (_CustomSignal.FlatByDueAt(cal, central60 ? central : null, flat, exTime, out why, out early))
					{
						pc++; if (pf < 0) pf = m; pl = m;
						if (early) { ec++; if (ef < 0) ef = m; el = m; }
					}
				}
				string row = Fmt(pc, pf, pl) + "|" + Fmt(ec, ef, el);
				string key = d.ToString("yyyy-MM-dd");
				string oldRow = null, old;
				if (days.ContainsKey(sym) && days[sym].TryGetValue(key, out old)) { string[] p = old.Split('|'); oldRow = p[0] + "|" + p[1] + "|" + p[2] + "|" + p[3]; }
				else { string[] p = regular[sym].Split('|'); oldRow = p[0] + "|" + p[1] + "|" + p[2] + "|" + p[3]; }
				dates++;
				if (row != oldRow)
				{
					bool closed = _CustomSignal.FlatDayFor(cal, central60 ? central : null, d).Closed;   // no bars exist on a calendar-closed date
					if (closed) { closedDiffs++; diffLog.Add(sym + " " + key + " CLOSED old[" + oldRow + "] new[" + row + "]"); }
					else { diffs++; diffLog.Add(sym + " " + key + " OPEN old[" + oldRow + "] new[" + row + "]"); }
				}
			}
			Console.WriteLine("flat-by migration " + sym + ": " + dates + " weekdays, " + diffs + " open-date and " + closedDiffs + " closed-date windows differ from the removed PastFlat/EarlyFlatDue");
			if (cal == ECalendar.CmeEquityIndex) Check(diffs == 0, sym + " (CmeEquityIndex): PastFlat and EarlyFlatDue windows identical on every open weekday 2016-2024 (" + diffs + " differ; calendar-closed dates have no bars)");
		}
		string outPath = System.IO.Path.Combine(AppContext.BaseDirectory, "flatby-diffs.txt");
		System.IO.File.WriteAllLines(outPath, diffLog);
		Console.WriteLine("flat-by migration differences written to " + outPath + " (" + diffLog.Count + " lines)");
	}

	// ---- SR-7: the removed _SandboxRules.PitWindows / ApplyPit / RegularCloseEt / DaytimeEnd vs the M-INSTR RthRows rows ----
	// golden/pit-old.csv holds the outputs of the removed members on origin/main 40d8b2e (generator: golden/PitOldGen.cs.txt). The new
	// side is the root's row read in Eastern (RthRows + _CustomSignal.ExchangeZoneFor: the exchange zone is not hard-coded) with the
	// base defaults 09:30 / 16:15 / 16:00 for a root without a row. Every difference must be one of the wanted, listed ones.
	static string Hhmm(TimeSpan t) { return t.Hours.ToString("00") + t.Minutes.ToString("00"); }

	// SR-7: the host-level read of the regular-session row (regularSessionRowEt) the futures base and the owning hosts call from configureSessions.
	static void RegularRowHost()
	{
		var h = new ToolkitHost();
		string sp;
		Check(h.RowEt("@CL", "NYMEX", ESymbolCategory.Future, out sp) && sp == "09:00-14:30/14:30", "SR-7 host: CL on NYMEX reads the row as 09:00-14:30 ET (got " + sp + ")");
		Check(h.RowEt("@GC", "COMEX", ESymbolCategory.Future, out sp) && sp == "08:20-13:30/13:30", "SR-7 host: GC on COMEX reads 08:20-13:30 ET (got " + sp + ")");
		Check(h.RowEt("@ZN", "CBOT", ESymbolCategory.Future, out sp) && sp == "08:20-15:00/15:00", "SR-7 host: ZN on CBOT reads 08:20-15:00 ET (got " + sp + ")");
		Check(h.RowEt("@ES", "CME", ESymbolCategory.Future, out sp) && sp == "09:30-16:15/16:00", "SR-7 host: ES keeps the legacy constants (got " + sp + ")");
		Check(h.RowEt("AAPL", "NASDAQ", ESymbolCategory.Stock, out sp) && sp == "09:30-16:00/16:00", "SR-7 host: a Nasdaq stock reads 09:30-16:00 ET (got " + sp + ")");
		Check(h.RowEt("@MCL", "NYMEX", ESymbolCategory.Future, out sp) && sp == "09:00-14:30/14:30", "SR-7 host: MCL on NYMEX matches CL 09:00-14:30 ET (got " + sp + ")");
		Check(h.RowEt("@MGC", "COMEX", ESymbolCategory.Future, out sp) && sp == "08:20-13:30/13:30", "SR-7 host: MGC on COMEX matches GC 08:20-13:30 ET (got " + sp + ")");
		Check(h.RowEt("@MYM", "CBOT", ESymbolCategory.Future, out sp) && sp == "09:30-16:15/16:00", "SR-7 host: MYM on CBOT matches YM 09:30-16:15 ET (got " + sp + ")");
		Check(h.RowEt("@NES", "CME", ESymbolCategory.Future, out sp) && sp == "09:30-16:15/16:00", "SR-7 host: NES keeps the legacy constants like ES (got " + sp + ")");
		Check(h.RowEt("@NNQ", "CME", ESymbolCategory.Future, out sp) && sp == "09:30-16:15/16:00", "SR-7 host: NNQ keeps the legacy constants like NQ (got " + sp + ")");
		Check(!h.RowEt("@CL", "IDEALPRO", ESymbolCategory.Future, out sp) && sp == "none", "SR-7 host: a row on an exchange with no zone is skipped (the base defaults stay)");
		Check(!h.RowEt("@NG", "NYMEX", ESymbolCategory.Future, out sp) && sp == "none", "SR-7 host: a root with no row returns false (NG)");
	}

	static void PitMigration()
	{
		string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "golden", "pit-old.csv"));
		Check(System.IO.File.Exists(path), "golden/pit-old.csv present");
		if (!System.IO.File.Exists(path)) return;
		var same = new HashSet<string> { "@ES", "ES", "@NQ", "@MES", "@MNQ", "@YM", "YM", "@RTY", "@CL", "CL", "@GC", "GC", "@ZN", "ZN" };
		var rootBugFixed = new HashSet<string> { "@6E", "6E", "6EH4", "CLZ4" };   // the removed Root() parsed "6E" as "E" and "CLZ4" as "CLZ": the old table never matched them
		var stocks = new HashSet<string> { "SPY", "AAPL" };
		int rows = 0, equal = 0, fixedRows = 0, stockRows = 0, noRowRows = 0, bad = 0;
		foreach (string line in System.IO.File.ReadAllLines(path))
		{
			if (line.Length == 0 || line[0] == '#') continue;
			string[] f = line.Split(',');
			string name = f[1], le = f[2];
			string oldWs = f[3], oldWv = f[5], oldAs = f[6], oldAe = f[7], oldAv = f[8];
			bool stock = stocks.Contains(name);
			EAssetClass cls = stock ? EAssetClass.Stock : EAssetClass.Future;
			string root = InstrumentRoot.Parse(name, cls);
			RthRow row = RthRows.Find(cls, root);
			string exch = stock ? "NYSE" : root == "CL" ? "NYMEX" : root == "GC" ? "COMEX" : root == "ZN" ? "CBOT" : "CME";
			TimeSpan s = _CmeSessionClock.DefaultRthStart, e = _CmeSessionClock.DefaultRthEnd, v = _CmeSessionClock.DefaultRthValueEnd, ns, nv, ne; string why;
			if (row != null && row.source == ERthSource.RootTable)
			{
				if (!RthRows.TryToEastern(row, _CustomSignal.ExchangeZoneFor(exch), out ns, out nv, out ne, out why)) { bad++; Console.WriteLine("FAIL: row " + root + "/" + exch + ": " + why); continue; }
				s = ns; v = nv; e = ne;
			}
			rows++;
			bool match = Hhmm(s) == oldAs && Hhmm(e) == oldAe && Hhmm(v) == oldAv && Hhmm(s) == oldWs && Hhmm(v) == oldWv;
			if (same.Contains(name)) { if (match) equal++; else { bad++; Console.WriteLine("FAIL: SR-7 " + name + " listed " + le + " old " + oldAs + "/" + oldAe + "/" + oldAv + " new " + Hhmm(s) + "/" + Hhmm(e) + "/" + Hhmm(v)); } }
			else if (rootBugFixed.Contains(name))
			{
				// the new row applies where the old table never matched: CL/GC style pit hours for CL (CLZ4) and 6E; the old side is the equity-index default
				bool ok = (root == "6E" && Hhmm(s) == "0820" && Hhmm(v) == "1500" && Hhmm(e) == "1500") || (root == "CL" && Hhmm(s) == "0900" && Hhmm(v) == "1430" && Hhmm(e) == "1430");
				if (ok && oldAs == "0930" && (le == "1430" ? oldAv == "1430" : oldAv == "1600")) fixedRows++; else { bad++; Console.WriteLine("FAIL: SR-7 root-parse fix " + name + " old " + oldAs + "/" + oldAv + " new " + Hhmm(s) + "/" + Hhmm(v)); }
			}
			else if (stock)
			{
				// the stock row is 09:30-16:00 whatever the chart's day session says (old: the daytime end in 12:00-17:00, else 16:00; flag stayed 16:15)
				bool ok = Hhmm(s) == "0930" && Hhmm(v) == "1600" && Hhmm(e) == "1600" && (le == "1430" ? oldAv == "1430" : oldAv == "1600");
				if (ok) stockRows++; else { bad++; Console.WriteLine("FAIL: SR-7 stock " + name + " " + le); }
			}
			else
			{
				// no row (NG): the daytime-session-end fallback is gone, so 14:30 listed is 16:00 now
				bool ok = row == null && Hhmm(s) == "0930" && Hhmm(v) == "1600" && (le == "1430" ? oldAv == "1430" : oldAv == "1600");
				if (ok) noRowRows++; else { bad++; Console.WriteLine("FAIL: SR-7 no-row root " + name + " " + le); }
			}
		}
		Check(bad == 0, "SR-7 every difference from the removed pit members is a wanted, listed one (" + bad + " unexpected)");
		Check(equal == same.Count * 4, "SR-7 CL, GC, ZN, ES, NQ, MES, MNQ, YM, RTY (bare and @ names): start, end, value end identical to the removed ApplyPit / PitWindows (" + equal + " rows)");
		Check(fixedRows == 16 && stockRows == 8 && noRowRows == 4 && rows == 21 * 4, "SR-7 listed differences: 6E / CL contract names " + fixedRows + ", stocks " + stockRows + ", no-row root " + noRowRows + " of " + rows + " rows");

		// each root's exchange zone comes from the exchange table (exchangeTimeZoneId / exchangeZoneIdOf), not from the row
		TimeZoneInfo central = TZ("Central Standard Time"), eastern = TZ("Eastern Standard Time");
		foreach (string ex in new[] { "CME", "CBOT", "NYMEX", "COMEX", "XNYM", "XCEC", "GLOBEX" })
			Check(_CustomSignal.ExchangeZoneFor(ex) != null && _CustomSignal.ExchangeZoneFor(ex).Id == central.Id, "SR-7 exchange " + ex + " is the Central zone");
		foreach (string ex in new[] { "NYSE", "NASDAQ", "ARCA" })
			Check(_CustomSignal.ExchangeZoneFor(ex) != null && _CustomSignal.ExchangeZoneFor(ex).Id == eastern.Id, "SR-7 exchange " + ex + " is the Eastern zone");
		Check(_CustomSignal.ExchangeZoneFor("IDEALPRO") == null && _CustomSignal.ExchangeZoneFor("") == null, "SR-7 an unknown exchange has no zone (the row is skipped, with a Warning)");
		// the row times, converted by the exchange table's own ET to exchange conversion (EtToExchangeHhmm), equal the stored exchange-time rows on winter, summer and DST dates
		int zoneBad = 0;
		var spec = new[] { new object[] { "CL", "NYMEX", 900, 1430, 800, 1330 }, new object[] { "GC", "COMEX", 820, 1330, 720, 1230 }, new object[] { "ZN", "CBOT", 820, 1500, 720, 1400 }, new object[] { "6E", "CME", 820, 1500, 720, 1400 },
			new object[] { "YM", "CBOT", 930, 1600, 830, 1500 }, new object[] { "RTY", "CME", 930, 1600, 830, 1500 } };
		foreach (object[] sp in spec)
			foreach (DateTime d in new[] { new DateTime(2024, 1, 15), new DateTime(2024, 6, 3), new DateTime(2024, 3, 10), new DateTime(2024, 11, 3) })
			{
				RthRow r = RthRows.Find(EAssetClass.Future, (string)sp[0]);
				int st = r.start.Hours * 100 + r.start.Minutes, ve = r.valueEnd.Hours * 100 + r.valueEnd.Minutes;
				if (_CustomSignal.EtToExchangeHhmm((int)sp[2], (string)sp[1], d) != st || st != (int)sp[4] || _CustomSignal.EtToExchangeHhmm((int)sp[3], (string)sp[1], d) != ve || ve != (int)sp[5]) zoneBad++;
			}
		Check(zoneBad == 0, "SR-7 the spec's Eastern rows equal the stored exchange-time rows through exchangeTimeZoneId's zone (" + zoneBad + " bad)");
		RthRow spyRow = RthRows.Find(EAssetClass.Stock, "SPY");
		Check(_CustomSignal.EtToExchangeHhmm(930, "NYSE", new DateTime(2024, 6, 3)) == spyRow.start.Hours * 100 + spyRow.start.Minutes && _CustomSignal.EtToExchangeHhmm(1600, "NASDAQ", new DateTime(2024, 6, 3)) == spyRow.valueEnd.Hours * 100 + spyRow.valueEnd.Minutes, "SR-7 the stock row is Eastern: NYSE and Nasdaq need no conversion");
	}

	static TimeZoneInfo TZ(string id)
	{
		try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
		catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById(id == "Central Standard Time" ? "America/Chicago" : "America/New_York"); }
	}

	static int Shift(int hhmm, int minutes)
	{
		int mins = (hhmm / 100) * 60 + (hhmm % 100) + minutes;
		mins %= 24 * 60;
		if (mins < 0) mins += 24 * 60;
		return (mins / 60) * 100 + (mins % 60);
	}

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
			foreach (string f in files) if (f.Trim().Length > 0) n++;
		}
		try
		{
			SideAndRest();
			Ring();
			Gates();
			ExchangeAndFlat();
			FlatByMigration();
			PitMigration();
			RegularRowHost();
			Sr8Parity();
		}
		catch (Exception ex)
		{
			fail++;
			Console.WriteLine("FAIL: exception " + ex);
		}
		Console.WriteLine("GxMcCompile: MC half compiled; " + n + " touched root studies compiled; " + pass + " passed, " + fail + " failed");
		return fail == 0 ? 0 : 1;
	}
}
