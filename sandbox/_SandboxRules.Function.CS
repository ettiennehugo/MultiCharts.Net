using System;

namespace PowerLanguage.Strategy
{
	/// <summary>Sandbox-only decisions. GX reads FlatByHHMM in the exchange zone. The flat is five minutes before that market's regular close.
	/// Kept for saved sandbox Inputs until T-SR2. Same member order and values as PowerLanguage.Function.ETradeSide (E6).</summary>
	public enum ESandboxSide { Long, Short, Both }

	/// <summary>Kept for saved sandbox Inputs until T-SR2. Same member order and values as PowerLanguage.Function.EEntryGate (E6).</summary>
	public enum ESandboxGate
	{
		Off, ValueMigration, Balance, DayType, Noise, Trend, Compression, ThreeFamily, FitRegime
	}

	/// <summary>Kept for saved sandbox Inputs until T-SR2. Same member order and values as PowerLanguage.Function.EGxPreset (E6).</summary>
	public enum ESandboxExit
	{
		Off, HvnTarget, NakedPoc, BalanceWidth, Partial1R, FixedR, Partial15R, BreakEven3R, FreeRoll
	}

	/// <summary>Kept until T-SR2. Same member order and values as PowerLanguage.Function.ERestStep (E6).</summary>
	public enum ERest { Look, InPosition, Done, Resend }

	public static class _SandboxRules
	{
		/// <summary>Analyst MC17 run (A2-15): MaxBarsBack-safe lookback. Sandbox studies run at MaxBarsBack 49, so Bars.X[ago] past 49
		/// aborts the study. Studies read deeper Data1 history from an engine ring (requireRing in StartCalc) through this:
		/// the closed bar `ago` (0 = this bar), or a NaN bar with time MinValue while the ring is still shorter than ago.</summary>
		[Obsolete("use PowerLanguage.Function._BarRing.AgoOrNaN")]
		public static PowerLanguage.Function.RingBar RingAgo(PowerLanguage.Function._BarRing r, int ago) { return r == null ? PowerLanguage.Function._BarRing.NaNBar : r.AgoOrNaN(ago); }

		/// <summary>Regular close in US Eastern. The named pits and index futures come from the sandbox table. Anything else uses a daytime session-template end, then 16:00 ET (a stock close).</summary>
		public static TimeSpan RegularCloseEt(string symbol, TimeSpan listedSessionEnd)
		{
			string root = Root(symbol);
			if (root == "CL") return new TimeSpan(14, 30, 0);
			if (root == "GC") return new TimeSpan(13, 30, 0);
			if (root == "ZN" || root == "6E") return new TimeSpan(15, 0, 0);
			if (root == "ES" || root == "NQ" || root == "MES" || root == "MNQ" || root == "YM" || root == "RTY")
				return new TimeSpan(16, 0, 0);
			if (listedSessionEnd > new TimeSpan(12, 0, 0) && listedSessionEnd < new TimeSpan(17, 0, 0))
				return listedSessionEnd;
			return new TimeSpan(16, 0, 0);
		}

		public static TimeSpan DaytimeEnd(TimeSpan listedEnd)
		{
			if (listedEnd > new TimeSpan(12, 0, 0) && listedEnd < new TimeSpan(17, 0, 0)) return listedEnd;
			return TimeSpan.Zero;
		}

		/// <summary>The sandbox half of a host's flat-by clock, in US Eastern (HHMM). A positive override is returned as given. Zero is five
		/// minutes before RegularCloseEt (the SR-7 pit table, which stays here until SR-7 is decided). The host passes the result to
		/// _CustomSignal.etToExchangeHhmm for its exchange-zone clock, so the clock is exactly what the removed FlatBy returned.</summary>
		public static int FlatByEtHhmm(int etOverrideHhmm, string symbol, TimeSpan listedSessionEnd)
		{
			if (etOverrideHhmm > 0) return etOverrideHhmm;
			TimeSpan flat = RegularCloseEt(symbol, listedSessionEnd) - TimeSpan.FromMinutes(5);
			if (flat < TimeSpan.Zero) flat += TimeSpan.FromDays(1);
			return flat.Hours * 100 + flat.Minutes;
		}

