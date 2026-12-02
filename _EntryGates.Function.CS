using System;

namespace PowerLanguage.Function
{
	// ============================================================================================
	// T-SR1 (specs/toolkit-orderflow-sandboxrules-spec.md SR-1, SR-2, SR-3): the side switch, the resting-entry state and the entry-gate switch, promoted out of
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

	/// <summary>T-SR1 SR-1: which side a setup may trade. Decision E6: same member order and values as the sandbox ESandboxSide.</summary>
	public enum ETradeSide { Long = 0, Short = 1, Both = 2 }

	/// <summary>T-SR1 SR-2: one resting-entry step. Decision E6: same member order and values as the sandbox ERest.
	/// Look = no resting order, the host may look for a setup; InPosition = a position is open (resting stops);
	/// Done = the setup filled on this anchor, or its window closed (resting stops); Resend = keep the resting order this bar.</summary>
	public enum ERestStep { Look = 0, InPosition = 1, Done = 2, Resend = 3 }

	/// <summary>
	/// T-SR1 SR-2: the MC-free state of one resting entry (one instance per setup). It replaces the five ref fields each sandbox host
	/// carried for the removed _SandboxRules.Rest: previous position, entries seen today, filled, fill anchor, and On (the host sets On when it
	/// sends the resting order). The rules are the sandbox Rest overloads, unchanged, including the fill-bar re-entry fix (432837a):
	/// a rise in today's entry count is a fill on this anchor even if the position opened and closed inside one bar.
	/// Sandbox hosts now use the _CustomSignal RestingEntry wrapper, which reads StrategyInfo.MarketPosition and TradesToday itself.
	/// </summary>
	public sealed class RestingEntryState
	{
		public int PrevPosition;
		public int SeenEntries;
		public bool Filled;
		public int FillAnchor;
		public bool On;

		/// <summary>One step from the bar-close position only (the sandbox Rest without an entry count).</summary>
		public ERestStep Step(int position, int anchor, bool windowOpen)
		{
			if (PrevPosition == 0 && position != 0) { Filled = true; FillAnchor = anchor; }
			PrevPosition = position;
			if (position != 0) { On = false; return ERestStep.InPosition; }
			if (Filled && FillAnchor == anchor) { On = false; return ERestStep.Done; }
			if (!On) return ERestStep.Look;
			if (!windowOpen) { On = false; return ERestStep.Done; }
			return ERestStep.Resend;
		}

		/// <summary>One step with today's entry count (TradesToday): a rise since the last step is a fill on this anchor.</summary>
		public ERestStep Step(int position, int entriesToday, int anchor, bool windowOpen)
		{
			if (entriesToday > SeenEntries) { Filled = true; FillAnchor = anchor; }
			SeenEntries = entriesToday;
			return Step(position, anchor, windowOpen);
		}
	}

	public static class _EntryGates
	{
		/// <summary>T-SR1 SR-1: true when the side lets this entry through (Both allows either; Long only buys; Short only sells).
		/// The protected _CustomSignal.sideAllows wrapper lands with the SR-3 host helpers.</summary>
		public static bool SideAllows(ETradeSide side, bool buy)
		{
			if (side == ETradeSide.Both) return true;
			return buy ? side == ETradeSide.Long : side == ETradeSide.Short;
		}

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
