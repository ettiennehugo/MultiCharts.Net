// ============================================================================================
// M-INSTR PR-M2: instrument profile core (specs/m-instr-spec.md rev 2.4, §4.3, §4.5, §5, §6.3, §8, §9). PR-M3 wires it:
// _CustomSignal.buildProfiles() (StartCalc) and the first-CalcBar session re-check go through InstrumentStreams below. PR-M4
// (§11.1): ENFORCED. Every refusal (class, unknown-field:*, tick, currency, calendar, months, sessions:*, mismatch:*) writes its
// Error line and throws; there is no log-only line and no null-profile path. InstrumentConfig.enabled = false is the off switch
// (no profiles, no checks). Costs are keyed by asset class + root (D1, §5.3).
//
// <instr-core> is MC-free (System only + _MtfMath.Session / SymbolRoot rules): tests/InstrumentTests/gen.sh extracts it.
// <instr-mc-fields> uses one typed MC enum (MTPA_SymbolFields); tests compile it against a mirror enum. The host adapter
// (InstrumentMcReader, end of file) reads typed Bars.Info / Bars.Info.ASymbolInfo2 members and compiles only in PowerLanguage
// Editor (and the box stub type check). MC enums are never handled as strings (R1): host code converts typed values to the core's
// own enums / plain numbers; log labels for MC enums are formatted by the host and only ever printed.
//
// Import (PowerLanguage Editor): this file must be imported with the other function files (_MtfMath, _NyseHolidays, _EventCalendar,
// _RollDetector, _CmeSessionClock, ...) BEFORE Compile All; _CustomSignal.Strategy.CS and every study derived from it reference its
// types (EAssetClass, InstrumentStreams, InstrumentConfig, SessionReader, InstrumentMcFields). PLStudies.csproj lists it last.
// ============================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ATCenterProxy.interop;

namespace PowerLanguage.Function
{
	// <instr-core>
	// <instr-asset-class>
	/// <summary>M-INSTR §4.2 / §5.1 asset class of a stream. Host maps the typed ESymbolCategory with _CustomSignal.ClassOf.</summary>
	public enum EAssetClass { Future, Stock, SpotFx, Crypto, Index, Unsupported }
	// </instr-asset-class>

	/// <summary>§5.1 holiday / early-close calendar (no session times). NyseStandIn: the NYSE holiday calendar as an explicit stand-in for a CME product calendar (CL/GC/ZN/6E until PR-M8;
	/// Ettienne 2026-11-04). Observed / None carry no business-day calendar: expiry / roll rules refuse with 'calendar'.</summary>
	public enum ECalendar { CmeEquityIndex, Nyse, NyseStandIn, Observed, None, CmeRates, CmeFx, CmeEnergy, CmeMetals }

	/// <summary>§8.2 expiry rules (contract month m of year y).</summary>
	public enum EExpiryRule { ThirdFridaySoq, CL25thMinus3Bd, ThirdLastBd, LastBdMinus7Bd, ThirdWedMinus2Bd }

	/// <summary>§8.2 roll rules; the "(n)" parameter of BusinessDaysBeforeExpiry / BeforeFirstNotice is InstrumentPresetRow.rollDays.</summary>
	public enum ERollRule { EquityIndexCustomary, BusinessDaysBeforeExpiry, BeforeFirstNotice, None }

	/// <summary>§4.5 / §5.1 where the RTH segment comes from (N1). RootTable (appended, so the older values keep their numbers) is the
	/// SR-7 per-root regular-session row in RthRows, stored in the instrument's exchange zone (Ettienne 2026-12-06).</summary>
	public enum ERthSource { ChartDaySession, EquityIndexLegacy, None, RootTable }

	/// <summary>§5.1 sizing unit by class.</summary>
	public enum ESizingUnit { Contracts, Shares, Units }

	/// <summary>§6.3 reason codes (the text after "): ").</summary>
	public static class InstrumentReason
	{
		public const string Class = "class", Tick = "tick", VolumeBasis = "volume-basis", Currency = "currency", Calendar = "calendar";
		/// <summary>PR-M3 (#96 review nit): a preset / override row with no contract month listed in the next 24 months.</summary>
		public const string Months = "months";
		public const string SessionsNone = "sessions:none", SessionsChanged = "sessions:changed", SessionsBarOutside = "sessions:bar-outside";
		public const string SessionsNoRthSplit = "sessions:no-rth-split", SessionsWindowNotCovered = "sessions:window-not-covered";
		/// <summary>S3 action for the frozen G0 09:30–16:00 ET window. The en dash is the spec's.</summary>
		public const string ActionGate0Window = "use a session template that covers 09:30\u201316:00 ET";
		/// <summary>PR-M4 (D2, §6.1): tz:bar = the bar time zone cannot be resolved; tz:exchange = exchangeTimeZoneId(Info.Exchange) gives
		/// no zone, or its id does not resolve. Strict lookups, never a fallback zone (profileHash hashes the sessions in exchange time).</summary>
		public const string TzBar = "tz:bar", TzExchange = "tz:exchange";
		public const string ActionTzBar = "set the chart time zone", ActionTzExchange = "add the exchange to exchangeTimeZoneId";
		public const string MismatchTick = "mismatch:tick", MismatchBigPointValue = "mismatch:bigPointValue", MismatchTickValue = "mismatch:tickValue";
		public const string MismatchMcPriceScale = "mismatch:mcPriceScale", MismatchMcBigPointValue = "mismatch:mcBigPointValue";
		public static string UnknownField(string f) { return "unknown-field:" + f; }
		public static string Mismatch(string f) { return "mismatch:" + f; }
		public const string ActionSessions = "check the chart's session template";
		/// <summary>S7 action. The root is appended by <see cref="ActionDaySession"/>.</summary>
		public static string ActionDaySession(string root) { return "use a day-session template for " + (string.IsNullOrEmpty(root) ? "?" : root); }
		public const string ActionQuoteManager = "Check the symbol's settings in QuoteManager";
	}

	/// <summary>PR-M4 (§6.1, §9.4): why the cost floor is Unknown, printed as floor(Unknown src=...). Printed only, never hashed.
	/// Precedence: config-invalid, cost-class-mismatch, no-cost, no-preset.</summary>
	public static class FloorSource
	{
		public const string ConfigInvalid = "config-invalid", CostClassMismatch = "cost-class-mismatch", NoCost = "no-cost", NoPreset = "no-preset";
	}

	/// <summary>§6.3 refusal: "M-INSTR: &lt;ENGINE&gt; cannot run on &lt;name&gt; (class &lt;c&gt;, root &lt;r&gt;, sessions &lt;sessionName&gt;):
	/// &lt;reason&gt;[ (detail)]. &lt;action&gt;." Always thrown through InstrumentError.Fail, which writes the Error line first.</summary>
	public sealed class InstrumentException : InvalidOperationException
	{
		public readonly string Engine, Name, Root, SessionName, Reason, Detail, Action;
		public readonly EAssetClass AssetClass;
		public InstrumentException(string engine, string name, EAssetClass cls, string root, string sessionName, string reason, string detail, string action)
			: base(Format(engine, name, cls, root, sessionName, reason, detail, action))
		{ Engine = engine; Name = name; AssetClass = cls; Root = root; SessionName = sessionName; Reason = reason; Detail = detail; Action = action; }