		/// <summary>Regular-session start, end, and value end. A futures base passes the three spans to ApplyPit.</summary>
		public static void PitWindows(string symbol, TimeSpan listedEnd, out TimeSpan start, out TimeSpan end, out TimeSpan valueEnd)
		{
			valueEnd = RegularCloseEt(symbol, listedEnd);
			end = valueEnd;
			start = new TimeSpan(9, 30, 0);
			string root = Root(symbol);
			if (root == "CL") start = new TimeSpan(9, 0, 0);
			else if (root == "GC" || root == "ZN" || root == "6E") start = new TimeSpan(8, 20, 0);
		}

		public static void ApplyPit(string name, ref TimeSpan start, ref TimeSpan end, ref TimeSpan valueEnd, TimeSpan listedEnd)
		{
			string root = Root(name);
			if (root == "CL") { start = new TimeSpan(9, 0, 0); end = new TimeSpan(14, 30, 0); }
			else if (root == "GC") { start = new TimeSpan(8, 20, 0); end = new TimeSpan(13, 30, 0); }
			else if (root == "ZN" || root == "6E") { start = new TimeSpan(8, 20, 0); end = new TimeSpan(15, 0, 0); }
			valueEnd = RegularCloseEt(name, listedEnd);
		}

		public static void ApplyPit(string name, ref TimeSpan start, ref TimeSpan end, ref TimeSpan valueEnd)
		{
			ApplyPit(name, ref start, ref end, ref valueEnd, valueEnd);
		}

		// T-SR1: the gate rules live in _EntryGates (production, EEntryGate). These forwarders keep the sandbox hosts compiling
		// until their migration PR (T-SR2); ESandboxGate and EEntryGate share member order and values (E6), so the cast is exact.
		[Obsolete("use PowerLanguage.Function._EntryGates.GateAllows")]
		public static bool GateAllows(ESandboxGate gate, bool buy, double close, double priorPoc, double sessionHigh, double sessionLow, double atr, double sma, double priorClose, int families) { return PowerLanguage.Function._EntryGates.GateAllows((PowerLanguage.Function.EEntryGate)(int)gate, buy, close, priorPoc, sessionHigh, sessionLow, atr, sma, priorClose, families); }

		[Obsolete("use PowerLanguage.Function._EntryGates.GateNeeds")]
		public static void GateNeeds(ESandboxGate gate, bool compressionUsesDaily, out bool ownRth, out bool daily, out bool dvp) { PowerLanguage.Function._EntryGates.GateNeeds((PowerLanguage.Function.EEntryGate)(int)gate, compressionUsesDaily, out ownRth, out daily, out dvp); }

		[Obsolete("use PowerLanguage.Function._EntryGates.GateReadsDaily")]
		public static bool GateReadsDaily(ESandboxGate gate) { return PowerLanguage.Function._EntryGates.GateReadsDaily((PowerLanguage.Function.EEntryGate)(int)gate); }

		[Obsolete("use PowerLanguage.Function._EntryGates.GateNotReady")]
		public static string GateNotReady(ESandboxGate gate, double priorPoc, double sma, double priorClose, double atr, bool dvpOn) { return PowerLanguage.Function._EntryGates.GateNotReady((PowerLanguage.Function.EEntryGate)(int)gate, priorPoc, sma, priorClose, atr, dvpOn); }

		[Obsolete("use PowerLanguage.Function.ExitConfig.ApplyPreset / PresetParams")]
		public static bool ScaleExit(ESandboxExit mode, out double t1R, out int scalePct, out bool breakEven) { return PowerLanguage.Function.ExitConfig.PresetParams((PowerLanguage.Function.EGxPreset)(int)mode, out t1R, out scalePct, out breakEven); }

