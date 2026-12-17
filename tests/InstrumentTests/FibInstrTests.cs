using System;
using PowerLanguage.Function;

// G0-F PR-F1 (specs/g0-fib-mtf-spec.md rev 1.5.5 §6): T-F16 on the <fib-instr> region (FibInstrumentRules) of _FibLevels.Function.CS.
static partial class Program
{
	static void FibInstrTests()
	{
		Check(FibInstrumentRules.TieRule(EAssetClass.Future) == EPivotTieRule.LeftInclusive && FibInstrumentRules.RollReset(EAssetClass.Future)
			&& FibInstrumentRules.RefusalReason(EAssetClass.Future) == null, "T-F16 Future -> LeftInclusive (Futures preset), roll reset on");
		Check(FibInstrumentRules.TieRule(EAssetClass.Stock) == EPivotTieRule.Strict && FibInstrumentRules.TieRule(EAssetClass.SpotFx) == EPivotTieRule.Strict
			&& !FibInstrumentRules.RollReset(EAssetClass.Stock) && !FibInstrumentRules.RollReset(EAssetClass.SpotFx)
			&& FibInstrumentRules.RefusalReason(EAssetClass.Stock) == null && FibInstrumentRules.RefusalReason(EAssetClass.SpotFx) == null, "T-F16 Stock / SpotFx -> Strict, no roll handling");
		foreach (var c in new[] { EAssetClass.Index, EAssetClass.Crypto, EAssetClass.Unsupported })
		{
			bool threw = false; try { FibInstrumentRules.TieRule(c); } catch (ArgumentOutOfRangeException) { threw = true; }
			Check(!FibInstrumentRules.Supported(c) && FibInstrumentRules.RefusalReason(c) != null && FibInstrumentRules.RefusalReason(c).Contains(c.ToString()) && threw,
				"T-F16 " + c + " -> refusal reason (host: InstrumentError.Fail, engine FIB)");
		}
		Check(FibInstrumentRules.Engine == "FIB" && FibInstrumentRules.Action == "use a futures, stock or FX chart", "T-F16 refusal engine and action (spec §6)");
		// the host passes the reason to InstrumentError.Fail, which writes the Error line and throws InstrumentException itself
		var sink = new System.Collections.Generic.List<string>(); bool thrown = false;
		try { InstrumentError.Fail(sink.Add, new InstrumentSubject(FibInstrumentRules.Engine, "@SPX", EAssetClass.Index, "SPX", "Default"), FibInstrumentRules.RefusalReason(EAssetClass.Index), "", FibInstrumentRules.Action); }
		catch (InstrumentException) { thrown = true; }
		Check(thrown && sink.Count == 1 && sink[0].Contains("FIB"), "T-F16 refusal path: one Error line, then InstrumentException");
	}
}
