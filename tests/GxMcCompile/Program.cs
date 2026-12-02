using System;
using System.Collections.Generic;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Strategy;

// Compiles the GX MultiCharts half (no GX_OFFMC) against McStubs, and runs host-free tests of the T-SR1
// follow-up wrappers on _CustomSignal (SR-1 sideAllows, SR-2 RestingEntry, SR-3 entryGateNeeds/Allows,
// SR-6 ringAgo, SR-8 etToExchangeHhmm, SR-9 flatByDue). A missing using or a wrong MC name still fails the build.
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
		public void SetExchange(string e) { Bars.Info.Exchange = e; }
		public bool Due(out string r) { return flatByDue(out r); }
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
		// The sandbox LagMinutes table (still used by _SandboxRules.EtToExchangeHhmm) and the new helper agree on every listed token.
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

	static int Shift(int hhmm, int minutes)
	{
		int mins = (hhmm / 100) * 60 + (hhmm % 100) + minutes;
		mins %= 24 * 60;
		if (mins < 0) mins += 24 * 60;
		return (mins / 60) * 100 + (mins % 60);
	}

	static int Main()
	{
		try
		{
			SideAndRest();
			Ring();
			Gates();
			ExchangeAndFlat();
		}
		catch (Exception ex)
		{
			fail++;
			Console.WriteLine("FAIL: exception " + ex);
		}
		Console.WriteLine("GxMcCompile: MC half compiled; " + pass + " passed, " + fail + " failed");
		return fail == 0 ? 0 : 1;
	}
}