		public static int ScaleQty(ESandboxExit mode, bool headingScales)
		{
			if (headingScales) return 2;
			if (mode == ESandboxExit.Partial1R || mode == ESandboxExit.Partial15R || mode == ESandboxExit.FreeRoll) return 2;
			return 1;
		}

		// T-SR1 SR-2: the rules live in PowerLanguage.Function.RestingEntryState; these forwarders copy the host's ref fields in and out.
		[Obsolete("use PowerLanguage.Function.RestingEntryState.Step")]
		public static ERest Rest(int position, ref int prev, ref bool filled, ref int fillAnchor, int anchor, ref bool restOn, bool windowOpen)
		{
			var st = new PowerLanguage.Function.RestingEntryState { PrevPosition = prev, Filled = filled, FillAnchor = fillAnchor, On = restOn };
			ERest r = (ERest)(int)st.Step(position, anchor, windowOpen);
			prev = st.PrevPosition; filled = st.Filled; fillAnchor = st.FillAnchor; restOn = st.On;
			return r;
		}

		/// <summary>Coder 2026-11-22 (Analyst native retest of #152: A2-28 / A2-35 stopped on the fill bar, then re-entered): a position
		/// that opens and closes inside one bar never shows MarketPosition != 0 on a bar close, so the position test alone misses
		/// the fill. entriesToday is the strategy's entry count for this trading day from the position history (TradesToday); a
		/// rise since the last call is a fill on the resting anchor, whether or not the position is still open.</summary>
		[Obsolete("use PowerLanguage.Function.RestingEntryState.Step")]
		public static ERest Rest(int position, int entriesToday, ref int seenEntries, ref int prev, ref bool filled, ref int fillAnchor, int anchor, ref bool restOn, bool windowOpen)
		{
			var st = new PowerLanguage.Function.RestingEntryState { PrevPosition = prev, SeenEntries = seenEntries, Filled = filled, FillAnchor = fillAnchor, On = restOn };
			ERest r = (ERest)(int)st.Step(position, entriesToday, anchor, windowOpen);
			seenEntries = st.SeenEntries; prev = st.PrevPosition; filled = st.Filled; fillAnchor = st.FillAnchor; restOn = st.On;
			return r;
		}

		/// <summary>Owner 2026-11-22 16:39 CT (A2-28): "use T1 halfway between entry and mu_major when the void is behind entry".
		/// T1 distance in points from the entry: the midpoint of entry and target rounded to the tick, kept at least one tick beyond the
		/// entry and one tick short of the target (the correct side). NaN when the target is less than two ticks away.</summary>
		[Obsolete("use ExitConfig.T1Mode = ET1Mode.MidToTarget (or PowerLanguage.Function._ExitEngine.MidT1Points)")]
		public static double MidT1Points(bool longSide, double entry, double target, double tick) { return PowerLanguage.Function._ExitEngine.MidT1Points(longSide, entry, target, tick); }

		[Obsolete("use PowerLanguage.Function._EntryGates.SideAllows")]
		public static bool Allows(ESandboxSide side, bool buy) { return PowerLanguage.Function._EntryGates.SideAllows((PowerLanguage.Function.ETradeSide)(int)side, buy); }

		static string Root(string name)
		{
			if (string.IsNullOrEmpty(name)) return "";
			int i = 0;
			while (i < name.Length && !char.IsLetter(name[i])) i++;
			int j = i;
			while (j < name.Length && char.IsLetter(name[j])) j++;
			if (j < name.Length && char.IsDigit(name[j]))
			{
				string with = name.Substring(i, j - i + 1).ToUpperInvariant();
				if (with == "6E") return with;
			}
			return name.Substring(i, j - i).ToUpperInvariant();
		}
	}
}
