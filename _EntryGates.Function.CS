using System;

namespace PowerLanguage.Function
{
	// ============================================================================================
	// T-SR1 (specs/toolkit-orderflow-sandboxrules-spec.md SR-3): the entry-gate switch, promoted out of
	// sandbox/_SandboxRules.Function.CS so any _CustomSignal signal can use it. MC-free: pure arithmetic on values the
	// host gathers (prior RTH POC, ATR(14), daily SMA200, prior close, session high / low, DVP families).
	// The rules are the 2026-11-15 owner decisions (specs/sandbox-coding-plan.md), moved unchanged.
	// Tests: tests/SandboxRulesParityTests (old vs new on a generated grid) and tests/SandboxCompile (gate probes).
	// ============================================================================================

	/// <summary>
	/// Entry gate. Decision E6: the member order and numeric values are those of the sandbox ESandboxGate, so saved
	/// workspace (.pws / .wsp) Inputs keep their meaning. Do not reorder or insert; append new members at the end only.
	/// </summary>
	public enum EEntryGate
	{
		Off = 0, ValueMigration = 1, Balance = 2, DayType = 3, Noise = 4, Trend = 5, Compression = 6, ThreeFamily = 7, FitRegime = 8
	}

	public static class _EntryGates
	{
		/// <summary>
		/// True when the gate lets this entry through. Off always allows. A gate whose input is missing (NaN prior POC or
		/// SMA, ATR not above 0) blocks.
		/// </summary>
		public static bool GateAllows(EEntryGate gate, bool buy, double close, double priorPoc, double sessionHigh, double sessionLow, double atr, double sma, double priorClose, int families)
		{
			if (gate == EEntryGate.Off) return true;
			if (gate == EEntryGate.ValueMigration) return !double.IsNaN(priorPoc) && (buy ? close >= priorPoc : close <= priorPoc);
			if (gate == EEntryGate.Balance) return atr > 0 && sessionHigh - sessionLow < atr;
			if (gate == EEntryGate.DayType) return atr > 0 && sessionHigh - sessionLow >= atr;
			if (gate == EEntryGate.Noise) return atr > 0 && sessionHigh - sessionLow < 0.5 * atr;
			if (gate == EEntryGate.Trend) return !double.IsNaN(sma) && (buy ? priorClose > sma : priorClose < sma);
			if (gate == EEntryGate.Compression) return atr > 0 && sessionHigh - sessionLow < 0.6 * atr;
			if (gate == EEntryGate.ThreeFamily) return families >= 3;
			if (gate == EEntryGate.FitRegime) return !double.IsNaN(sma) && (buy ? close >= sma : close <= sma);
			return true;
		}

		/// <summary>
		/// What a gate reads, so StartCalc can turn exactly that on when the gate is not Off (Off needs nothing).
		/// ValueMigration reads the prior RTH profile (Own RTH profiles). Trend and FitRegime read the daily SMA200
		/// (NeedsDaily); compressionUsesDaily is for hosts whose Compression arm reads the daily ATR20 (PS-01). ThreeFamily
		/// reads the DVP confluence (DvpConfig). Balance, DayType and Noise read ATR(14) and the session only.
		/// </summary>
		public static void GateNeeds(EEntryGate gate, bool compressionUsesDaily, out bool ownRth, out bool daily, out bool dvp)
		{
			ownRth = gate == EEntryGate.ValueMigration;
			daily = gate == EEntryGate.Trend || gate == EEntryGate.FitRegime || (compressionUsesDaily && gate == EEntryGate.Compression);
			dvp = gate == EEntryGate.ThreeFamily;
		}

		/// <summary>True when the GateAllows arm for this gate reads the daily SMA200.</summary>
		public static bool GateReadsDaily(EEntryGate gate) { return gate == EEntryGate.Trend || gate == EEntryGate.FitRegime; }

		/// <summary>
		/// Why the GateAllows inputs for this gate are not ready, or null when they are. A not-ready gate blocks (GateAllows
		/// would return false on the same inputs); the host logs the reason as a Warning once per day.
		/// </summary>
		public static string GateNotReady(EEntryGate gate, double priorPoc, double sma, double priorClose, double atr, bool dvpOn)
		{
			switch (gate)
			{
				case EEntryGate.Off: return null;
				case EEntryGate.ValueMigration: return priorPoc > 0 ? null : "prior RTH profile not built yet";
				case EEntryGate.Trend: return double.IsNaN(sma) ? "daily SMA200 not ready" : (priorClose > 0 ? null : "prior RTH close unknown");
				case EEntryGate.FitRegime: return double.IsNaN(sma) ? "daily SMA200 not ready" : null;
				case EEntryGate.ThreeFamily: return dvpOn ? null : "DVP engine off";
				case EEntryGate.Balance:
				case EEntryGate.DayType:
				case EEntryGate.Noise:
				case EEntryGate.Compression: return atr > 0 ? null : "ATR(14) not ready";
				default: return null;
			}
		}
	}
}
