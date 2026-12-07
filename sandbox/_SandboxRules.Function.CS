using System;

namespace PowerLanguage.Strategy
{
	/// <summary>Sandbox-only decisions. Flat-by is no longer here (SR-8): a host sets GxConfig.FlatByHHMM = -1 and GX resolves it from the root's
	/// regular-session row in the exchange zone, five minutes before its value end. Kept for saved sandbox Inputs until T-SR2. Same member order and values as PowerLanguage.Function.ETradeSide (E6).</summary>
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
		public static int ScaleQty(ESandboxExit mode, bool headingScales)
		{
			if (headingScales) return 2;
			if (mode == ESandboxExit.Partial1R || mode == ESandboxExit.Partial15R || mode == ESandboxExit.FreeRoll) return 2;
			return 1;
		}
	}
}
