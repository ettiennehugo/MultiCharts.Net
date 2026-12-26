// _IndicatorHostHelper — typed replicas of the protected / private _CustomSignal and _VolumeProfileFuturesBase host glue for the chart
// indicators (specs/indicators/00-custom-draw-foundation.md §7.1 B1, §7.6 B2). An IndicatorObject cannot call those members, and
// _CustomSignal.Strategy.CS / _VolumeProfileFuturesBase.Strategy.CS are NOT modified, so each body below is copied from its source and
// pinned by a mandatory parity test (tests/IndicatorDrawTests F-T14 .. F-T18) against a test subclass that exposes the source member.
// Typed MultiCharts members only (no Enum.Parse, no reflection, no member lookup by name). Read-only: nothing here trades.
// Visibility: internal (spec §3). Flipping to public, if the Step-0 probe finds internal types invisible from an indicator, is a one-word change.
using System;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>One closed Data1 bar as the indicator host consumes it (MC-free, so the host is driven off MultiCharts in tests).</summary>
	internal struct HostBar
	{
		public int bar;            // Bars.FullSymbolData.Current (1-based, as _CustomSignal ring records)
		public DateTime time;      // bar close time in the bar zone
		public double o, h, l, c, v, up, down;
		public double prevClose;   // Bars.Close[1] on bar > 1, else NaN (as stepRollDetector)
		public int cb;             // Bars.CurrentBar (PriceAction numbering, IND-02 / IND-03 pivot engines); 0 = same as bar
	}

	internal static class _IndicatorHostHelper
	{
		// ---- §7.1 B1: instrument class and strict zones ----

		/// <summary>Replica of _CustomSignal.ClassOf (protected static): exhaustive typed switch; an unmapped value throws the same message.</summary>
		public static EAssetClass ClassOf(ESymbolCategory c)
		{
			switch (c)
			{
				case ESymbolCategory.Future: case ESymbolCategory.FutureRolover: return EAssetClass.Future;
				case ESymbolCategory.Stock: return EAssetClass.Stock;      // ETF = Stock (rev-3 Q1)
				case ESymbolCategory.Forex: return EAssetClass.SpotFx;
				case ESymbolCategory.Crypto: return EAssetClass.Crypto;
				case ESymbolCategory.Index: return EAssetClass.Index;
				case ESymbolCategory.FutureOption: case ESymbolCategory.StockOption: case ESymbolCategory.CurrOption:
				case ESymbolCategory.IndexOption: case ESymbolCategory.MutualFund: case ESymbolCategory.MoneyMarketFund:
				case ESymbolCategory.Cash: case ESymbolCategory.Bond: case ESymbolCategory.Spread: case ESymbolCategory.CPCSymbol:
				case ESymbolCategory.Composites: case ESymbolCategory.FutureRoot: case ESymbolCategory.FutureOptionRoot:
				case ESymbolCategory.StockOptionRoot: case ESymbolCategory.Commodity: case ESymbolCategory.Warrant:
				case ESymbolCategory.None: return EAssetClass.Unsupported;
				default: throw new InvalidOperationException("M-INSTR: unmapped ESymbolCategory " + ((int)c).ToString(CultureInfo.InvariantCulture)
					+ " (not in spec §4.1); update ClassOf (§4.2) for this MC build.");
			}
		}

		/// <summary>Replica of _CustomSignal.isFuturesCategory (typed Future or FutureRolover).</summary>
		public static bool IsFuturesCategory(ESymbolCategory category)
		{
			return category == ESymbolCategory.Future || category == ESymbolCategory.FutureRolover;
		}

		/// <summary>Replica of _CustomSignal.exchangeZoneIdOf (protected static): exact, case-insensitive token match; first matching token wins.</summary>
		public static string ExchangeZoneIdOf(string exchange)
		{
			if (string.IsNullOrWhiteSpace(exchange)) return null;
			var tok = new System.Text.StringBuilder();
			string e = exchange.ToUpperInvariant();
			for (int i = 0; i <= e.Length; i++)
			{
				if (i < e.Length && char.IsLetterOrDigit(e[i])) { tok.Append(e[i]); continue; }
				if (tok.Length == 0) continue;
				string id = exchangeTokenZoneId(tok.ToString());
				if (id != null) return id;
				tok.Clear();
			}
			return null;
		}

		private static string exchangeTokenZoneId(string token)
		{
			switch (token)
			{
				case "CME": case "XCME": case "GLOBEX": case "CBOT": case "ECBOT": case "CBT": case "XCBT": case "CBOE":
					return "Central Standard Time";
				case "NYMEX": case "XNYM":
					return "Central Standard Time";
				case "COMEX": case "XCEC":   // separate group (RepoLint B.4.3 reserves NYMEX + COMEX lists for the pit-table homes)
					return "Central Standard Time";
				case "NYSE": case "NASDAQ": case "ARCA":
					return "Eastern Standard Time";
				default:
					return null;
			}
		}

		/// <summary>Replica of _CustomSignal.exchangeTimeZoneId (protected virtual, base body): ExchangeZoneIdOf(exchange).</summary>
		public static string ExchangeTimeZoneId(string exchange) { return ExchangeZoneIdOf(exchange); }

		/// <summary>Replica of _CustomSignal.findTzStrict: FindSystemTimeZoneById, null when it does not resolve (no fallback zone).</summary>
		public static TimeZoneInfo FindTzStrict(string id)
		{
			try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
			catch (TimeZoneNotFoundException) { return null; }
			catch (InvalidTimeZoneException) { return null; }
		}

		/// <summary>Replica of _CustomSignal.strictBarTimeZone: Local → Local, GMT → UTC, Exchange → exchange zone or null; anything else null.</summary>
		public static TimeZoneInfo StrictBarTimeZone(IInstrumentSettings info)
		{
			switch (info.TimeZone)
			{
				case RequestTimeZone.Local:
					return TimeZoneInfo.Local;
				case RequestTimeZone.GMT:
					return TimeZoneInfo.Utc;
				case RequestTimeZone.Exchange:
					string id = ExchangeTimeZoneId(info.Exchange);
					return id == null ? null : FindTzStrict(id);
				default:
					return null;
			}
		}

		/// <summary>§7.1 step 1: the profile inputs exactly as _CustomSignal.buildProfiles fills them (InstrumentMcFields.Read + strict zones).
		/// An unmapped category throws InvalidOperationException (ClassOf); the caller logs the Error line and rethrows.</summary>
		public static InstrumentProfile.Inputs ReadInputs(IInstrumentSettings info, out EAssetClass cls)
		{
			cls = ClassOf(info.Category);
			InstrumentProfile.Inputs inputs = InstrumentMcFields.Read(info, cls);
			inputs.barZoneSetting = $"{info.TimeZone}";   // refusal detail only (log), as buildProfiles
			inputs.exchangeZoneId = ExchangeTimeZoneId(info.Exchange);
			inputs.exchangeZone = inputs.exchangeZoneId == null ? null : FindTzStrict(inputs.exchangeZoneId);
			inputs.barZone = StrictBarTimeZone(info);
			return inputs;
		}

		// ---- §8 rule 4: Build Volume On ----

		/// <summary>Replica of _CustomSignal.volumeBasisOf (protected static): Volume → TradeVolume, TickCount → TickCount, else Unknown.</summary>
		public static _OrderFlow.VolumeBasis VolumeBasisOf(BuildVolumeOn bvo)
		{
			switch (bvo)
			{
				case BuildVolumeOn.Volume: return _OrderFlow.VolumeBasis.TradeVolume;
				case BuildVolumeOn.TickCount: return _OrderFlow.VolumeBasis.TickCount;
				default: return _OrderFlow.VolumeBasis.Unknown;
			}
		}

		// ---- §7.6 B2: host glue ----

		/// <summary>Replica of tradingDayKey: futures (_VolumeProfileFuturesBase override) → GlobexDate(barTime); otherwise the _CustomSignal
		/// base rule: autoTradingDayOf under ETradingDayRoll.Auto (autoRoll true, toZone = the host's bar-zone conversion), else the calendar date.</summary>
		public static DateTime TradingDayKey(DateTime barTime, EAssetClass cls, _CmeSessionClock clock, bool autoRoll, Func<DateTime, string, DateTime> toZone)
		{
			if (cls == EAssetClass.Future) return clock.GlobexDate(barTime);
			if (autoRoll) return AutoTradingDayOf(cls, barTime, toZone);
			return barTime.Date;
		}

		/// <summary>Replica of _CustomSignal.autoTradingDayOf: SpotFx = date of (New York time + 7h); Crypto = UTC date; anything else = bar date.</summary>
		public static DateTime AutoTradingDayOf(EAssetClass assetClass, DateTime barTime, Func<DateTime, string, DateTime> toZone)
		{
			switch (assetClass)
			{
				case EAssetClass.SpotFx: return toZone(barTime, "Eastern Standard Time").AddHours(7).Date;
				case EAssetClass.Crypto: return toZone(barTime, "UTC").Date;
				default: return barTime.Date;
			}
		}

		/// <summary>Replica of isRthBar: futures → IsRthValueBarEt(ToEastern(barTime)); the _CustomSignal base → always true.</summary>
		public static bool IsRthBar(DateTime barTime, EAssetClass cls, _CmeSessionClock clock)
		{
			if (cls != EAssetClass.Future) return true;
			return clock.IsRthValueBarEt(clock.ToEastern(barTime));
		}

		/// <summary>Replica of todHalfDay: futures → IsNoRthDay or HolidayHaltEt != null or RthEarlyCloseEt != null; the base → false.</summary>
		public static bool TodHalfDay(DateTime sessionDate, EAssetClass cls, _CmeSessionClock clock)
		{
			if (cls != EAssetClass.Future) return false;
			return clock.IsNoRthDay(sessionDate) || clock.HolidayHaltEt(sessionDate) != null || clock.RthEarlyCloseEt(sessionDate) != null;
		}

		/// <summary>Replica of todMinuteOfSession: futures → ET minute of day − Globex open (18:00), +1440 when negative; the base →
		/// (int)sessionClock(barTime).TotalMinutes with the base sessionClock = barTime.TimeOfDay.</summary>
		public static int TodMinuteOfSession(DateTime barTime, EAssetClass cls, _CmeSessionClock clock)
		{
			if (cls != EAssetClass.Future) return (int)barTime.TimeOfDay.TotalMinutes;
			int m = (int)clock.ToEastern(barTime).TimeOfDay.TotalMinutes - (int)clock.GlobexOpen.TotalMinutes;
			return m < 0 ? m + 1440 : m;
		}

		/// <summary>Replica of rthKnown: futures true (the futures base), otherwise false (the base).</summary>
		public static bool RthKnown(EAssetClass cls) { return cls == EAssetClass.Future; }

		/// <summary>Replica of presetExtraPriceAction: futures → c.ApplyPresetDefaults(EPriceActionPreset.Futures); otherwise no change.</summary>
		public static void PresetExtraPriceAction(PriceActionConfig c, EAssetClass cls)
		{
			if (cls == EAssetClass.Future) c.ApplyPresetDefaults(EPriceActionPreset.Futures);
		}

		/// <summary>Replica of _CustomSignal.dvpEndAgo: the public DvpHtf.EndAgo with the same arguments (1 on Data1 closed bars).</summary>
		public static int DvpEndAgo(bool barZeroClosed, int ringCount, int ringNewestBar, int currentBar)
		{
			return DvpHtf.EndAgo(barZeroClosed, ringCount, ringNewestBar, currentBar);
		}

		/// <summary>Replica of _CustomSignal.ringBarOf(ds, 0): rollBar = rollResetOn(ds); rollMixed = rollResetOn(ds) &amp;&amp; rollMixedOn(ds).</summary>
		public static RingBar RingBarOf(HostBar b, DateTime tradingDay, bool rth, bool rollReset, bool rollMixed)
		{
			return new RingBar { bar = b.bar, time = b.time, tradingDay = tradingDay, o = b.o, h = b.h, l = b.l, c = b.c,
				v = b.v, up = b.up, down = b.down, rth = rth, rollBar = rollReset, rollMixed = rollReset && rollMixed };
		}

		/// <summary>Replica of _CustomSignal.spliceBodyCheck: Minute with size &gt; 1, or Hour.</summary>
		public static bool SpliceBodyCheck(EResolution type, long size)
		{
			switch (type)
			{
				case EResolution.Minute: return size > 1;
				case EResolution.Hour: return true;
				default: return false;
			}
		}
	}
}
