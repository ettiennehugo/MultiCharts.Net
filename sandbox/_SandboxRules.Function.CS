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
		/// <summary>The sandbox half of a host's flat-by clock, in US Eastern (HHMM). A positive override is returned as given. Zero is five
		/// minutes before the host's regular-session value end, <paramref name="regularValueEndEt"/> (SR-7: the host's m_rthValueEnd, or its
		/// Clock.RthValueEnd, which is the root's M-INSTR RthRows row read in Eastern, or the 16:00 ET default for a root with no row). The host
		/// passes the result to _CustomSignal.etToExchangeHhmm for its exchange-zone clock. Before SR-7 this took the chart name and a
		/// daytime session end and looked the root up in a sandbox pit table; the table is gone, so the name is not needed.</summary>
		public static int FlatByEtHhmm(int etOverrideHhmm, TimeSpan regularValueEndEt)
		{
			if (etOverrideHhmm > 0) return etOverrideHhmm;
			TimeSpan flat = regularValueEndEt - TimeSpan.FromMinutes(5);
			if (flat < TimeSpan.Zero) flat += TimeSpan.FromDays(1);
			return flat.Hours * 100 + flat.Minutes;
		}

		public static int ScaleQty(ESandboxExit mode, bool headingScales)
		{
			if (headingScales) return 2;
			if (mode == ESandboxExit.Partial1R || mode == ESandboxExit.Partial15R || mode == ESandboxExit.FreeRoll) return 2;
			return 1;
		}
	}
}
