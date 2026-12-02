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

		public static int ScaleQty(ESandboxExit mode, bool headingScales)
		{
			if (headingScales) return 2;
			if (mode == ESandboxExit.Partial1R || mode == ESandboxExit.Partial15R || mode == ESandboxExit.FreeRoll) return 2;
			return 1;
		}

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