		public static string Format(string engine, string name, EAssetClass cls, string root, string sessionName, string reason, string detail, string action)
		{
			string a = string.IsNullOrEmpty(action) ? "" : " " + action + (action.EndsWith(".", StringComparison.Ordinal) ? "" : ".");
			return "M-INSTR: " + (engine ?? "INSTR") + " cannot run on " + (name ?? "") + " (class " + InstrumentText.ClassName(cls) + ", root " + (string.IsNullOrEmpty(root) ? "?" : root)
				+ ", sessions " + (string.IsNullOrEmpty(sessionName) ? "?" : sessionName) + "): " + reason + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")") + "." + a;
		}
	}

	/// <summary>Who is being refused: the fields of the §6.3 prefix.</summary>
	public struct InstrumentSubject
	{
		public string Engine, Name, Root, SessionName;
		public EAssetClass AssetClass;
		public InstrumentSubject(string engine, string name, EAssetClass cls, string root, string sessionName) { Engine = engine; Name = name; AssetClass = cls; Root = root; SessionName = sessionName; }
	}

	/// <summary>Hard rule: log an Error line before any throw. The sink gets the exception text (the host writes it at Error, one
	/// File.AppendAllText per line); a null sink only skips the write.</summary>
	public static class InstrumentError
	{
		public static InstrumentException Fail(Action<string> errorSink, InstrumentSubject s, string reason, string detail, string action)
		{
			var e = new InstrumentException(s.Engine, s.Name, s.AssetClass, s.Root, s.SessionName, reason, detail, action);
			if (errorSink != null) errorSink(e.Message);
			throw e;
		}
	}

	/// <summary>Culture-invariant formatting shared by the INSTR line and the exception text (log only; nothing parses these).</summary>
	public static class InstrumentText
	{
		static readonly CultureInfo s_inv = CultureInfo.InvariantCulture;
		/// <summary>Diagnostics only (mismatch / refusal details): the raw detected value, round-trip. "R" output for a 17-digit
		/// value differs by runtime (.NET 8 5.000000000000001E-05 vs .NET Framework 5.0000000000000009E-05), so it never feeds a
		/// hash or the INSTR facts.</summary>
		public static string Num(double v) { return v.ToString("R", s_inv); }
		/// <summary>Profile facts (Canon / profileHash and the INSTR line): "G15" is the same on .NET Framework (MC) and .NET 8 (box
		/// tools, tests). Preset values are short literals, so G15 prints them exactly (0.00005 -> 5E-05, 0.015625, 12.5).</summary>
		public static string Fact(double v) { return v.ToString("G15", s_inv); }
		public static string Int(long v) { return v.ToString(s_inv); }
		public static string Hm(TimeSpan t) { return t.Days >= 1 && t.Hours == 0 && t.Minutes == 0 ? "24:00" : t.ToString(@"hh\:mm", s_inv); }
		// Own enums only (EAssetClass etc. are ours, not MultiCharts'): explicit switches so the text is fixed by code, not by names.
		public static string ClassName(EAssetClass c)
		{
			switch (c) { case EAssetClass.Future: return "Future"; case EAssetClass.Stock: return "Stock"; case EAssetClass.SpotFx: return "SpotFx"; case EAssetClass.Crypto: return "Crypto"; case EAssetClass.Index: return "Index"; default: return "Unsupported"; }
		}
		public static string CalendarName(ECalendar c)
		{
			switch (c)
			{
				case ECalendar.CmeEquityIndex: return "CmeEquityIndex";
				case ECalendar.Nyse: return "Nyse";
				case ECalendar.NyseStandIn: return "NyseStandIn";
				case ECalendar.Observed: return "Observed";
				case ECalendar.CmeRates: return "CmeRates";
				case ECalendar.CmeFx: return "CmeFx";
				case ECalendar.CmeEnergy: return "CmeEnergy";
				case ECalendar.CmeMetals: return "CmeMetals";
				default: return "None";
			}
		}
		public static string ExpiryName(EExpiryRule r)
		{
			switch (r) { case EExpiryRule.ThirdFridaySoq: return "ThirdFridaySoq"; case EExpiryRule.CL25thMinus3Bd: return "CL25thMinus3Bd"; case EExpiryRule.ThirdLastBd: return "ThirdLastBd"; case EExpiryRule.LastBdMinus7Bd: return "LastBdMinus7Bd"; default: return "ThirdWedMinus2Bd"; }
		}
		public static string RollName(ERollRule r, int n)
		{
			switch (r)
			{
				case ERollRule.EquityIndexCustomary: return "EquityIndexCustomary";
				case ERollRule.BusinessDaysBeforeExpiry: return "BusinessDaysBeforeExpiry(" + Int(n) + ")";
				case ERollRule.BeforeFirstNotice: return "BeforeFirstNotice(" + Int(n) + ")";
				default: return "None";
			}
		}
		public static string RthSourceName(ERthSource s)
		{
			switch (s) { case ERthSource.ChartDaySession: return "ChartDaySession"; case ERthSource.EquityIndexLegacy: return "EquityIndexLegacy"; case ERthSource.RootTable: return "RootTable"; default: return "None"; }
		}
		public static string SizingName(ESizingUnit u) { switch (u) { case ESizingUnit.Contracts: return "Contracts"; case ESizingUnit.Shares: return "Shares"; default: return "Units"; } }
		public static string Day3(DayOfWeek d)
		{
			switch (d) { case DayOfWeek.Sunday: return "Sun"; case DayOfWeek.Monday: return "Mon"; case DayOfWeek.Tuesday: return "Tue"; case DayOfWeek.Wednesday: return "Wed"; case DayOfWeek.Thursday: return "Thu"; case DayOfWeek.Friday: return "Fri"; default: return "Sat"; }
		}
		public static string Sessions(_MtfMath.Session[] s)
		{
			if (s == null) return "n=0";
			var sb = new StringBuilder("n=" + Int(s.Length));
			for (int i = 0; i < s.Length; i++) sb.Append(i == 0 ? " " : "; ").Append(Day3(s[i].StartDay)).Append(' ').Append(Hm(s[i].StartTime)).Append('→').Append(Day3(s[i].EndDay)).Append(' ').Append(Hm(s[i].EndTime));
			return sb.ToString();
		}
	}

	/// <summary>Contract-month bit mask: bit (month - 1). Letters FGHJKMNQUVXZ.</summary>
	public static class MonthMask
	{
		public const string Codes = "FGHJKMNQUVXZ";
		public const int All = 0xFFF;
		/// <summary>Letters → mask. Called ONLY on the static preset literals of InstrumentPresets.s_rows (type initialiser: no logger in
		/// scope, so no Error line; a bad literal fails InstrumentTests T8 at type init, never a chart). Never call it on user or config
		/// text: InstrumentConfig.overrides carries a mask, which InstrumentPresetRow.Validate range-checks.</summary>
		public static int Of(string letters)
		{
			int m = 0;
			foreach (char c in letters ?? "") { int i = Codes.IndexOf(c); if (i < 0) throw new ArgumentException("month code " + c); m |= 1 << i; }
			return m;
		}
		public static bool Has(int mask, int month) { return month >= 1 && month <= 12 && (mask & (1 << (month - 1))) != 0; }
		public static string Text(int mask)
		{
			var sb = new StringBuilder();
			for (int i = 0; i < 12; i++) if ((mask & (1 << i)) != 0) sb.Append(Codes[i]);
			return sb.ToString();
		}
	}

	/// <summary>§5.2 / §8.1 one preset row: exchange facts only, no session times. Immutable once built.</summary>
	public sealed class InstrumentPresetRow
	{
		public readonly string root;
		public readonly EAssetClass assetClass;
		public readonly double tick, bigPointValue;
		public readonly string currency;
		public readonly int contractMonths;
		public readonly EExpiryRule? expiry;   // null = no expiry rule (a Stock / ETF row, T-S1a); a Future row always carries one (Validate)
		public readonly ERollRule? roll;       // null = no roll rule (as expiry)
		public readonly int rollDays;
		public readonly ECalendar calendar;
		public readonly string cluster, source, verify;   // verify: null = sourced; else the open VERIFY items of the row
		public InstrumentPresetRow(string root, EAssetClass cls, double tick, double bigPointValue, string currency, int contractMonths, EExpiryRule? expiry,
			ERollRule? roll, int rollDays, ECalendar calendar, string cluster, string source, string verify)
		{
			this.root = root; assetClass = cls; this.tick = tick; this.bigPointValue = bigPointValue; this.currency = currency; this.contractMonths = contractMonths;
			this.expiry = expiry; this.roll = roll; this.rollDays = rollDays; this.calendar = calendar; this.cluster = cluster; this.source = source; this.verify = verify;
		}
		public string Validate()
		{
			var e = new List<string>();
			if (string.IsNullOrWhiteSpace(root) || root != root.Trim().ToUpperInvariant()) e.Add("root=" + (root ?? "null"));
			if (!(tick > 0) || double.IsInfinity(tick)) e.Add("tick=" + InstrumentText.Num(tick));
			if (!(bigPointValue > 0) || double.IsInfinity(bigPointValue)) e.Add("bigPointValue=" + InstrumentText.Num(bigPointValue));
			if (currency != "USD") e.Add("currency=" + (currency ?? "null"));
			if ((contractMonths & ~MonthMask.All) != 0 || (assetClass == EAssetClass.Future && contractMonths == 0)) e.Add("contractMonths=" + InstrumentText.Int(contractMonths));
			// a Future row is a listed contract (expiry and roll rule); a non-Future row (Stock / ETF presets, 2026-12-08) is not: no expiry, roll or contract months
			if (assetClass == EAssetClass.Future && (expiry == null || roll == null)) e.Add("expiry / roll (a Future row needs both)");
			if (assetClass != EAssetClass.Future && (expiry != null || roll != null || contractMonths != 0)) e.Add("expiry / roll / contractMonths (a " + InstrumentText.ClassName(assetClass) + " row has none)");
			if (rollDays < 0 || rollDays > 30) e.Add("rollDays=" + InstrumentText.Int(rollDays));
			// PR-M4 (R6, §11.1 item 1): every row carries an expiry rule, so it needs a business-day calendar; an override with
			// Observed / None is rejected here (unknown-field:config) instead of reaching Build's 'calendar' refusal
			if (InstrumentCalendars.BusinessDay(calendar) == null) e.Add("calendar=" + InstrumentText.CalendarName(calendar) + " (expiry / roll rules need a business-day calendar)");
			return e.Count == 0 ? null : "InstrumentPresetRow " + (root ?? "?") + ": " + string.Join(", ", e);
		}
		public string Canon()
		{
			return root + "|" + InstrumentText.ClassName(assetClass) + "|" + InstrumentText.Fact(tick) + "|" + InstrumentText.Fact(bigPointValue) + "|" + currency + "|" + MonthMask.Text(contractMonths)
				+ "|" + (expiry == null ? "-" : InstrumentText.ExpiryName(expiry.Value)) + "|" + (roll == null ? "-" : InstrumentText.RollName(roll.Value, rollDays)) + "|" + InstrumentText.CalendarName(calendar) + "|" + cluster;
		}
	}

	/// <summary>§8.1 futures presets (sources read 2026-11-02). Match on root AND class (§4.3 step 7). Adding a root = one row + sources.</summary>
	public static class InstrumentPresets
	{
		const string Eq = "HMUZ";
		static readonly InstrumentPresetRow[] s_rows = {
			new InstrumentPresetRow("ES", EAssetClass.Future, 0.25, 50, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdFridaySoq, ERollRule.EquityIndexCustomary, 0, ECalendar.CmeEquityIndex, "EQIDX",
				"CME ES specs; _EventCalendar RuleExpiryDate/RollDate", null),
			new InstrumentPresetRow("MES", EAssetClass.Future, 0.25, 5, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdFridaySoq, ERollRule.EquityIndexCustomary, 0, ECalendar.CmeEquityIndex, "EQIDX",
				"CME Micro E-mini FAQ", null),
			new InstrumentPresetRow("NQ", EAssetClass.Future, 0.25, 20, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdFridaySoq, ERollRule.EquityIndexCustomary, 0, ECalendar.CmeEquityIndex, "EQIDX",
				"CME Micro FAQ", "VERIFY roll vs vendor splice"),
			new InstrumentPresetRow("MNQ", EAssetClass.Future, 0.25, 2, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdFridaySoq, ERollRule.EquityIndexCustomary, 0, ECalendar.CmeEquityIndex, "EQIDX",
				"CME Micro FAQ", "VERIFY roll as NQ"),
			new InstrumentPresetRow("NES", EAssetClass.Future, 0.5, 0.5, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdFridaySoq, ERollRule.EquityIndexCustomary, 0, ECalendar.CmeEquityIndex, "EQIDX",
				"CME E-nano Equity Index FAQ (listed Aug 2026): $0.50 x S&P 500, tick 0.5 = $0.25", "VERIFY roll as ES; no 2024 data (listed Aug 2026)"),
			new InstrumentPresetRow("NNQ", EAssetClass.Future, 0.5, 0.2, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdFridaySoq, ERollRule.EquityIndexCustomary, 0, ECalendar.CmeEquityIndex, "EQIDX",
				"CME E-nano Equity Index FAQ (listed Aug 2026): $0.20 x Nasdaq-100, tick 0.5 = $0.10", "VERIFY roll as NQ; no 2024 data (listed Aug 2026)"),
			new InstrumentPresetRow("MYM", EAssetClass.Future, 1, 0.5, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdFridaySoq, ERollRule.EquityIndexCustomary, 0, ECalendar.CmeEquityIndex, "EQIDX",
				"CME Micro E-mini Dow (MYM) specs: $0.50/pt, tick 1.0 = $0.50", "VERIFY roll as YM (YM itself has no preset row; expiry / roll filled as the equity-index quarter)"),
			new InstrumentPresetRow("CL", EAssetClass.Future, 0.01, 1000, "USD", MonthMask.All, EExpiryRule.CL25thMinus3Bd, ERollRule.BusinessDaysBeforeExpiry, 2, ECalendar.CmeEnergy, "ENERGY",
				"CME CL specs; CME clearing notice chadv25-391 (CLF26 LTD 2025-12-19)", "VERIFY roll vs vendor splice"),
			new InstrumentPresetRow("MCL", EAssetClass.Future, 0.01, 100, "USD", MonthMask.All, EExpiryRule.CL25thMinus3Bd, ERollRule.BusinessDaysBeforeExpiry, 2, ECalendar.CmeEnergy, "ENERGY",
				"CME Micro WTI Crude Oil (MCL) specs: 100 bbl, tick 0.01 = $1.00", "VERIFY roll as CL"),
			new InstrumentPresetRow("GC", EAssetClass.Future, 0.10, 100, "USD", MonthMask.Of("GJMQVZ"), EExpiryRule.ThirdLastBd, ERollRule.BeforeFirstNotice, 1, ECalendar.CmeMetals, "METALS",
				"CME GC specs; CME GC fact card", "VERIFY roll (first notice = last business day of the prior month)"),
			new InstrumentPresetRow("MGC", EAssetClass.Future, 0.10, 10, "USD", MonthMask.Of("GJMQVZ"), EExpiryRule.ThirdLastBd, ERollRule.BeforeFirstNotice, 1, ECalendar.CmeMetals, "METALS",
				"CME Micro Gold (MGC) specs: 10 oz, tick 0.10 = $1.00", "VERIFY roll as GC"),
			new InstrumentPresetRow("ZN", EAssetClass.Future, 0.015625, 1000, "USD", MonthMask.Of(Eq), EExpiryRule.LastBdMinus7Bd, ERollRule.BeforeFirstNotice, 1, ECalendar.CmeRates, "RATES",
				"CME ZN specs; Barchart (ZNZ25 LTD 2025-12-19, FND 2025-11-28)", "VERIFY bigPointValue (not dumped)"),
			new InstrumentPresetRow("6E", EAssetClass.Future, 0.00005, 125000, "USD", MonthMask.Of(Eq), EExpiryRule.ThirdWedMinus2Bd, ERollRule.BusinessDaysBeforeExpiry, 5, ECalendar.CmeFx, "FX_EUR",
				"CME 6E specs; CME Rulebook ch. 261 / rule 26101.G; bpv CONFIRMED 01M6HTKV3SV1Q5QDXBFTCH8D3K.txt; roll 5 business days (~1 week) before expiry (Ettienne 2026-11-04)",
				null),
			// Stock / ETF presets (Confirmed by Ettienne 2026-12-08, "stock preset rows"): they exist so the cost floor is computed (a Stock cost row alone gave floor(Unknown src=no-preset)).
			// No expiry, roll rule or contract months (null / 0); the calendar is the NYSE business-day calendar (also the no-preset default for a stock); no cluster, so the
			// portfolio seed stays the root as before (PortfolioClusters.Seed), not EQIDX. tick 0.01 / bpv 1 are what MC reports for stocks (SPY fixture 01M6HSDC62GCMK5ZANKB61PD5T: minMove 1, priceScale 100, bpv 1).
			// Deviation from m-instr §9.2.5 T-S1a, which proposed deriving a stock floor from the detected tick instead of rows; rows were chosen (the row type now allows a null expiry / roll).
			new InstrumentPresetRow("SPY", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"MC stock SPY (ARCA): tick 0.01, bpv 1 (fixture 01M6HSDC62GCMK5ZANKB61PD5T)", null),
			new InstrumentPresetRow("AMD", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"Stock AMD (NASDAQ): tick 0.01, bpv 1 as every US stock in MC", "VERIFY detected tick 0.01 / bpv 1 on AMD in MC (no INSTR fixture dump yet)"),
			// #216 (Ettienne 2026-12-15): provisional stock / ETF rows so the LE-01..07 and other stock / ETF runs have a floor after T-C2. PLTR is deliberately left
			// without a preset and without a cost row: it is the native no-cost root for the unknown-field:cost throw check.
			new InstrumentPresetRow("QQQ", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("TQQQ", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("SQQQ", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("IWM", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("AAPL", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("SSO", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("UPRO", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("QLD", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("SPXU", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("XLF", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("XLE", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("MSFT", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("META", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
			new InstrumentPresetRow("JPM", EAssetClass.Stock, 0.01, 1, "USD", 0, null, null, 0, ECalendar.Nyse, null,
				"PROVISIONAL (2026-12-15): stock / ETF preset as SPY / AMD (tick 0.01, bpv 1) so the provisional cost floor is computed", "PROVISIONAL (2026-12-15): VERIFY detected tick 0.01 / bpv 1 in MC"),
		};

		public static IList<InstrumentPresetRow> Rows { get { return Array.AsReadOnly(s_rows); } }

		/// <summary>Exact root AND class match; null when none (no longest-prefix search: MES != ES, 6E != 6B).</summary>
		public static InstrumentPresetRow Find(string root, EAssetClass cls)
		{
			if (string.IsNullOrEmpty(root)) return null;
			foreach (var r in s_rows) if (r.assetClass == cls && string.Equals(r.root, root, StringComparison.Ordinal)) return r;
			return null;
		}

		/// <summary>§5.1 / §8.3 class constants: sizing unit, annualisation (FX 260 VERIFY), default calendar for roots without a preset.</summary>
		public static int SessionsPerYear(EAssetClass c) { return c == EAssetClass.Crypto ? 365 : c == EAssetClass.SpotFx ? 260 : 252; }
		public static ESizingUnit SizingUnit(EAssetClass c) { return c == EAssetClass.Future ? ESizingUnit.Contracts : c == EAssetClass.Stock ? ESizingUnit.Shares : ESizingUnit.Units; }
		public static ECalendar DefaultCalendar(EAssetClass c) { return c == EAssetClass.Stock ? ECalendar.Nyse : c == EAssetClass.Unsupported ? ECalendar.None : ECalendar.Observed; }
		/// <summary>Class-level VERIFY notes kept with the FX / crypto defaults (§4.5, §8.3).</summary>
		public static string ClassVerify(EAssetClass c)
		{
			// hasOvernight is fixed (PR-M4): StartDay != EndDay, so a Sun-Fri 17:00->17:00 FX template is overnight and a 00:00-24:00
			// single-day crypto template is not. What stays VERIFY is the class constants and the template as MC reports it (no MC run yet).
			if (c == EAssetClass.SpotFx) return "VERIFY sessionsPerYear 260; 24h template as MC reports it (hasOvernight = StartDay != EndDay: yes)";
			if (c == EAssetClass.Crypto) return "VERIFY 00:00-24:00 template as MC reports it (hasOvernight = StartDay != EndDay: no)";
			return null;
		}
	}

	/// <summary>§4.3 root resolution. MC's stored root (ASymbolInfo2.SymbolRoot) is primary; the class-aware parser is the fallback.</summary>
	public static class InstrumentRoot
	{
		public struct Result
		{
			public string Root, Source, Warning;   // Source "mc" | "parsed"; Warning = the INSTR root-crosscheck line or null
		}

		/// <summary>Steps 1–2, class aware: trim, leading '@', '#…' suffix, upper invariant; '/' removed for SpotFx only; stocks keep
		/// their share class (BRK.B); other classes: leading digits + letter run, final month letter dropped when the run has >= 2 letters
		/// and a digit follows (same rule as _MtfMath.SymbolRoot).</summary>
		public static string Parse(string name, EAssetClass cls)
		{
			if (string.IsNullOrEmpty(name)) return "";
			string s = name.Trim();
			if (s.Length > 0 && s[0] == '@') s = s.Substring(1);
			int hash = s.IndexOf('#');
			if (hash >= 0) s = s.Substring(0, hash);
			s = s.ToUpperInvariant();
			if (cls == EAssetClass.SpotFx) s = s.Replace("/", "");
			if (cls == EAssetClass.Stock)
			{
				int k = 0;
				while (k < s.Length && (char.IsLetterOrDigit(s[k]) || s[k] == '.' || s[k] == '-')) k++;
				return s.Substring(0, k).TrimEnd('.', '-');
			}
			int digits = 0;
			while (digits < s.Length && char.IsDigit(s[digits])) digits++;
			int i = digits;
			while (i < s.Length && char.IsLetter(s[i])) i++;
			if (i - digits >= 2 && i < s.Length && char.IsDigit(s[i]) && MonthMask.Codes.IndexOf(s[i - 1]) >= 0) i--;
			return s.Substring(0, i);
		}

		/// <summary>MC root primary unless the host reports eMTPA_SF_Root unsupported (typed test in &lt;instr-mc-fields&gt;) or it is blank.
		/// Both roots empty → Error + throw unknown-field:root. A differing parse gives the Warning text; MC wins.</summary>
		public static Result Resolve(string name, EAssetClass cls, string mcRoot, bool mcRootUnsupported, string engine, string sessionName, Action<string> errorSink)
		{
			var r = Pick(name, cls, mcRoot, mcRootUnsupported);
			if (string.IsNullOrEmpty(r.Root))
				InstrumentError.Fail(errorSink, new InstrumentSubject(engine, name, cls, "", sessionName), InstrumentReason.UnknownField("root"), "SymbolRoot empty and the name gives no root", InstrumentReason.ActionQuoteManager);
			return r;
		}

		/// <summary>The root Resolve would return, without the refusal (Root "" when there is none). Build uses it to run the
		/// cross-checks before the other refusals (PR-M3 review).</summary>
		public static Result Pick(string name, EAssetClass cls, string mcRoot, bool mcRootUnsupported)
		{
			string parsed = Parse(name, cls);
			bool useMc = !mcRootUnsupported && !string.IsNullOrWhiteSpace(mcRoot);
			var r = new Result();
			if (useMc)
			{
				r.Root = mcRoot.Trim().ToUpperInvariant(); r.Source = "mc";
				if (cls == EAssetClass.SpotFx) r.Root = r.Root.Replace("/", "");   // the Spot-FX "/" rule applies to MC's root too (EURUSD)
				if (parsed.Length > 0 && !_MtfMath.SameRoot(r.Root, parsed))
					r.Warning = "INSTR root-crosscheck mc(" + r.Root + ") parsed(" + parsed + ") name(" + (name ?? "") + ")";
			}
			else { r.Root = parsed ?? ""; r.Source = "parsed"; }
			return r;
		}

		/// <summary>§4.4 B1: SymbolExpiry is a placeholder unless strictly inside (1900-01-01, 2038-01-01).</summary>
		public static readonly DateTime ExpiryPlaceholderLow = new DateTime(1900, 1, 1), ExpiryPlaceholderHigh = new DateTime(2038, 1, 1);
		public static bool UsableExpiry(DateTime symbolExpiry) { return symbolExpiry > ExpiryPlaceholderLow && symbolExpiry < ExpiryPlaceholderHigh; }
	}

	/// <summary>§4.3 cross-checks. Relative tolerance 1e-9 (covers MC's binary priceScale, e.g. @6E 99999.999999999985).</summary>
	public static class InstrumentChecks
	{
		public const double RelTol = 1e-9;
		public static bool Close(double a, double b) { return Math.Abs(a - b) <= RelTol * Math.Max(Math.Abs(a), Math.Abs(b)); }

		/// <summary>MC-internal: ASymbolInfo2.PriceScale × Info.PriceScale = 1 ±1e-9 relative, BigPointValue equal.</summary>
		public static void McInternal(double structPriceScale, double infoPriceScale, double structBpv, double infoBpv, InstrumentSubject s, Action<string> errorSink)
		{
			double x = structPriceScale * infoPriceScale;
			if (!(Math.Abs(x - 1.0) <= RelTol))
				InstrumentError.Fail(errorSink, s, InstrumentReason.MismatchMcPriceScale, "ASymbolInfo2.PriceScale " + InstrumentText.Num(structPriceScale) + " × Info.PriceScale " + InstrumentText.Num(infoPriceScale)
					+ " = " + InstrumentText.Num(x) + ", expected 1 ±1e-9", InstrumentReason.ActionQuoteManager);
			if (!(structBpv == infoBpv))
				InstrumentError.Fail(errorSink, s, InstrumentReason.MismatchMcBigPointValue, "ASymbolInfo2.BigPointValue " + InstrumentText.Num(structBpv) + " vs Info.BigPointValue " + InstrumentText.Num(infoBpv),
					InstrumentReason.ActionQuoteManager);
		}

		/// <summary>tick = MinMove / Info.PriceScale; must be > 0 and finite.</summary>
		public static double Tick(double minMove, double infoPriceScale, InstrumentSubject s, Action<string> errorSink)
		{
			double t = infoPriceScale > 0 ? minMove / infoPriceScale : 0;
			if (!(t > 0) || double.IsInfinity(t) || double.IsNaN(t))
				InstrumentError.Fail(errorSink, s, InstrumentReason.Tick, "MinMove " + InstrumentText.Num(minMove) + " / PriceScale " + InstrumentText.Num(infoPriceScale), InstrumentReason.ActionQuoteManager);
			return t;
		}

		/// <summary>§4.3 step 8: detected tick and BPV equal the preset within 1e-9 relative.</summary>
		public static void Preset(InstrumentPresetRow p, double tick, double bpv, InstrumentSubject s, Action<string> errorSink)
		{
			if (p == null) return;
			if (!Close(tick, p.tick))
				InstrumentError.Fail(errorSink, s, InstrumentReason.MismatchTick, "detected " + InstrumentText.Num(tick) + " vs preset " + InstrumentText.Num(p.tick), "Fix the symbol in QuoteManager or set InstrumentConfig.overrides");
			if (!Close(bpv, p.bigPointValue))
				InstrumentError.Fail(errorSink, s, InstrumentReason.MismatchBigPointValue, "detected " + InstrumentText.Num(bpv) + " vs preset " + InstrumentText.Num(p.bigPointValue), "Fix the symbol in QuoteManager or set InstrumentConfig.overrides");
		}
	}

	/// <summary>§5.1 CostModel: round trip in integer cents; Known = false when InstrumentConfig.costs has no entry for CostKey(class, root).</summary>
	public struct CostModel
	{
		public readonly long roundTripCents;
		public readonly string source;
		public readonly bool known;
		public CostModel(long roundTripCents, string source) { this.roundTripCents = roundTripCents; this.source = source; known = true; }
		public static CostModel Unknown { get { return new CostModel(); } }
		public string Text() { return known ? InstrumentText.Int(roundTripCents / 100) + "." + (roundTripCents % 100).ToString("00", CultureInfo.InvariantCulture) + " src=" + (source ?? "?") : "Unknown"; }

		/// <summary>§9.4: tickValueCents = tick × bpv × 100 must be within 1e-6 of an integer (else Error + throw mismatch:tickValue);
		/// floor = ceil(roundTripCents × 10 / tickValueCents) in long arithmetic, (a + b − 1) / b. ES 1700 → 14, MES 250 → 20.</summary>
		public static int FloorTicks(long roundTripCents, double tick, double bigPointValue, InstrumentSubject s, Action<string> errorSink)
		{
			double tvc = tick * bigPointValue * 100.0;
			double r = Math.Round(tvc);
			if (!(Math.Abs(tvc - r) <= 1e-6) || r < 1)
				InstrumentError.Fail(errorSink, s, InstrumentReason.MismatchTickValue, "tickValueCents " + InstrumentText.Num(tvc) + " is not an integer", "Set an integer-cent cost floor for " + (s.Root ?? "?"));
			if (roundTripCents < 0)
				InstrumentError.Fail(errorSink, s, InstrumentReason.UnknownField("cost"), "roundTripCents " + InstrumentText.Int(roundTripCents), "add a preset row / cost for " + (s.Root ?? "?"));
			long b = (long)r, a = checked(roundTripCents * 10);
			return checked((int)((a + b - 1) / b));
		}

		/// <summary>M7. Stop price at least floorDistance away from entry, on the structural stop's side. A floor inside the structural stop leaves the stop where it is.</summary>
		public static double WidenedStop(double entry, double stop, double floorDistance)
		{
			double use = Math.Max(Math.Abs(entry - stop), floorDistance > 0 ? floorDistance : 0);
			return stop < entry ? entry - use : entry + use;
		}
	}

	/// <summary>§5.3 InstrumentConfig (protected on _CustomSignal; no inputs). PR-M4 D1: costs keyed by CostKey(class, root).</summary>
	public sealed class InstrumentConfig
	{
		public bool enabled = true;              // false: buildProfiles() skipped (no profiles, no refusals; host tick from MinMove / PriceScale)
		public bool applyCostFloor = false;      // PR-M7, opt-in (§9.3)
		public InstrumentPresetRow overrides = null;
		/// <summary>Round trip per contract (Future) or per share (Stock), integer cents. The method is IBKR commission + exchange / NFA fees for both sides, plus one tick of
		/// slippage per round trip for futures (0.5 tick per side); stocks use one $0.01 tick per side. Published IBKR schedule at ≤ 1,000 contracts / month, not account-verified.
		///   ES   1700 = 2 × $2.25 + one $12.50 tick (Ettienne 2026-10-31 / 11-01).
		///   MES   250 = 2 × ($0.25 + $0.35 + ~$0.02) + one $1.25 tick (Ettienne 2026-11-01).
		///   NQ    948 = 2 × ($0.85 IBKR + $1.38 CME + $0.01 NFA = $2.24) + one $5.00 tick     → floor 19 ticks (4.75 pts). Confirmed by Ettienne 2026-12-08.
		///   MNQ   172 = 2 × ($0.25 IBKR + $0.35 CME + $0.01 NFA = $0.61) + one $0.50 tick     → floor 35 ticks (8.75 pts). Confirmed by Ettienne 2026-12-08.
		///   SPY     3 = per share: IBKR Pro Fixed 2 × $0.005 + one $0.01 tick per side ($0.02) = $0.03 (TAF, CAT, SEC fee left out) → floor 30 ticks ($0.30). Confirmed by Ettienne 2026-12-08.
		///   AMD     3 = as SPY.                                                                                                       → floor 30 ticks ($0.30). Confirmed by Ettienne 2026-12-08.
		///   CL   1472 = IBKR $1.70 + NYMEX $3.00 + NFA $0.02 + one $10 tick of slippage → floor 15 ticks ($0.15). Figure confirmed by Ettienne 2026-11-05; row confirmed 2026-11-22 (m-instr §9.1); added 2026-12-08 (Ettienne: "Follow your recommendations").
		///   6E   1117 = $11.17 round trip → floor 18 ticks (18 × $6.25 = $112.50). Row confirmed by Ettienne 2026-11-22 (m-instr §9.1); Ettienne 2026-12-08 14:47 ET: "Make 6E $11.17 round trip".
		/// A stock row is a whole-cent figure until the tenths-of-a-cent unit lands (m-instr §9.1 rule 2, T-C1b: then 30 mills each). m-instr §9.1 / §9.2 has the derivation and sources.</summary>
		public Dictionary<string, long> costs = new Dictionary<string, long>(StringComparer.Ordinal) {
			{ CostKey(EAssetClass.Future, "ES"), 1700 }, { CostKey(EAssetClass.Future, "MES"), 250 },
			{ CostKey(EAssetClass.Future, "NQ"), 948 }, { CostKey(EAssetClass.Future, "MNQ"), 172 },
			{ CostKey(EAssetClass.Future, "CL"), 1472 }, { CostKey(EAssetClass.Future, "6E"), 1117 },
			{ CostKey(EAssetClass.Stock, "SPY"), 3 }, { CostKey(EAssetClass.Stock, "AMD"), 3 },
			// #216 PROVISIONAL (2026-12-15): IBKR fixed fee + 1 tick slippage, not account-verified. Each 3 cents per share, as SPY / AMD:
			// IBKR Pro Fixed 2 x $0.005 + one $0.01 tick per side ($0.02) = $0.03 -> floor 30 ticks ($0.30). No PLTR row (the native no-cost throw check root).
			{ CostKey(EAssetClass.Stock, "QQQ"), 3 }, { CostKey(EAssetClass.Stock, "TQQQ"), 3 }, { CostKey(EAssetClass.Stock, "SQQQ"), 3 },
			{ CostKey(EAssetClass.Stock, "IWM"), 3 }, { CostKey(EAssetClass.Stock, "AAPL"), 3 }, { CostKey(EAssetClass.Stock, "SSO"), 3 },
			{ CostKey(EAssetClass.Stock, "UPRO"), 3 }, { CostKey(EAssetClass.Stock, "QLD"), 3 }, { CostKey(EAssetClass.Stock, "SPXU"), 3 },
			{ CostKey(EAssetClass.Stock, "XLF"), 3 }, { CostKey(EAssetClass.Stock, "XLE"), 3 }, { CostKey(EAssetClass.Stock, "MSFT"), 3 },
			{ CostKey(EAssetClass.Stock, "META"), 3 }, { CostKey(EAssetClass.Stock, "JPM"), 3 } };
		public string costSource = "Ettienne 2026-10-31";   // unchanged on purpose: it is printed in every INSTR cost(...) text and hashed in configHash; per-row dates are in the summary above
		public Dictionary<string, string> dataNotes = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>
		/// #159 margin rows (M-INSTR §9.3; Ettienne 2026-12-07: IBKR MAINTENANCE margin, separate long and short rows, one current figure for
		/// every test year): $ per contract (or per unit of quantity) in integer cents, keyed by CostKey(Future | SpotFx | Crypto, root). The
		/// shared sizer's allocation cap divides by the row that matches the trade direction (marginsLong for a long, marginsShort for a short).
		/// ThreeCap on a class that needs a row (future, spot FX, crypto) with no row fails loudly at StartCalc; never a fallback to price,
		/// notional or a default. A micro and a nano have their own rows. Stocks and ETFs have no row (entry price per share). Both rows are stored even
		/// when equal. Not part of Canon() or profileHash (PROPOSED P4), so no pin moves while nothing calls the sizer.
		/// </summary>
		/// <remarks>Source of the figures: Interactive Brokers "Futures &amp; FOPs Margin Requirements" (US residents, risk-based), column
		/// "Overnight Maintenance" (long) and "Short Overnight Maintenance" (short), read 2026-12-07:
		/// https://www.interactivebrokers.com/en/trading/margin-futures-fops.php?ex=us&amp;hm=us&amp;pm=0&amp;rgt=0&amp;rsk=1&amp;rst=101004100808080101
		/// The page carries no as-of date and IBKR says the figures change frequently. The overnight (not the intraday) column is used
		/// because intraday margin reverts to overnight before the close and is not offered on every product.</remarks>
		// Confirmed by Ettienne 2026-12-07 (P15): Overnight (not intraday) maintenance is the column stored.
		public Dictionary<string, long> marginsLong = new Dictionary<string, long>(StringComparer.Ordinal)
		{
			{ CostKey(EAssetClass.Future, "ES"), 2552404 },
			{ CostKey(EAssetClass.Future, "MES"), 255240 },
			{ CostKey(EAssetClass.Future, "NQ"), 4809887 },
			{ CostKey(EAssetClass.Future, "MNQ"), 480989 },
			{ CostKey(EAssetClass.Future, "NES"), 25524 },
			{ CostKey(EAssetClass.Future, "NNQ"), 48099 },
			{ CostKey(EAssetClass.Future, "CL"), 1500000 },
			{ CostKey(EAssetClass.Future, "GC"), 3811476 },
			{ CostKey(EAssetClass.Future, "ZN"), 187505 },
			{ CostKey(EAssetClass.Future, "6E"), 290592 },
		};

		/// <summary>#159: the short-side maintenance margin rows (same keys as marginsLong; see its remarks for the source).</summary>
		public Dictionary<string, long> marginsShort = new Dictionary<string, long>(StringComparer.Ordinal)
		{
			{ CostKey(EAssetClass.Future, "ES"), 2552404 },
			{ CostKey(EAssetClass.Future, "MES"), 255240 },
			{ CostKey(EAssetClass.Future, "NQ"), 4805030 },
			{ CostKey(EAssetClass.Future, "MNQ"), 480503 },
			{ CostKey(EAssetClass.Future, "NES"), 25524 },
			{ CostKey(EAssetClass.Future, "NNQ"), 48050 },
			{ CostKey(EAssetClass.Future, "CL"), 1500000 },
			{ CostKey(EAssetClass.Future, "GC"), 3811476 },
			{ CostKey(EAssetClass.Future, "ZN"), 187505 },
			{ CostKey(EAssetClass.Future, "6E"), 290592 },
		};

		const string IbkrMarginSource = "IBKR Futures & FOPs Margin Requirements, Overnight Maintenance / Short Overnight Maintenance, read 2026-12-07 (https://www.interactivebrokers.com/en/trading/margin-futures-fops.php)";
		/// <summary>Confirmed by Ettienne 2026-12-07 (estimate): NES / NNQ margins are 1/100 of the ES / NQ IBKR overnight maintenance rows, rounded to cents. Not taken from the IBKR NES / NNQ lines.</summary>
		const string NanoMarginSource = "Estimate: 1/100 of ES/NQ per Ettienne 2026-12-07";

		/// <summary>#159: the source of each margin key (printed on the sizer's start line, not hashed). Every key in marginsLong / marginsShort needs one.</summary>
		public Dictionary<string, string> marginSources = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ CostKey(EAssetClass.Future, "ES"), IbkrMarginSource },
			{ CostKey(EAssetClass.Future, "MES"), IbkrMarginSource },
			{ CostKey(EAssetClass.Future, "NQ"), IbkrMarginSource },
			{ CostKey(EAssetClass.Future, "MNQ"), IbkrMarginSource },
			{ CostKey(EAssetClass.Future, "NES"), NanoMarginSource },
			{ CostKey(EAssetClass.Future, "NNQ"), NanoMarginSource },
			{ CostKey(EAssetClass.Future, "CL"), IbkrMarginSource },
			{ CostKey(EAssetClass.Future, "GC"), IbkrMarginSource },
			{ CostKey(EAssetClass.Future, "ZN"), IbkrMarginSource },
			{ CostKey(EAssetClass.Future, "6E"), IbkrMarginSource },
		};

		/// <summary>#159: classes that carry a margin row (stocks and ETFs size on price per share; Index is not tradable).</summary>
		public static bool MarginClass(EAssetClass cls) { return cls == EAssetClass.Future || cls == EAssetClass.SpotFx || cls == EAssetClass.Crypto; }

		/// <summary>#159: the maintenance margin row for (cls, root) in cents for the trade direction (side &gt; 0 long, else short), or -1 when there is none.</summary>
		public long MarginCentsFor(EAssetClass cls, string root, int side)
		{
			long c;
			var d = side > 0 ? marginsLong : marginsShort;
			return d != null && root != null && MarginClass(cls) && d.TryGetValue(CostKey(cls, root), out c) ? c : -1;
		}

		/// <summary>#159: the source text of the row, or null.</summary>
		public string MarginSourceFor(EAssetClass cls, string root)
		{
			string s;
			return marginSources != null && root != null && marginSources.TryGetValue(CostKey(cls, root), out s) ? s : null;
		}

		/// <summary>The classes a cost row may name (Unsupported never has a profile, so it has no key).</summary>
		static readonly EAssetClass[] s_costClasses = { EAssetClass.Future, EAssetClass.Stock, EAssetClass.SpotFx, EAssetClass.Crypto, EAssetClass.Index };

		/// <summary>D1 (Ettienne 2026-11-04): "&lt;Class&gt;:&lt;ROOT&gt;", Class as InstrumentText.ClassName prints it, ROOT the resolved root
		/// (INSTR root(...)). The only way keys are built; no code parses a class name back from text.</summary>
		public static string CostKey(EAssetClass cls, string root) { return InstrumentText.ClassName(cls) + ":" + (root ?? ""); }

		/// <summary>True when key == CostKey(c, r) for some class c != Unsupported and a non-empty, trimmed, uppercase root r.</summary>
		public static bool ValidCostKey(string key)
		{
			if (key == null) return false;
			foreach (var c in s_costClasses)
			{
				string prefix = CostKey(c, "");
				if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;
				string r = key.Substring(prefix.Length);
				return r.Length > 0 && r == r.Trim().ToUpperInvariant() && r.IndexOf(':') < 0 && key == CostKey(c, r);
			}
			return false;
		}

		public string Validate()
		{
			var e = new List<string>();
			if (costs == null) e.Add("costs null");
			else foreach (var kv in costs)
				{
					if (!ValidCostKey(kv.Key)) e.Add("costs key " + (kv.Key ?? "null") + " (expected <Class>:<ROOT>, e.g. " + CostKey(EAssetClass.Future, "ES") + ")");
					if (kv.Value <= 0) e.Add("costs " + kv.Key + "=" + InstrumentText.Int(kv.Value));
				}
			if (dataNotes == null) e.Add("dataNotes null");
			ValidateMargins(e, "marginsLong", marginsLong);
			ValidateMargins(e, "marginsShort", marginsShort);
			if (marginsLong != null && marginsShort != null)
			{
				foreach (var k in marginsLong.Keys) if (!marginsShort.ContainsKey(k)) e.Add("marginsShort missing " + k + " (a long row needs its short row; equal figures are stored twice)");
				foreach (var k in marginsShort.Keys) if (!marginsLong.ContainsKey(k)) e.Add("marginsLong missing " + k + " (a short row needs its long row; equal figures are stored twice)");
			}
			if (marginSources == null) e.Add("marginSources null");
			else foreach (var d in new[] { marginsLong, marginsShort })
				if (d != null) foreach (var k in d.Keys) { string s; if (!marginSources.TryGetValue(k, out s) || string.IsNullOrWhiteSpace(s)) e.Add("marginSources missing " + k); }
			if (overrides != null) { string o = overrides.Validate(); if (o != null) e.Add("overrides: " + o); }
			return e.Count == 0 ? null : "InstrumentConfig: " + string.Join(", ", e);
		}

		static void ValidateMargins(List<string> e, string field, Dictionary<string, long> rows)
		{
			if (rows == null) { e.Add(field + " null"); return; }
			foreach (var kv in rows)
			{   // #159: Future / SpotFx / Crypto rows only (a stock / ETF sizes on its price per share)
				bool ok = false;
				foreach (var c in s_costClasses) if (MarginClass(c) && ValidCostKey(kv.Key) && kv.Key.StartsWith(CostKey(c, ""), StringComparison.Ordinal)) ok = true;
				if (!ok) e.Add(field + " key " + (kv.Key ?? "null") + " (expected " + CostKey(EAssetClass.Future, "<ROOT>") + ", " + CostKey(EAssetClass.SpotFx, "<ROOT>") + " or " + CostKey(EAssetClass.Crypto, "<ROOT>") + ")");
				if (kv.Value <= 0) e.Add(field + " " + kv.Key + "=" + InstrumentText.Int(kv.Value));
			}
		}

		/// <summary>Canonical config string. profileHash is NOT part of it (rev-3 Q7: profile facts stay outside every configHash).</summary>
		public string Canon()
		{
			var sb = new StringBuilder();
			sb.Append("instr:enabled=").Append(enabled ? 1 : 0).Append(";costFloor=").Append(applyCostFloor ? 1 : 0);
			sb.Append(";overrides=").Append(overrides == null ? "-" : overrides.Canon());
			sb.Append(";costs=[");
			if (costs != null) { var k = new List<string>(costs.Keys); k.Sort(StringComparer.Ordinal); foreach (var r in k) sb.Append(r).Append(':').Append(InstrumentText.Int(costs[r])).Append(','); }
			sb.Append("];costSrc=").Append(costSource ?? "").Append(";notes=[");
			if (dataNotes != null) { var k = new List<string>(dataNotes.Keys); k.Sort(StringComparer.Ordinal); foreach (var r in k) sb.Append(r).Append(':').Append(dataNotes[r]).Append(','); }
			sb.Append(']');
			return sb.ToString();
		}

		/// <summary>D1: reads only CostKey(cls, root); a row of another class is never used.</summary>
		public CostModel CostFor(EAssetClass cls, string root)
		{
			long c;
			return costs != null && root != null && cls != EAssetClass.Unsupported && costs.TryGetValue(CostKey(cls, root), out c) ? new CostModel(c, costSource) : CostModel.Unknown;
		}

		/// <summary>D1 class mismatch: the key of a same-root row under another class (first in class order), when the symbol's own
		/// class has none; else null.</summary>
		public string OtherClassCostKey(EAssetClass cls, string root)
		{
			if (costs == null || root == null || costs.ContainsKey(CostKey(cls, root))) return null;
			foreach (var c in s_costClasses) { if (c == cls) continue; string k = CostKey(c, root); if (costs.ContainsKey(k)) return k; }
			return null;
		}
	}

	/// <summary>Business-day calendars for the expiry / roll rules. CmeEquityIndex and NyseStandIn still use NYSE days
	/// (EventRules.IsNyseBusinessDay): equity-index expiry stays on that calendar, and NyseStandIn remains only for an override.
	/// CmeRates / CmeFx / CmeEnergy / CmeMetals use the 2016–2026 product table: a weekday that is not a full Globex close.
	/// A date outside that range refuses calendar (Error line when a sink is passed).</summary>
	public static class InstrumentCalendars
	{
		public const string NyseStandInNote = "calendar: NYSE stand-in (CME calendar pending M8)";
		public static bool IsProduct(ECalendar c)
		{
			return c == ECalendar.CmeRates || c == ECalendar.CmeFx || c == ECalendar.CmeEnergy || c == ECalendar.CmeMetals;
		}
		public static _CmeHolidays.Rules.Product.EGroup ProductGroup(ECalendar c)
		{
			switch (c)
			{
				case ECalendar.CmeRates: return _CmeHolidays.Rules.Product.EGroup.Rates;
				case ECalendar.CmeFx: return _CmeHolidays.Rules.Product.EGroup.Fx;
				case ECalendar.CmeEnergy: return _CmeHolidays.Rules.Product.EGroup.Energy;
				default: return _CmeHolidays.Rules.Product.EGroup.Metals;
			}
		}
		/// <summary>The calendar's business-day test; null when none is assigned (Observed / None).</summary>
		public static Func<DateTime, bool> BusinessDay(ECalendar c)
		{
			return ProductOrNyse(c, false, new InstrumentSubject("CAL", "", EAssetClass.Future, "?", ""), null);
		}
		static Func<DateTime, bool> ProductOrNyse(ECalendar c, bool hasSubject, InstrumentSubject s, Action<string> errorSink)
		{
			switch (c)
			{
				case ECalendar.CmeEquityIndex: case ECalendar.Nyse: case ECalendar.NyseStandIn: return EventRules.IsNyseBusinessDay;
				case ECalendar.CmeRates: case ECalendar.CmeFx: case ECalendar.CmeEnergy: case ECalendar.CmeMetals:
					var g = ProductGroup(c);
					var sub = hasSubject ? s : new InstrumentSubject("CAL", "", EAssetClass.Future, "?", "");
					return d =>
					{
						if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) return false;
						if (!_CmeHolidays.Rules.Product.Covers(d))
							InstrumentError.Fail(errorSink, sub, InstrumentReason.Calendar,
								"date " + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is outside the verified CME product calendar 2016-2026",
								"the table covers 2016-01-01 through 2026-12-31");
						return !_CmeHolidays.Rules.Product.Of(d, g).Closed;
					};
				default: return null;
			}
		}
		/// <summary>Log note for a stand-in calendar (printed on the INSTR line); null otherwise.</summary>
		public static string Note(ECalendar c) { return c == ECalendar.NyseStandIn ? NyseStandInNote : null; }
		/// <summary>BusinessDay(c), required: no calendar assigned → Error line, then throw 'calendar' (R6 / §6.4 S4).</summary>
		public static Func<DateTime, bool> Require(ECalendar c, InstrumentSubject s, Action<string> errorSink)
		{
			Func<DateTime, bool> bd = ProductOrNyse(c, true, s, errorSink);
			if (bd == null) InstrumentError.Fail(errorSink, s, InstrumentReason.Calendar, "no business-day calendar assigned (calendar " + InstrumentText.CalendarName(c) + ") for the expiry/roll rules", "assign a calendar to the preset");
			return bd;
		}
	}

	/// <summary>GX date-aware flat-by (owner 2026-11-22: "Yes, fix GX for early closes"). One trading date of the profile's calendar:
	/// Closed, or the early session end in US Eastern (the earlier of the holiday halt and the early RTH close), null on a regular day.
	/// CmeEquityIndex reads _CmeHolidays.Rules.Get (VPF-6, any year). CmeRates / CmeFx / CmeEnergy / CmeMetals read the M8 product
	/// table for 2016-2026 and are regular outside it. Nyse / NyseStandIn read the NYSE closures and the 13:00 ET half days
	/// (_NyseHolidays.Rules). Observed / None have no holiday calendar and are always regular.</summary>
	public static class InstrumentFlatCalendar
	{
		public struct Day
		{
			public bool Closed;
			public TimeSpan? EndEt;
			public string Name;
		}

		public static Day Of(ECalendar c, DateTime date)
		{
			DateTime d = date.Date;
			switch (c)
			{
				case ECalendar.CmeEquityIndex:
					return FromCme(_CmeHolidays.Rules.Get(d));
				case ECalendar.CmeRates: case ECalendar.CmeFx: case ECalendar.CmeEnergy: case ECalendar.CmeMetals:
					if (!_CmeHolidays.Rules.Product.Covers(d)) return new Day();
					return FromCme(_CmeHolidays.Rules.Product.Of(d, InstrumentCalendars.ProductGroup(c)));
				case ECalendar.Nyse: case ECalendar.NyseStandIn:
					if (_NyseHolidays.Rules.Holidays(d.Year).Contains(d)) return new Day { Closed = true, Name = "NYSE holiday" };
					string name;
					TimeSpan? early = _NyseHolidays.Rules.EarlyCloseEt(d, out name);
					return new Day { EndEt = early, Name = name };
				default:
					return new Day();
			}
		}

		static Day FromCme(_CmeHolidays.Rules.Day r)
		{
			if (r.Closed) return new Day { Closed = true, Name = r.Name };
			TimeSpan? end = r.HaltEt;
			if (r.RthCloseEt.HasValue && (!end.HasValue || r.RthCloseEt.Value < end.Value)) end = r.RthCloseEt;
			return new Day { EndEt = end, Name = end.HasValue ? r.Name : null };
		}
	}

	/// <summary>§8.2 expiry / roll rule arithmetic. isBusinessDay is injected and REQUIRED (R6 / §6.4 S4: no silent weekday fallback;
	/// a missing calendar refuses with reason 'calendar'). Callers pass InstrumentCalendars.Require(profile.calendar) (= the profile's
	/// isBusinessDay); CL/GC/ZN/6E use the NYSE stand-in until PR-M8. Contract = (year, month).</summary>
	public static class InstrumentRules
	{
		/// <summary>Monday-before-third-Friday cutover (= EventRules.RollRuleMondayFrom; pinned equal by InstrumentTests).</summary>
		public static readonly DateTime EquityRollMondayFrom = new DateTime(2022, 4, 1);

		/// <summary>The business-day calendar is required: null logs the Error line and throws 'calendar'.</summary>
		static Func<DateTime, bool> requireCalendar(Func<DateTime, bool> isBusinessDay, InstrumentSubject s, Action<string> errorSink)
		{
			if (isBusinessDay == null) InstrumentError.Fail(errorSink, s, InstrumentReason.Calendar, "no business-day calendar for the expiry/roll rules", "supply the instrument's exchange calendar");
			return isBusinessDay;
		}

		public static DateTime Nth(int y, int m, DayOfWeek d, int n) { DateTime f = new DateTime(y, m, 1); return f.AddDays(((int)d - (int)f.DayOfWeek + 7) % 7 + 7 * (n - 1)); }
		public static DateTime ThirdFriday(int y, int m) { return Nth(y, m, DayOfWeek.Friday, 3); }
		static DateTime prevOrSelf(DateTime d, Func<DateTime, bool> bd) { d = d.Date; while (!bd(d)) d = d.AddDays(-1); return d; }
		static DateTime back(DateTime d, int n, Func<DateTime, bool> bd) { d = d.Date; for (int c = 0; c < n;) { d = d.AddDays(-1); if (bd(d)) c++; } return d; }
		static DateTime lastBd(int y, int m, Func<DateTime, bool> bd) { return prevOrSelf(new DateTime(y, m, DateTime.DaysInMonth(y, m)), bd); }

		public static DateTime Expiry(EExpiryRule rule, int y, int m, Func<DateTime, bool> isBusinessDay, InstrumentSubject s, Action<string> errorSink)
		{
			Func<DateTime, bool> bd = requireCalendar(isBusinessDay, s, errorSink);
			switch (rule)
			{
				case EExpiryRule.ThirdFridaySoq: return prevOrSelf(ThirdFriday(y, m), bd);
				case EExpiryRule.CL25thMinus3Bd:
				{
					DateTime p = new DateTime(y, m, 1).AddMonths(-1), d25 = new DateTime(p.Year, p.Month, 25);
					return back(d25, bd(d25) ? 3 : 4, bd);
				}
				case EExpiryRule.ThirdLastBd: return back(lastBd(y, m, bd), 2, bd);
				case EExpiryRule.LastBdMinus7Bd: return back(lastBd(y, m, bd), 7, bd);
				default: return back(Nth(y, m, DayOfWeek.Wednesday, 3), 2, bd);
			}
		}

		/// <summary>Nominal contract date used as the per-contract key and for "next contract": the unadjusted third Friday for
		/// ThirdFridaySoq (as _RollDetector.SeriesWindow), else the expiry.</summary>
		public static DateTime Nominal(EExpiryRule rule, int y, int m, Func<DateTime, bool> isBusinessDay, InstrumentSubject s, Action<string> errorSink)
		{
			requireCalendar(isBusinessDay, s, errorSink);
			return rule == EExpiryRule.ThirdFridaySoq ? ThirdFriday(y, m) : Expiry(rule, y, m, isBusinessDay, s, errorSink);
		}

		/// <summary>Roll date of contract (y, m); null for ERollRule.None. First notice (BeforeFirstNotice) = last business day of the
		/// month before the contract month (VERIFY per root).</summary>
		public static DateTime? Roll(InstrumentPresetRow p, int y, int m, Func<DateTime, bool> isBusinessDay, InstrumentSubject s, Action<string> errorSink)
		{
			Func<DateTime, bool> bd = requireCalendar(isBusinessDay, s, errorSink);
			switch (p.roll)
			{
				case ERollRule.EquityIndexCustomary: { DateTime f = ThirdFriday(y, m); return f >= EquityRollMondayFrom ? f.AddDays(-4) : f.AddDays(-8); }
				case ERollRule.BusinessDaysBeforeExpiry: return back(Expiry(p.expiry.Value, y, m, bd, s, errorSink), p.rollDays, bd);
				case ERollRule.BeforeFirstNotice: { DateTime pm = new DateTime(y, m, 1).AddMonths(-1); return back(lastBd(pm.Year, pm.Month, bd), p.rollDays, bd); }
				default: return null;
			}
		}

		/// <summary>The listed contract (in p.contractMonths) whose nominal date is the first on/after day.</summary>
		public static void ContractFor(InstrumentPresetRow p, DateTime day, Func<DateTime, bool> isBusinessDay, InstrumentSubject s, Action<string> errorSink, out int year, out int month)
		{
			requireCalendar(isBusinessDay, s, errorSink);
			DateTime d = day.Date; int y = d.Year, m = d.Month;
			for (int k = 0; k < 24; k++)
			{
				if (MonthMask.Has(p.contractMonths, m) && Nominal(p.expiry.Value, y, m, isBusinessDay, s, errorSink) >= d) { year = y; month = m; return; }
				if (++m > 12) { m = 1; y++; }
			}
			year = 0; month = 0;
			InstrumentError.Fail(errorSink, s, InstrumentReason.Months, "no listed contract month within 24 months of " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " for " + p.root, "check the preset's contract months");
		}

		/// <summary>MI-T6 generalised SeriesWindow: [Monday, Friday] of the week holding the roll date of the next contract (nominal
		/// date on/after tradingDay). expiry = that contract's nominal date (latch key). ES = _RollDetector.SeriesWindow.</summary>
		public static bool SeriesWindow(InstrumentPresetRow p, DateTime tradingDay, Func<DateTime, bool> isBusinessDay, InstrumentSubject s, Action<string> errorSink, out DateTime expiry)
		{
			int y, m; ContractFor(p, tradingDay, isBusinessDay, s, errorSink, out y, out m);
			expiry = Nominal(p.expiry.Value, y, m, isBusinessDay, s, errorSink);
			DateTime? r = Roll(p, y, m, isBusinessDay, s, errorSink);
			if (r == null) return false;
			DateTime rule = r.Value, from = rule.AddDays(-(((int)rule.DayOfWeek + 6) % 7)), d = tradingDay.Date;
			return d >= from && d <= from.AddDays(4);
		}

		/// <summary>M5 §6.4 S5: a roll consumer needs a preset expiry, a roll rule other than None, listed contract months and a
		/// business-day calendar. Missing → Error line, then throw unknown-field:roll. Action text is the S5 sentence.</summary>
		public static bool HasRollFacts(InstrumentProfile p)
		{
			return p != null && p.expiry.HasValue && p.roll.HasValue && p.roll.Value != ERollRule.None && p.contractMonths != 0 && p.isBusinessDay != null;
		}

		public static void RequireRollFacts(InstrumentProfile p, string engine, Action<string> errorSink)
		{
			string eng = string.IsNullOrEmpty(engine) ? "ROLL" : engine;
			InstrumentSubject s = p == null ? new InstrumentSubject(eng, "", EAssetClass.Future, "?", "") : p.Subject(eng);
			string action = "add a preset row / cost for " + (string.IsNullOrEmpty(s.Root) ? "?" : s.Root);
			if (p == null || !p.expiry.HasValue || !p.roll.HasValue || p.contractMonths == 0 || p.isBusinessDay == null)
				InstrumentError.Fail(errorSink, s, InstrumentReason.UnknownField("roll"), "no preset expiry, roll rule, contract months, or business-day calendar", action);
			if (p.roll.Value == ERollRule.None)
				InstrumentError.Fail(errorSink, s, InstrumentReason.UnknownField("roll"), "roll rule is None", action);
		}

		/// <summary>ES/MES/NQ/MNQ shape: ThirdFridaySoq + EquityIndexCustomary + CmeEquityIndex + the ES month mask. Those keep
		/// EventRules.ExpiryDate / RollDate / nextQuarterlyExpiry (the adjusted-Friday path). Any other shape uses InstrumentRules.</summary>
		public static bool IsEquityIndexQuarterly(InstrumentProfile p)
		{
			if (p == null || p.expiry != EExpiryRule.ThirdFridaySoq || p.roll != ERollRule.EquityIndexCustomary || p.calendar != ECalendar.CmeEquityIndex) return false;
			InstrumentPresetRow es = InstrumentPresets.Find("ES", EAssetClass.Future);
			return es != null && p.contractMonths == es.contractMonths;
		}

		/// <summary>M5 (Ettienne 2026-11-06): off or no profile → equity-index dates (the off switch and the ES/MES/NQ/MNQ shape).
		/// A profile with roll facts that is not that shape → Profile. Profile enforcement on and no roll facts → Unavailable
		/// (do not answer with the equity-index quarter).</summary>
		public static EOwnContractSource OwnSource(bool profilesOn, InstrumentProfile p)
		{
			if (!profilesOn || p == null || IsEquityIndexQuarterly(p)) return EOwnContractSource.EquityIndex;
			return HasRollFacts(p) ? EOwnContractSource.Profile : EOwnContractSource.Unavailable;
		}

		/// <summary>A preset row carrying the profile's roll facts. Tick / bpv fall back to 1 only so the row can be built; callers
		/// use the expiry / roll fields, not the prices. Requires <see cref="HasRollFacts"/>.</summary>
		public static InstrumentPresetRow RollRow(InstrumentProfile p)
		{
			return new InstrumentPresetRow(string.IsNullOrEmpty(p.root) ? "?" : p.root, p.assetClass, p.tick > 0 ? p.tick : 1, p.bigPointValue > 0 ? p.bigPointValue : 1,
				string.IsNullOrEmpty(p.currency) ? "USD" : p.currency, p.contractMonths, p.expiry.Value, p.roll.Value, p.rollDays, p.calendar, p.cluster ?? "", "profile", null);
		}

		/// <summary>M5 contract-year roll dates: the roll date of each listed contract whose contract month is in [yearFrom, yearTo].
		/// This is not calendar coverage. A roll can fall in the previous calendar year (CLF24 rolls 2023-12-15; that date is in the
		/// 2024 contract year and is absent from a 2023 contract year). The next January contract (CLF25 roll 2024-12-17) is not in
		/// the 2024 contract year. Equity-index quarterly dates equal EventRules.RollDate and fall inside the contract year, so the
		/// ES digest is unchanged. 1970..2100 is an overflow guard, not a market rule. An out-of-range or inverted pair refuses
		/// unknown-field:roll and tells the caller to fix the years (it does not ask for a preset). NyseStandIn is still a stand-in.</summary>
		public static void CollectRollDates(InstrumentProfile p, int yearFrom, int yearTo, string engine, Action<string> errorSink, ICollection<DateTime> into)
		{
			RequireRollFacts(p, engine, errorSink);
			string eng = string.IsNullOrEmpty(engine) ? "ROLL" : engine;
			InstrumentSubject s = p.Subject(eng);
			if (yearFrom < 1970 || yearTo > 2100 || yearTo < yearFrom)
				InstrumentError.Fail(errorSink, s, InstrumentReason.UnknownField("roll"), "contract-year range " + InstrumentText.Int(yearFrom) + ".." + InstrumentText.Int(yearTo) + " is inverted or outside 1970..2100", "pass yearFrom <= yearTo with both years inside 1970..2100");
			InstrumentPresetRow row = RollRow(p);
			int n = 0;
			for (int y = yearFrom; y <= yearTo; y++)
				for (int m = 1; m <= 12; m++)
				{
					if (!MonthMask.Has(p.contractMonths, m)) continue;
					DateTime? r = Roll(row, y, m, p.isBusinessDay, s, errorSink);
					if (r == null) continue;
					into.Add(r.Value.Date);
					n++;
				}
			if (n == 0)
				InstrumentError.Fail(errorSink, s, InstrumentReason.UnknownField("roll"), "no roll dates in " + InstrumentText.Int(yearFrom) + ".." + InstrumentText.Int(yearTo), "add a preset row / cost for " + s.Root);
		}

		/// <summary>T-R2 (sandbox Table migration): CollectRollDates over fixed contract years (the base's 2000-2035) without
		/// stepping outside the verified CME product calendar. CmeRates / CmeFx / CmeEnergy / CmeMetals refuse any date outside
		/// 2016-2026, so on those calendars a contract month is taken only when the month before it and the contract month itself
		/// are covered (every preset roll falls in that span: CL in the month before, GC / ZN before first notice, 6E in the month).
		/// For CL that is CLG16 .. CLZ26. Other calendars (CmeEquityIndex: ES / MES / NQ / MNQ) are exactly CollectRollDates.
		/// Returns the number of contract months skipped (0 off the product calendars).</summary>
		public static int CollectCoveredRollDates(InstrumentProfile p, int yearFrom, int yearTo, string engine, Action<string> errorSink, ICollection<DateTime> into)
		{
			if (p == null || !InstrumentCalendars.IsProduct(p.calendar)) { CollectRollDates(p, yearFrom, yearTo, engine, errorSink, into); return 0; }
			int from = yearFrom, to = yearTo, skipped = 0;
			RequireRollFacts(p, engine, errorSink);
			string eng = string.IsNullOrEmpty(engine) ? "ROLL" : engine;
			InstrumentSubject s = p.Subject(eng);
			if (yearFrom < 1970 || yearTo > 2100 || yearTo < yearFrom)
				InstrumentError.Fail(errorSink, s, InstrumentReason.UnknownField("roll"), "contract-year range " + InstrumentText.Int(yearFrom) + ".." + InstrumentText.Int(yearTo) + " is inverted or outside 1970..2100", "pass yearFrom <= yearTo with both years inside 1970..2100");
			InstrumentPresetRow row = RollRow(p);
			int n = 0;
			for (int y = from; y <= to; y++)
				for (int m = 1; m <= 12; m++)
				{
					if (!MonthMask.Has(p.contractMonths, m)) continue;
					DateTime first = new DateTime(y, m, 1);
					if (!_CmeHolidays.Rules.Product.Covers(first.AddMonths(-1)) || !_CmeHolidays.Rules.Product.Covers(first.AddMonths(1).AddDays(-1))) { skipped++; continue; }
					DateTime? r = Roll(row, y, m, p.isBusinessDay, s, errorSink);
					if (r == null) continue;
					into.Add(r.Value.Date);
					n++;
				}
			if (n == 0)
				InstrumentError.Fail(errorSink, s, InstrumentReason.UnknownField("roll"), "no roll dates in " + InstrumentText.Int(yearFrom) + ".." + InstrumentText.Int(yearTo) + " inside the product calendar", "add a preset row / cost for " + s.Root);
			return skipped;
		}
	}

	/// <summary>§4.5 derived session fields (MC-free) over the stream's Sessions list in session (= bar) time. Sessions are a weekly
	/// template; bar close t belongs to the session instance with start &lt; t &lt;= end. The trading-day key is the calendar date of
	/// that instance's end; an end at exactly 00:00 (24:00) keys to the day it closes (the previous date).</summary>
	public static class InstrumentSessions
	{
		public struct Hit
		{
			public int Index;              // index in the Sessions list
			public DateTime Start, End;    // this instance
			public DateTime Key;           // trading day
		}

		static TimeSpan duration(_MtfMath.Session s)
		{
			TimeSpan d = TimeSpan.FromDays((((int)s.EndDay - (int)s.StartDay) % 7 + 7) % 7) + s.EndTime - s.StartTime;
			if (d <= TimeSpan.Zero) d += TimeSpan.FromDays(7);
			return d;
		}
		public static DateTime KeyOfEnd(DateTime end) { return end.TimeOfDay == TimeSpan.Zero ? end.Date.AddDays(-1) : end.Date; }

		/// <summary>The session instance containing bar close t (start exclusive, end inclusive); false when none.</summary>
		public static bool Find(_MtfMath.Session[] sessions, DateTime t, out Hit hit)
		{
			hit = new Hit { Index = -1 };
			if (sessions == null) return false;
			DateTime week = t.Date.AddDays(-(int)t.DayOfWeek);
			for (int i = 0; i < sessions.Length; i++)
			{
				TimeSpan dur = duration(sessions[i]);
				for (int w = -7; w <= 0; w += 7)
				{
					DateTime st = week.AddDays(w + (int)sessions[i].StartDay) + sessions[i].StartTime, en = st + dur;
					if (st < t && t <= en) { hit.Index = i; hit.Start = st; hit.End = en; hit.Key = KeyOfEnd(en); return true; }
				}
			}
			return false;
		}

		/// <summary>tradingDayKey(t); a bar outside every session → Error + throw sessions:bar-outside (S1).</summary>
		public static DateTime TradingDayKey(_MtfMath.Session[] sessions, DateTime t, InstrumentSubject s, Action<string> errorSink)
		{
			Hit h;
			if (sessions == null || sessions.Length == 0) InstrumentError.Fail(errorSink, s, InstrumentReason.SessionsNone, null, InstrumentReason.ActionSessions);
			if (!Find(sessions, t, out h))
				InstrumentError.Fail(errorSink, s, InstrumentReason.SessionsBarOutside, "bar " + t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " outside " + InstrumentText.Sessions(sessions), InstrumentReason.ActionSessions);
			return h.Key;
		}

		/// <summary>The session instances whose end keys to trading day key, ordered by start.</summary>
		public static List<Hit> Day(_MtfMath.Session[] sessions, DateTime key)
		{
			var r = new List<Hit>();
			if (sessions == null) return r;
			DateTime k = key.Date, week = k.AddDays(-(int)k.DayOfWeek);
			for (int i = 0; i < sessions.Length; i++)
			{
				TimeSpan dur = duration(sessions[i]);
				for (int w = -14; w <= 7; w += 7)
				{
					DateTime st = week.AddDays(w + (int)sessions[i].StartDay) + sessions[i].StartTime, en = st + dur;
					if (KeyOfEnd(en) == k) r.Add(new Hit { Index = i, Start = st, End = en, Key = k });
				}
			}
			r.Sort((a, b) => a.Start.CompareTo(b.Start));
			return r;
		}

		/// <summary>dayOpen = start of the first session of the trading day; false when the day has no session.</summary>
		public static bool DayOpen(_MtfMath.Session[] sessions, DateTime key, out DateTime open)
		{
			var d = Day(sessions, key); open = d.Count > 0 ? d[0].Start : default(DateTime); return d.Count > 0;
		}
		/// <summary>sessionEnd = end of the last session of the trading day, from the list (R14: GLOBEX 16:30 although data stops 16:00).</summary>
		public static bool SessionEnd(_MtfMath.Session[] sessions, DateTime key, out DateTime end)
		{
			var d = Day(sessions, key); end = default(DateTime);
			foreach (var h in d) if (h.End > end) end = h.End;
			return d.Count > 0;
		}
		/// <summary>hasOvernight = some session crosses midnight in session time (StartDay != EndDay). Fixed in PR-M4: a 24 h single-day
		/// template (crypto 00:00-24:00) is not overnight; an FX 17:00-17:00 next-day template is. MC's own crypto/FX templates: VERIFY.</summary>
		public static bool HasOvernight(_MtfMath.Session[] sessions)
		{
			if (sessions == null) return false;
			foreach (var s in sessions) if (s.StartDay != s.EndDay) return true;
			return false;
		}

		/// <summary>PR-M4 (D2, §6.1): the session list converted bar zone → exchange zone, for Canon / profileHash and INSTR xsessions(…)
		/// only. Each start and end (DayOfWeek + time) is placed on the trading week of the first bar (the Sunday on or before the first
		/// bar's date, bar time) and converted with TimeZoneInfo.ConvertTime; identity when the two zones have the same id. A start / end
		/// in a spring-forward gap is moved +1h first (same guard as the host's ToZone). The order of the list is kept. Both zones are
		/// resolved (strictly) at Build, which refuses tz:bar / tz:exchange; a null zone here is the same refusal.</summary>
		public static _MtfMath.Session[] ToExchange(_MtfMath.Session[] sessions, TimeZoneInfo barZone, TimeZoneInfo exchangeZone, DateTime firstBar, InstrumentSubject s, Action<string> errorSink)
		{
			if (sessions == null) return null;
			if (exchangeZone == null) throw InstrumentError.Fail(errorSink, s, InstrumentReason.TzExchange, "no exchange zone", InstrumentReason.ActionTzExchange);
			if (barZone == null) throw InstrumentError.Fail(errorSink, s, InstrumentReason.TzBar, "no bar zone", InstrumentReason.ActionTzBar);
			var r = (_MtfMath.Session[])sessions.Clone();
			if (barZone.Id == exchangeZone.Id) return r;
			DateTime d = DateTime.SpecifyKind(firstBar.Date, DateTimeKind.Unspecified), sunday = d.AddDays(-(int)d.DayOfWeek);
			for (int k = 0; k < r.Length; k++)
			{
				DateTime st = convert(sunday.AddDays((int)r[k].StartDay) + r[k].StartTime, barZone, exchangeZone);
				DateTime en = convert(sunday.AddDays((int)r[k].EndDay) + r[k].EndTime, barZone, exchangeZone);
				r[k] = new _MtfMath.Session(st.DayOfWeek, st.TimeOfDay, en.DayOfWeek, en.TimeOfDay);
			}
			return r;
		}
		static DateTime convert(DateTime t, TimeZoneInfo src, TimeZoneInfo dst)
		{
			if (src.IsInvalidTime(t)) t = t.AddHours(1);   // spring-forward gap
			return TimeZoneInfo.ConvertTime(t, src, dst);
		}

		/// <summary>INSTR xsessions(…) text: "&lt;exchange zone id&gt; n=&lt;k&gt; …; rth &lt;hh:mm-hh:mm&gt;|none" (§6.1). The sessions part and the
		/// rth times are the ones hashed in Canon (the zone id is not hashed).</summary>
		public static string XSessionsText(TimeZoneInfo exchangeZone, _MtfMath.Session[] exchangeSessions, RthSplit exchangeRth)
		{
			// exchangeZone is never null here: Build refuses tz:exchange first (PR-M4 review nit 4 removed the 'unresolved' branch)
			return exchangeZone.Id + " " + InstrumentText.Sessions(exchangeSessions) + "; rth "
				+ (exchangeRth == null ? "none" : InstrumentText.Hm(exchangeRth.start) + "-" + InstrumentText.Hm(exchangeRth.end));
		}

		/// <summary>M6a S3. Sessions are already in ET. True when every minute of (09:30, 16:00] on Monday–Friday is inside some session
		/// (start exclusive, end inclusive, the same rule as Find / IsRthTime).</summary>
		public static bool CoversGate0Rth(_MtfMath.Session[] sessionsEt)
		{
			if (sessionsEt == null || sessionsEt.Length == 0) return false;
			DateTime monday = new DateTime(2024, 1, 8);
			for (int d = 0; d < 5; d++)
			{
				DateTime day = monday.AddDays(d);
				for (int minute = 9 * 60 + 31; minute <= 16 * 60; minute++)
				{
					Hit h;
					if (!Find(sessionsEt, day + TimeSpan.FromMinutes(minute), out h)) return false;
				}
			}
			return true;
		}

		/// <summary>M6e S7. A filled profile (sessions already applied) whose rthSplit is null cannot feed WEEKLY RthSessions.
		/// ES/MES/NQ/MNQ on a 24-hour chart have EquityIndexLegacy, and a day-only chart has ChartDaySession, so neither throws.
		/// Sessions not filled yet, or profiles off (null), is not this refusal. Error line, then sessions:no-rth-split.</summary>
		public static void RequireWeeklyRth(InstrumentProfile p, Action<string> errorSink)
		{
			if (p == null || p.sessions == null || p.rthSplit != null) return;
			InstrumentError.Fail(errorSink, p.Subject("WEEKLY"), InstrumentReason.SessionsNoRthSplit, null, InstrumentReason.ActionDaySession(p.root));
		}

		/// <summary>M6a S3: Error line, then throw sessions:window-not-covered. Action text is the spec sentence.</summary>
		public static void RequireGate0Rth(_MtfMath.Session[] sessionsEt, InstrumentSubject s, Action<string> errorSink)
		{
			if (!CoversGate0Rth(sessionsEt))
				InstrumentError.Fail(errorSink, s, InstrumentReason.SessionsWindowNotCovered, "09:30-16:00 ET", InstrumentReason.ActionGate0Window);
		}

		/// <summary>S1: null/empty → sessions:none; StartCalc vs first-bar read differ → sessions:changed.</summary>
		public static void Require(_MtfMath.Session[] startCalc, _MtfMath.Session[] firstBar, InstrumentSubject s, Action<string> errorSink)
		{
			if (startCalc == null || startCalc.Length == 0 || firstBar == null || firstBar.Length == 0) InstrumentError.Fail(errorSink, s, InstrumentReason.SessionsNone, null, InstrumentReason.ActionSessions);
			// detail text from the shared M1a comparer (Data1 = the StartCalc list, other = the first-bar list)
			string mismatch = _MtfMath.SessionMismatch(startCalc, firstBar);
			if (mismatch != null) InstrumentError.Fail(errorSink, s, InstrumentReason.SessionsChanged, "StartCalc vs first bar: " + mismatch, InstrumentReason.ActionSessions);
		}
	}

	/// <summary>SR-7 (Ettienne 2026-12-06): one regular-session row. Times are of day in the INSTRUMENT'S EXCHANGE ZONE (the zone
	/// exchangeTimeZoneId gives for Bars.Info.Exchange: Central for CME / CBOT / NYMEX / COMEX roots, Eastern for NYSE / Nasdaq / Arca
	/// stocks and ETFs), never in a fixed offset. <c>end</c> is the session flag (InSession(Rth)), <c>valueEnd</c> the value window end.
	/// Root "*" is the class-wide row (every Stock). source is RootTable, except the four equity-index roots, which stay
	/// EquityIndexLegacy so their rth text, profileHash and Canon pins do not move.</summary>
	public sealed class RthRow
	{
		public readonly EAssetClass assetClass;
		public readonly string root;
		public readonly TimeSpan start, valueEnd, end;
		public readonly ERthSource source;
		public RthRow(EAssetClass assetClass, string root, TimeSpan start, TimeSpan valueEnd, TimeSpan end, ERthSource source)
		{ this.assetClass = assetClass; this.root = root; this.start = start; this.valueEnd = valueEnd; this.end = end; this.source = source; }
		public string Text() { return InstrumentText.Hm(start) + "-" + InstrumentText.Hm(end) + " valueEnd " + InstrumentText.Hm(valueEnd); }
	}

	/// <summary>SR-7: the per-root regular-session rows (the one table; _SandboxRules.PitWindows / ApplyPit / RegularCloseEt /
	/// DaytimeEnd and GX's pit table are gone). Exchange time. Spec rows are written in Eastern: CL 09:00-14:30 ET = 08:00-13:30 CT,
	/// GC 08:20-13:30 ET = 07:20-12:30 CT, ZN and 6E 08:20-15:00 ET = 07:20-14:00 CT, ES / NQ / MES / MNQ / NES / NNQ / YM / MYM / RTY 09:30-16:00 ET
	/// value end (flag 16:15 ET) = 08:30-15:00 CT (flag 15:15 CT), stocks and ETFs 09:30-16:00 ET (Eastern is their exchange zone).</summary>
	public static class RthRows
	{
		public const string AnyRoot = "*";
		static TimeSpan T(int h, int m) { return new TimeSpan(h, m, 0); }
		static RthRow F(string root, TimeSpan start, TimeSpan valueEnd, TimeSpan end, ERthSource src) { return new RthRow(EAssetClass.Future, root, start, valueEnd, end, src); }

		public static readonly RthRow[] Rows =
		{
			F("CL", T(8, 0), T(13, 30), T(13, 30), ERthSource.RootTable),
			F("MCL", T(8, 0), T(13, 30), T(13, 30), ERthSource.RootTable),
			F("GC", T(7, 20), T(12, 30), T(12, 30), ERthSource.RootTable),
			F("MGC", T(7, 20), T(12, 30), T(12, 30), ERthSource.RootTable),
			F("ZN", T(7, 20), T(14, 0), T(14, 0), ERthSource.RootTable),
			F("6E", T(7, 20), T(14, 0), T(14, 0), ERthSource.RootTable),
			F("ES", T(8, 30), T(15, 0), T(15, 15), ERthSource.EquityIndexLegacy),
			F("NQ", T(8, 30), T(15, 0), T(15, 15), ERthSource.EquityIndexLegacy),
			F("MES", T(8, 30), T(15, 0), T(15, 15), ERthSource.EquityIndexLegacy),
			F("MNQ", T(8, 30), T(15, 0), T(15, 15), ERthSource.EquityIndexLegacy),
			F("NES", T(8, 30), T(15, 0), T(15, 15), ERthSource.EquityIndexLegacy),
			F("NNQ", T(8, 30), T(15, 0), T(15, 15), ERthSource.EquityIndexLegacy),
			F("YM", T(8, 30), T(15, 0), T(15, 15), ERthSource.RootTable),
			F("MYM", T(8, 30), T(15, 0), T(15, 15), ERthSource.RootTable),
			F("RTY", T(8, 30), T(15, 0), T(15, 15), ERthSource.RootTable),
			new RthRow(EAssetClass.Stock, AnyRoot, T(9, 30), T(16, 0), T(16, 0), ERthSource.RootTable)
		};

		/// <summary>The row for a class and root, or null (no row: the old rules stay). Stocks and ETFs share the class row.</summary>
		public static RthRow Find(EAssetClass cls, string root)
		{
			if (cls != EAssetClass.Future && cls != EAssetClass.Stock) return null;
			string r = root == null ? "" : root.Trim().ToUpperInvariant();
			for (int i = 0; i < Rows.Length; i++)
			{
				RthRow w = Rows[i];
				if (w.assetClass != cls) continue;
				if (w.root == AnyRoot || w.root == r) return w;
			}
			return null;
		}

		/// <summary>Eastern zone for the ET equivalent printed next to a row ("Eastern Standard Time", then the IANA id); null when neither resolves.</summary>
		public static TimeZoneInfo EasternZone()
		{
			try { return TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"); }
			catch (TimeZoneNotFoundException) { }
			catch (InvalidTimeZoneException) { }
			try { return TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); }
			catch (TimeZoneNotFoundException) { }
			catch (InvalidTimeZoneException) { }
			return null;
		}

		/// <summary>A clock of day in <paramref name="from"/> expressed in <paramref name="to"/>, from the zones themselves (no hard-coded offset).
		/// The conversion is tried on a January and a July date; when they disagree (a zone pair whose offset changes during the year) or the
		/// clock lands on another day, nothing is returned and why names the condition. Chicago to New York is one hour all year.</summary>
		public static bool TryConvert(TimeSpan clock, TimeZoneInfo from, TimeZoneInfo to, out TimeSpan converted, out string why)
		{
			converted = clock; why = null;
			if (from == null || to == null) { why = "zone unresolved"; return false; }
			if (from.Id == to.Id) return true;
			DateTime winter = new DateTime(2024, 1, 15), summer = new DateTime(2024, 7, 15);
			DateTime w, s;
			try
			{
				w = TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(winter + clock, DateTimeKind.Unspecified), from, to);
				s = TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(summer + clock, DateTimeKind.Unspecified), from, to);
			}
			catch (Exception ex) { why = "zone conversion failed (" + ex.GetType().Name + ")"; return false; }
			if (w.Date != winter || s.Date != summer) { why = "the converted clock falls on another day"; return false; }
			if (w.TimeOfDay != s.TimeOfDay) { why = "the offset between " + from.Id + " and " + to.Id + " changes during the year"; return false; }
			converted = w.TimeOfDay;
			return true;
		}

		/// <summary>The row as an Eastern-time row (what _CmeSessionClock and the VP futures base use), from the exchange zone. False with why when it cannot be converted.</summary>
		public static bool TryToEastern(RthRow row, TimeZoneInfo exchangeZone, out TimeSpan start, out TimeSpan valueEnd, out TimeSpan end, out string why)
		{
			start = valueEnd = end = TimeSpan.Zero; why = null;
			if (row == null) { why = "no row"; return false; }
			TimeZoneInfo et = EasternZone();
			if (et == null) { why = "Eastern zone unresolved"; return false; }
			return TryConvert(row.start, exchangeZone, et, out start, out why) && TryConvert(row.valueEnd, exchangeZone, et, out valueEnd, out why) && TryConvert(row.end, exchangeZone, et, out end, out why);
		}
	}

	/// <summary>§4.5 rthSplit (N1). Times are of day; EquityIndexLegacy values are ET (_CmeSessionClock defaults); RootTable values are the
	/// RthRows row in exchange time (exchangeRth) or converted to the bar zone (rthSplit, SR-7).</summary>
	public sealed class RthSplit
	{
		public readonly TimeSpan start, valueEnd, end;
		public readonly ERthSource source;
		public RthSplit(TimeSpan start, TimeSpan valueEnd, TimeSpan end, ERthSource source) { this.start = start; this.valueEnd = valueEnd; this.end = end; this.source = source; }
		public string Text() { return InstrumentText.Hm(start) + "-" + InstrumentText.Hm(end) + " src=" + InstrumentText.RthSourceName(source); }

		static bool equityIndexRoot(string r) { RthRow w = RthRows.Find(EAssetClass.Future, r); return w != null && w.source == ERthSource.EquityIndexLegacy; }

		/// <summary>Exchange-time form (no conversion). See the long overload.</summary>
		public static RthSplit Of(_MtfMath.Session[] sessions, EAssetClass cls, string root) { return Of(sessions, cls, root, null, null, DateTime.MinValue); }

		/// <summary>SR-7: a RootTable row in RthRows wins on any chart (CL, MCL, GC, MGC, ZN, 6E, YM, MYM, RTY, stocks / ETFs): the row, in exchange time
		/// (fromExchange or toBarZone null, or the same zone) or converted fromExchange to toBarZone on the date <paramref name="on"/>
		/// (the profile's first bar); a conversion that fails keeps the exchange-time row. Otherwise, as before: day-only chart (!hasOvernight)
		/// → the chart session (earliest start .. latest end); 24 h chart + ES/MES/NQ/MNQ/NES/NNQ futures → EquityIndexLegacy (09:30, value end
		/// 16:00, flag 16:15 ET); else null (S7). The EquityIndexLegacy roots (ES / NQ / MES / MNQ / NES / NNQ) never read their row here, so the ES / NQ / MES / MNQ rth text and pins stay unchanged.</summary>
		public static RthSplit Of(_MtfMath.Session[] sessions, EAssetClass cls, string root, TimeZoneInfo fromExchange, TimeZoneInfo toBarZone, DateTime on)
		{
			if (sessions == null || sessions.Length == 0) return null;
			RthRow row = RthRows.Find(cls, root);
			if (row != null && row.source == ERthSource.RootTable)
			{
				TimeSpan s0 = row.start, v0 = row.valueEnd, e0 = row.end, s1, v1, e1;
				if (fromExchange != null && toBarZone != null && fromExchange.Id != toBarZone.Id)
				{
					DateTime d = on == DateTime.MinValue ? new DateTime(2024, 1, 15) : on.Date;
					if (convertOn(s0, fromExchange, toBarZone, d, out s1) && convertOn(v0, fromExchange, toBarZone, d, out v1) && convertOn(e0, fromExchange, toBarZone, d, out e1)) { s0 = s1; v0 = v1; e0 = e1; }
				}
				return new RthSplit(s0, v0, e0, ERthSource.RootTable);
			}
			if (!InstrumentSessions.HasOvernight(sessions))
			{
				TimeSpan s = TimeSpan.MaxValue, e = TimeSpan.MinValue;
				foreach (var x in sessions) { if (x.StartTime < s) s = x.StartTime; if (x.EndTime > e) e = x.EndTime; }
				return new RthSplit(s, e, e, ERthSource.ChartDaySession);
			}
			if (cls == EAssetClass.Future && equityIndexRoot(root))
				return new RthSplit(_CmeSessionClock.DefaultRthStart, _CmeSessionClock.DefaultRthValueEnd, _CmeSessionClock.DefaultRthEnd, ERthSource.EquityIndexLegacy);
			return null;
		}

		static bool convertOn(TimeSpan clock, TimeZoneInfo from, TimeZoneInfo to, DateTime day, out TimeSpan r)
		{
			r = clock;
			try
			{
				DateTime c = TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(day + clock, DateTimeKind.Unspecified), from, to);
				if (c.Date != day) return false;
				r = c.TimeOfDay;
				return true;
			}
			catch (Exception) { return false; }
		}
	}

	/// <summary>R14 session-end detector, one per stream. A session ends (a) on a bar whose close equals the instance end, (b) on the
	/// first bar of a different session instance (attributed to the previous bar), or (c) when LastBarInSession is true. Each
	/// (trading day, session index) fires once, so a duplicate CalcBar at the same time resets nothing twice.</summary>
	public sealed class SessionEndDetector
	{
		public struct EndEvent
		{
			public int Index; public DateTime TradingDay, SessionEnd, BarTime; public char Why;   // 'E' end time, 'N' next session, 'L' LastBarInSession
		}
		readonly _MtfMath.Session[] m_sessions;
		bool m_hasPrev; InstrumentSessions.Hit m_prev; DateTime m_prevBar;
		readonly HashSet<EndKey> m_fired = new HashSet<EndKey>();
		readonly Queue<EndKey> m_order = new Queue<EndKey>();
		public SessionEndDetector(_MtfMath.Session[] sessions) { m_sessions = sessions; }

		/// <summary>Dedupe key: one session instance = (end time, session index); compared field by field, no bit packing.</summary>
		struct EndKey : IEquatable<EndKey>
		{
			public readonly DateTime End; public readonly int Index;
			public EndKey(InstrumentSessions.Hit h) { End = h.End; Index = h.Index; }
			public bool Equals(EndKey o) { return End == o.End && Index == o.Index; }
			public override bool Equals(object o) { return o is EndKey && Equals((EndKey)o); }
			public override int GetHashCode() { return unchecked(End.GetHashCode() * 31 + Index); }
		}
		bool fire(InstrumentSessions.Hit h, DateTime bar, char why, List<EndEvent> outList)
		{
			var k = new EndKey(h);
			if (!m_fired.Add(k)) return false;
			m_order.Enqueue(k); while (m_order.Count > 64) m_fired.Remove(m_order.Dequeue());
			outList.Add(new EndEvent { Index = h.Index, TradingDay = h.Key, SessionEnd = h.End, BarTime = bar, Why = why });
			return true;
		}

		/// <summary>Feed one bar (close time t). Returns the session ends detected on this call (0..2). A bar outside every session
		/// → Error + throw sessions:bar-outside.</summary>
		public List<EndEvent> Update(DateTime t, bool lastBarInSession, InstrumentSubject s, Action<string> errorSink)
		{
			var r = new List<EndEvent>();
			InstrumentSessions.Hit h;
			if (!InstrumentSessions.Find(m_sessions, t, out h))
				InstrumentError.Fail(errorSink, s, InstrumentReason.SessionsBarOutside, "bar " + t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " outside " + InstrumentText.Sessions(m_sessions), InstrumentReason.ActionSessions);
			if (m_hasPrev && (m_prev.Index != h.Index || m_prev.End != h.End)) fire(m_prev, m_prevBar, 'N', r);
			if (t == h.End) fire(h, t, 'E', r);
			else if (lastBarInSession) fire(h, t, 'L', r);
			m_hasPrev = true; m_prev = h; m_prevBar = t;
			return r;
		}
	}

	/// <summary>§5.1 immutable profile (instrument facts at StartCalc; session facts filled on the first bar via WithSessions).</summary>
	public sealed class InstrumentProfile
	{
		public string name, root, rootSource, presetId, currency, sessionName, cluster, dataNotes, exchange;
		public EAssetClass assetClass;
		public double tick, bigPointValue, tickValue, minMove;
		public ECalendar calendar;
		public int contractMonths, rollDays, sessionsPerYear, costFloorTicks;   // costFloorTicks -1 = undefined (cost Unknown or non-integer tick value)
		public EExpiryRule? expiry;
		public ERollRule? roll;
		public DateTime? contractExpiry;   // ASymbolInfo2.SymbolExpiry when not a placeholder
		public CostModel cost;
		public ESizingUnit sizingUnit;
		public _MtfMath.Session[] sessions;
		/// <summary>PR-M4 (D2): the sessions in exchange time (InstrumentSessions.ToExchange) and the rth recomputed from them; Canon /
		/// profileHash and INSTR xsessions(…) use these. sessions / rthSplit / dayOpen / sessionEnd stay in bar time for the engines.</summary>
		public _MtfMath.Session[] exchangeSessions;
		public RthSplit exchangeRth;
		/// <summary>PR-M4 (D2): strict zones from Build (never null on a built profile); not hashed.</summary>
		public TimeZoneInfo barZone, exchangeZone;
		public bool hasOvernight;
		public RthSplit rthSplit;
		public string rootWarning;
		public string floorSource;       // PR-M4: why costFloorTicks is -1 (FloorSource); null when the floor is known. Printed, not hashed
		public string costMismatchKey;   // PR-M4 D1: the other-class cost row that was NOT used (e.g. Future:ES on a stock ES); null = none. Printed, not hashed
		/// <summary>#159: InstrumentConfig.marginsLong / marginsShort row for this instrument in cents (IBKR maintenance margin), -1 = no row
		/// (always -1 for a stock / ETF). Read by the shared sizer only. Not printed in the INSTR line and not hashed (PROPOSED P4: no pin moves).</summary>
		public long maintenanceMarginLongCents = -1, maintenanceMarginShortCents = -1;
		public string marginSource;
		public Func<DateTime, bool> isBusinessDay;   // from calendar (InstrumentCalendars); not hashed (calendar is)

		InstrumentProfile() { }

		public InstrumentSubject Subject(string engine) { return new InstrumentSubject(engine, name, assetClass, root, sessionName); }

		/// <summary>T-C2 (sandbox-roll-floor-migration §2, m-instr §9.1 rule 5): the cost floor in ticks for a floor-using study. A stream
		/// with no known floor (no cost row, no preset, or a cost row of the other class: floor(Unknown src=…)) writes the Error line and
		/// throws unknown-field:cost. There is no fallback floor (no 14-tick ES literal, no 1-tick or 0 floor).</summary>
		public int RequireCostFloor(string engine, Action<string> errorSink)
		{
			if (cost.known && costFloorTicks > 0) return costFloorTicks;
			InstrumentError.Fail(errorSink, Subject(engine), InstrumentReason.UnknownField("cost"), "floor(Unknown src=" + (floorSource ?? "?") + ")",
				"add an approved InstrumentConfig.costs row (and preset) for " + (string.IsNullOrEmpty(root) ? "?" : root) + "; there is no fallback floor");
			return -1;   // unreachable: Fail throws
		}

		/// <summary>Plain inputs (the host adapter reads them typed from Bars.Info / ASymbolInfo2).</summary>
		public struct Inputs
		{
			public string name, mcRoot, exchange, currency, sessionName;   // currency: ISO code from the typed SymbolCurrency, null = not USD/unknown
			public bool mcRootUnsupported;
			public EAssetClass assetClass;
			public double minMove, infoPriceScale, structPriceScale, infoBigPointValue, structBigPointValue;
			public DateTime symbolExpiry;
			/// <summary>PR-M4 (D2): strict host lookups, null = unresolved (Build refuses tz:bar / tz:exchange). barZoneSetting /
			/// exchangeZoneId are for the refusal detail only.</summary>
			public TimeZoneInfo barZone, exchangeZone;
			public string barZoneSetting, exchangeZoneId;
		}

		/// <summary>StartCalc part of buildProfiles(). Two phases (PR-M3 review): first the cross-checks on whatever data is there
		/// (MC-internal, preset tick / bpv, cost-floor tick value), so a refusal can never hide a mismatch; then the refusals (class,
		/// config, root, tick, currency Q8, calendar). Phase 1 runs for mapped classes only; the floor needs a matched preset and a
		/// cost row for CostKey(class, root) (D1). Every refusal writes the Error line first, then throws (enforced since PR-M4). Profile facts: once the preset
		/// cross-check passes, tick / bpv / tickValue are the PRESET's exact values (runtime-independent text and hash); the raw
		/// detected values appear only in mismatch details. No preset: the detected values (printed with G15).</summary>
		public static InstrumentProfile Build(Inputs i, InstrumentConfig cfg, Action<string> errorSink)
		{
			const string Eng = "INSTR";
			if (cfg == null) cfg = new InstrumentConfig();
			// ---- phase 1: cross-checks (mismatch:*), before the other refusals. Mapped classes only: for an Unsupported
			// category (e.g. an ES futures option) there is no evidence ASymbolInfo2 PriceScale / BigPointValue mean the same, so it only
			// gets the class refusal below (review 2).
			string v = cfg.Validate();
			InstrumentPresetRow pr = null;
			int floor = -1;
			if (i.assetClass != EAssetClass.Unsupported)
			{
				var pick = InstrumentRoot.Pick(i.name, i.assetClass, i.mcRoot, i.mcRootUnsupported);
				var sx = new InstrumentSubject(Eng, i.name, i.assetClass, pick.Root, i.sessionName);
				InstrumentChecks.McInternal(i.structPriceScale, i.infoPriceScale, i.structBigPointValue, i.infoBigPointValue, sx, errorSink);   // raw inputs only
				double rawTick = i.infoPriceScale > 0 ? i.minMove / i.infoPriceScale : 0;
				// an invalid config's override row is not trusted: the built-in preset still cross-checks (the config refusal follows in phase 2)
				pr = pick.Root.Length == 0 ? null
					: v == null && cfg.overrides != null && cfg.overrides.assetClass == i.assetClass && cfg.overrides.root == pick.Root ? cfg.overrides : InstrumentPresets.Find(pick.Root, i.assetClass);
				InstrumentChecks.Preset(pr, rawTick, i.infoBigPointValue, sx, errorSink);   // a non-positive detected tick vs a preset is mismatch:tick
				// cost floor only for a matched preset (review 2) and only from the symbol's own class row (D1): a stock ticker ES never
				// reads Future:ES. No preset -> floor Unknown (src=no-preset).
				CostModel c0 = v == null && pr != null ? cfg.CostFor(i.assetClass, pick.Root) : CostModel.Unknown;
				if (c0.known) floor = CostModel.FloorTicks(c0.roundTripCents, pr.tick, pr.bigPointValue, sx, errorSink);   // mismatch:tickValue
			}
			// ---- phase 2: refusals (enforced since PR-M4)
			var subj0 = new InstrumentSubject(Eng, i.name, i.assetClass, "", i.sessionName);
			if (i.assetClass == EAssetClass.Unsupported) InstrumentError.Fail(errorSink, subj0, InstrumentReason.Class, null, "use a Future, Stock, SpotFx, Crypto or Index symbol");
			if (v != null) InstrumentError.Fail(errorSink, subj0, InstrumentReason.UnknownField("config"), v, "fix InstrumentConfig");
			var rr = InstrumentRoot.Resolve(i.name, i.assetClass, i.mcRoot, i.mcRootUnsupported, Eng, i.sessionName, errorSink);
			var p = new InstrumentProfile { name = i.name, assetClass = i.assetClass, root = rr.Root, rootSource = rr.Source, rootWarning = rr.Warning, exchange = i.exchange, sessionName = i.sessionName, minMove = i.minMove };
			InstrumentSubject s = p.Subject(Eng);
			double detTick = InstrumentChecks.Tick(i.minMove, i.infoPriceScale, s, errorSink);   // refusal; with a preset the mismatch above already fired
			if (i.currency != "USD") InstrumentError.Fail(errorSink, s, InstrumentReason.Currency, "SymbolCurrency " + (i.currency ?? "not USD"), "USD instruments only (Q8)");
			p.currency = i.currency;
			double tick = pr != null ? pr.tick : detTick, bpv = pr != null ? pr.bigPointValue : i.infoBigPointValue;
			p.tick = tick;
			p.bigPointValue = bpv;
			p.tickValue = tick * bpv;   // preset product (0.00005 × 125000); printed / hashed with G15
			p.presetId = pr == null ? null : pr.root;
			p.calendar = pr == null ? InstrumentPresets.DefaultCalendar(i.assetClass) : pr.calendar;
			p.contractMonths = pr == null ? 0 : pr.contractMonths;
			p.expiry = pr == null ? null : pr.expiry;
			p.roll = pr == null ? null : pr.roll;
			p.rollDays = pr == null ? 0 : pr.rollDays;
			p.cluster = pr == null ? null : pr.cluster;
			// R6 / §6.4 S4: a preset with expiry / roll rules needs an assigned business-day calendar (no silent weekday default)
			p.isBusinessDay = p.expiry != null || p.roll != null ? InstrumentCalendars.Require(p.calendar, s, errorSink) : InstrumentCalendars.BusinessDay(p.calendar);
			// PR-M4 (D2): both zones resolved, or refuse (exchange first: on an Exchange-tz chart the bar zone IS the exchange lookup)
			if (i.exchangeZone == null)
				InstrumentError.Fail(errorSink, s, InstrumentReason.TzExchange, i.exchangeZoneId == null ? "exchange '" + i.exchange + "' not in exchangeTimeZoneId"
					: "exchange '" + i.exchange + "' zone id '" + i.exchangeZoneId + "' does not resolve", InstrumentReason.ActionTzExchange);
			if (i.barZone == null)
				InstrumentError.Fail(errorSink, s, InstrumentReason.TzBar, "time zone setting " + (i.barZoneSetting ?? "unknown") + " unresolved", InstrumentReason.ActionTzBar);
			p.barZone = i.barZone; p.exchangeZone = i.exchangeZone;
			p.contractExpiry = InstrumentRoot.UsableExpiry(i.symbolExpiry) ? i.symbolExpiry.Date : (DateTime?)null;
			p.sessionsPerYear = InstrumentPresets.SessionsPerYear(i.assetClass);
			p.sizingUnit = InstrumentPresets.SizingUnit(i.assetClass);
			p.cost = v == null ? cfg.CostFor(p.assetClass, p.root) : CostModel.Unknown;   // D1: own class row only; shown even without a preset
			p.costMismatchKey = v == null && !p.cost.known ? cfg.OtherClassCostKey(p.assetClass, p.root) : null;
			p.maintenanceMarginLongCents = v == null ? cfg.MarginCentsFor(p.assetClass, p.root, 1) : -1;   // #159: not hashed, not printed
			p.maintenanceMarginShortCents = v == null ? cfg.MarginCentsFor(p.assetClass, p.root, -1) : -1;
			p.marginSource = p.maintenanceMarginLongCents > 0 || p.maintenanceMarginShortCents > 0 ? cfg.MarginSourceFor(p.assetClass, p.root) : null;
			string note; p.dataNotes = cfg.dataNotes != null && cfg.dataNotes.TryGetValue(p.root, out note) ? note : null;
			p.costFloorTicks = floor;
			p.floorSource = floor >= 0 ? null : v != null ? FloorSource.ConfigInvalid : p.costMismatchKey != null ? FloorSource.CostClassMismatch
				: !p.cost.known ? FloorSource.NoCost : FloorSource.NoPreset;
			return p;
		}

		/// <summary>First-bar part: S1 checks (sessions:none / sessions:changed) and the session-derived fields. Returns a copy.
		/// PR-M4 (D2): firstBarTime (bar time) picks the week of the bar zone → exchange zone conversion of the hashed copy.</summary>
		public InstrumentProfile WithSessions(_MtfMath.Session[] startCalc, _MtfMath.Session[] firstBar, DateTime firstBarTime, Action<string> errorSink)
		{
			InstrumentSessions.Require(startCalc, firstBar, Subject("INSTR"), errorSink);
			_MtfMath.Session[] exch = InstrumentSessions.ToExchange(firstBar, barZone, exchangeZone, firstBarTime, Subject("INSTR"), errorSink);
			var c = (InstrumentProfile)MemberwiseClone();
			c.sessions = (_MtfMath.Session[])firstBar.Clone();
			c.exchangeSessions = exch;
			c.hasOvernight = InstrumentSessions.HasOvernight(c.sessions);
			c.rthSplit = RthSplit.Of(c.sessions, assetClass, root, exchangeZone, barZone, firstBarTime);   // SR-7: a RootTable row is converted exchange -> bar zone on the first bar's date
			c.exchangeRth = RthSplit.Of(exch, assetClass, root);
			return c;
		}

		/// <summary>Canonical profile text (facts only) and its FNV-1a 64 hash. Outside every configHash (rev-3 Q7).</summary>
		public string Canon()
		{
			var sb = new StringBuilder();
			sb.Append("class=").Append(InstrumentText.ClassName(assetClass)).Append(";root=").Append(root).Append(";preset=").Append(presetId ?? "-");
			sb.Append(";tick=").Append(InstrumentText.Fact(tick)).Append(";bpv=").Append(InstrumentText.Fact(bigPointValue)).Append(";ccy=").Append(currency);
			sb.Append(";cal=").Append(InstrumentText.CalendarName(calendar)).Append(";months=").Append(MonthMask.Text(contractMonths));
			sb.Append(";expiry=").Append(expiry == null ? "-" : InstrumentText.ExpiryName(expiry.Value)).Append(";roll=").Append(roll == null ? "-" : InstrumentText.RollName(roll.Value, rollDays));
			sb.Append(";cost=").Append(cost.known ? InstrumentText.Int(cost.roundTripCents) : "-").Append(";floor=").Append(InstrumentText.Int(costFloorTicks));
			// PR-M4 (D2): sessions and the rth split in exchange time, so the chart / Portfolio Trader zone does not change the hash
			RthSplit rth = exchangeRth;
			sb.Append(";cluster=").Append(cluster ?? "-").Append(";spy=").Append(InstrumentText.Int(sessionsPerYear)).Append(";sessions=").Append(InstrumentText.Sessions(exchangeSessions));
			sb.Append(";rth=").Append(rth == null ? "-" : rth.Text());
			return sb.ToString();
		}
		public string ProfileHash()
		{
			ulong h = 14695981039346656037UL;
			unchecked { foreach (byte b in Encoding.UTF8.GetBytes(Canon())) { h ^= b; h *= 1099511628211UL; } }   // FNV-1a wraps mod 2^64 by design
			return h.ToString("x16", CultureInfo.InvariantCulture);
		}

		/// <summary>D1 Warning (one per stream at StartCalc) when a same-root cost row of another class was not used; else null.</summary>
		public string CostMismatchWarning(int ds)
		{
			return costMismatchKey == null ? null : "INSTR ds(" + InstrumentText.Int(ds) + ") cost row " + costMismatchKey + " not used: symbol class " + InstrumentText.ClassName(assetClass) + " root " + root;
		}

		/// <summary>SR-7: the Eastern-time equivalent of a RootTable row, for the INSTR line (readability only, not hashed): "09:00-14:30 valueEnd 14:30 from 08:00-13:30 valueEnd 13:30 exchange Central Standard Time".
		/// null for every other rth source (ES / NQ / MES / MNQ keep their INSTR line exactly as before).</summary>
		public string RthEtText()
		{
			if (exchangeRth == null || exchangeRth.source != ERthSource.RootTable) return null;
			RthRow row = RthRows.Find(assetClass, root);
			if (row == null) return null;
			TimeSpan s, v, e; string why;
			string ex = exchangeZone == null ? "?" : exchangeZone.Id;
			if (!RthRows.TryToEastern(row, exchangeZone, out s, out v, out e, out why)) return "unavailable (" + why + ") from " + row.Text() + " exchange " + ex;
			return InstrumentText.Hm(s) + "-" + InstrumentText.Hm(e) + " valueEnd " + InstrumentText.Hm(v) + " from " + row.Text() + " exchange " + ex;
		}

		/// <summary>§6.1 INSTR line (Info, once per stream after the first-bar session read). catLabel / tzLabel / bvoLabel are the host's
		/// log formatting of the MC enums (printed only).</summary>
		public string InstrLine(int ds, string catLabel, string tzLabel, string bvoLabel)
		{
			string dayOpen = "?", sessEnd = "?";
			if (sessions != null && sessions.Length > 0)
			{
				// representative trading day: the first session's own day
				InstrumentSessions.Hit h; DateTime probe = new DateTime(2024, 1, 7).AddDays((int)sessions[0].StartDay) + sessions[0].StartTime + TimeSpan.FromMinutes(1);
				DateTime o, e;
				if (InstrumentSessions.Find(sessions, probe, out h) && InstrumentSessions.DayOpen(sessions, h.Key, out o) && InstrumentSessions.SessionEnd(sessions, h.Key, out e))
				{ dayOpen = InstrumentText.Hm(o.TimeOfDay); sessEnd = InstrumentText.Hm(e - h.Key.Date); }   // relative to the trading day: a 00:00 close the next day prints 24:00
			}
			var sb = new StringBuilder();
			sb.Append("INSTR ds(").Append(InstrumentText.Int(ds)).Append(") name(").Append(name).Append(") cat(").Append(catLabel).Append(") class(").Append(InstrumentText.ClassName(assetClass));
			sb.Append(") root(").Append(root).Append(" rootSrc=").Append(rootSource).Append(") preset(").Append(presetId ?? "none").Append(") exch(").Append(exchange).Append(") tz(").Append(tzLabel);
			sb.Append(") sessionName(").Append(sessionName).Append(") sessions(").Append(InstrumentText.Sessions(sessions));
			sb.Append(") xsessions(").Append(InstrumentSessions.XSessionsText(exchangeZone, exchangeSessions, exchangeRth)).Append(") dayKey(SessionEnd) dayOpen(").Append(dayOpen);
			sb.Append(") sessionEnd(").Append(sessEnd).Append(") overnight(").Append(hasOvernight ? "yes" : "no").Append(") rth(").Append(rthSplit == null ? "none src=None" : rthSplit.Text());
			string rthEt = RthEtText();
			if (rthEt != null) sb.Append(") rthEt(").Append(rthEt);
			sb.Append(") tick(").Append(InstrumentText.Fact(tick)).Append(") bpv(").Append(InstrumentText.Fact(bigPointValue)).Append(") tickValue(").Append(InstrumentText.Fact(tickValue));
			sb.Append(") ccy(").Append(currency).Append(") bvo(").Append(bvoLabel).Append(") calendar(").Append(InstrumentText.CalendarName(calendar));
			string calNote = InstrumentCalendars.Note(calendar);
			if (calNote != null) sb.Append("; ").Append(calNote);
			sb.Append(") months(").Append(MonthMask.Text(contractMonths));
			sb.Append(") expiry(").Append(expiry == null ? "Unknown" : InstrumentText.ExpiryName(expiry.Value)).Append(") roll(").Append(roll == null ? "Unknown" : InstrumentText.RollName(roll.Value, rollDays));
			sb.Append(") cost(").Append(cost.Text()).Append(") floor(").Append(costFloorTicks < 0 ? "Unknown src=" + (floorSource ?? "?") : InstrumentText.Int(costFloorTicks)).Append(") cluster(").Append(cluster ?? "none");
			if (dataNotes != null) sb.Append(") dataNotes(").Append(dataNotes);   // Q7: logged on INSTR (none configured by default)
			sb.Append(") profileHash(").Append(ProfileHash()).Append(')');
			return sb.ToString();
		}
	}

	/// <summary>
	/// PR-M3 wiring state, MC-free: one slot per data stream. StartCalc builds the instrument part (Build) and keeps the StartCalc
	/// session read; the first CalcBar re-reads the sessions (S1 re-check, WithSessions) and yields the INSTR line. PR-M4: every
	/// refusal is enforced: Error line, then throw (no log-only line, no null-profile path).
	/// </summary>
	public sealed class InstrumentStreams
	{
		readonly InstrumentProfile[] m_profile;     // per stream (index = data stream); null = absent or not built yet
		readonly _MtfMath.Session[][] m_startCalc;
		readonly bool[] m_started, m_pending;

		public InstrumentStreams(int maxDataStream)
		{
			int n = Math.Max(1, maxDataStream) + 1;
			m_profile = new InstrumentProfile[n]; m_startCalc = new _MtfMath.Session[n][]; m_started = new bool[n]; m_pending = new bool[n];
		}

		public int Length { get { return m_profile.Length; } }
		public InstrumentProfile Profile(int ds) { return ds >= 0 && ds < m_profile.Length ? m_profile[ds] : null; }
		public bool Pending(int ds) { return ds >= 0 && ds < m_pending.Length && m_pending[ds]; }

		/// <summary>Runs one core step with a buffered error sink. InstrumentException (any refusal): errorSink(the refusal) - the Error
		/// line - then rethrow. Any other exception: its own Error line, then rethrown unchanged.</summary>
		public static T Guard<T>(int ds, Func<Action<string>, T> step, Action<string> errorSink) where T : class
		{
			string msg = null;
			try { return step(m => msg = m); }
			catch (InstrumentException e)
			{
				if (errorSink != null) errorSink(msg ?? e.Message);
				throw;
			}
			catch (Exception e)
			{
				// not a refusal (a bug or an MC failure inside the step): Error line here, then rethrow unchanged
				if (errorSink != null) errorSink("INSTR ds(" + InstrumentText.Int(ds) + ") unexpected " + e.GetType().Name + ": " + e.Message);
				throw;
			}
		}

		/// <summary>StartCalc: the instrument part of stream ds and the StartCalc session read (null = none; the first bar then refuses
		/// sessions:none). Logs the root-crosscheck Warning and the D1 cost-class Warning.</summary>
		public void Start(int ds, InstrumentProfile.Inputs i, _MtfMath.Session[] startCalcSessions, InstrumentConfig cfg, Action<string> errorSink, Action<string> warnSink)
		{
			InstrumentProfile p = Guard(ds, s => InstrumentProfile.Build(i, cfg, s), errorSink);   // a refusal throws: the stream is not started
			m_profile[ds] = p; m_started[ds] = true; m_pending[ds] = true; m_startCalc[ds] = startCalcSessions;
			if (warnSink == null) return;
			if (p.rootWarning != null) warnSink(p.rootWarning);
			string cw = p.CostMismatchWarning(ds);
			if (cw != null) warnSink(cw);
		}

		/// <summary>First CalcBar of stream ds: S1 re-check (sessions:none / sessions:changed: Error line, then throw) and the session
		/// fields. Returns the INSTR line; null when the stream was not started or already done.</summary>
		public string FirstBar(int ds, _MtfMath.Session[] firstBarSessions, DateTime firstBarTime, string catLabel, string tzLabel, string bvoLabel, Action<string> errorSink)
		{
			if (!Pending(ds)) return null;
			m_pending[ds] = false;
			InstrumentProfile p = m_profile[ds];
			if (p == null) return null;
			_MtfMath.Session[] sc = m_startCalc[ds];
			InstrumentProfile full = Guard(ds, s => p.WithSessions(sc, firstBarSessions, firstBarTime, s), errorSink);
			m_profile[ds] = full;
			return full.InstrLine(ds, catLabel, tzLabel, bvoLabel);
		}

		/// <summary>RUN line suffix: " profileHash(1=&lt;hash&gt;;2=...)" over the started streams. A stream counts as started only once
		/// Build returned a profile; every refusal throws (PR-M4), so there is no 'none' entry any more (review nit 4). Outside every
		/// configHash (rev-3 Q7). Empty when no stream was started (InstrumentConfig.enabled false).</summary>
		public string RunSuffix()
		{
			var sb = new StringBuilder();
			for (int ds = 1; ds < m_profile.Length; ds++)
			{
				if (!m_started[ds]) continue;
				sb.Append(sb.Length == 0 ? " profileHash(" : ";").Append(InstrumentText.Int(ds)).Append('=').Append(m_profile[ds].ProfileHash());
			}
			return sb.Length == 0 ? "" : sb.Append(')').ToString();
		}
	}
	// </instr-core>

	/// <summary>Typed MC members for the profile (R1). Called by _CustomSignal.buildProfiles() (PR-M3).</summary>
	public static class InstrumentMcFields
	{
		// <instr-mc-fields>
		/// <summary>§4.3 step 3: parser fallback when MC flags the root field as not provided (typed; also true for ALL = -1).</summary>
		public static bool RootUnsupported(MTPA_SymbolFields mcUnsupported) { return (mcUnsupported & MTPA_SymbolFields.eMTPA_SF_Root) != 0; }
		// </instr-mc-fields>

		/// <summary>ISO code of the typed SymbolCurrency; only USD is mapped (non-USD refuses, Q8), anything else = null.</summary>
		public static string CurrencyCode(MTPA_MCSymbolCurrency mcCurrency) { return mcCurrency == MTPA_MCSymbolCurrency.eMTPA_MCSC_USD ? "USD" : null; }

		/// <summary>Reads Bars.Info + Bars.Info.ASymbolInfo2 into the core's plain inputs. cls comes from _CustomSignal.ClassOf (typed).</summary>
		public static InstrumentProfile.Inputs Read(IInstrumentSettings info, EAssetClass cls)
		{
			var si = info.ASymbolInfo2;
			var i = new InstrumentProfile.Inputs();
			i.name = info.Name; i.exchange = info.Exchange; i.sessionName = info.SessionName; i.assetClass = cls;
			i.mcRoot = si.SymbolRoot; i.mcRootUnsupported = RootUnsupported(si.UnsupportedFields);
			i.currency = CurrencyCode(si.SymbolCurrency);
			i.minMove = info.MinMove; i.infoPriceScale = info.PriceScale; i.infoBigPointValue = info.BigPointValue;
			i.structPriceScale = si.PriceScale; i.structBigPointValue = si.BigPointValue;
			i.symbolExpiry = si.SymbolExpiry;
			return i;
		}
	}

	/// <summary>§4.5 SessionReader (host): typed IInstrument.Sessions / SessionObject members into the MC-free _MtfMath.Session.
	/// null when the list is null. Used in StartCalc and for the first-CalcBar re-check (and by _CustomSignal.mtfSessions).</summary>
	public static class SessionReader
	{
		public static _MtfMath.Session[] Read(IInstrument b)
		{
			IROList<SessionObject> list = b.Sessions;
			if (list == null) return null;
			var r = new _MtfMath.Session[list.Count];
			for (int i = 0; i < r.Length; i++) { SessionObject so = list[i]; r[i] = new _MtfMath.Session(so.StartDay, so.StartTime, so.EndDay, so.EndTime); }
			return r;
		}
	}
}
