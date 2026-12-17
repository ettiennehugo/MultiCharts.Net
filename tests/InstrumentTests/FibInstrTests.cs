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
		FibSessionLabelTests();
	}

	// ---- #223 native check: FIB CONFIG dailySession / h60Align read Unknown on every chart (labels computed at StartCalc) ----
	static void FibSessionLabelTests()
	{
		var g = Globex9();
		var es = InstrumentProfile.Build(In("@ES", EAssetClass.Future, "ES", 25, 100, 50), null, null);
		Check(FibInstrumentRules.SessionLabel(es) == "Unknown" && FibInstrumentRules.SessionLabel(null) == "Unknown",
			"#223 session label: a StartCalc profile (sessions not filled yet) is Unknown - the labels must be read on the first bar");
		var esFull = es.WithSessions(g, g, FB, null);
		Check(FibInstrumentRules.SessionLabel(esFull) == "Other", "#223 session label: @ES Default/Globex daily session (overnight) is Other, got " + FibInstrumentRules.SessionLabel(esFull));
		var rth = Daily(DayOfWeek.Monday, DayOfWeek.Friday, new TimeSpan(9, 30, 0), new TimeSpan(16, 0, 0), false);
		var esRth = es.WithSessions(rth, rth, FB, null);
		Check(FibInstrumentRules.SessionLabel(esRth) == "RTH", "#223 session label: @ES daily on an RTH 09:30-16:00 template is RTH, got " + FibInstrumentRules.SessionLabel(esRth));
		var spyDump = Dumps().Find(d => d.Name == "SPY");
		var pltr = InstrumentProfile.Build(In("PLTR", EAssetClass.Stock, "PLTR", 1, 100, 1), null, null);
		var pltrFull = pltr.WithSessions(spyDump.FirstBar, spyDump.FirstBar, FB, null);
		bool spyRth = true; var spyTxt = new System.Collections.Generic.List<string>();
		foreach (var x in spyDump.FirstBar) { if (x.StartTime != new TimeSpan(9, 30, 0) || x.EndTime != new TimeSpan(16, 0, 0)) spyRth = false; string t = x.StartTime + "-" + x.EndTime; if (!spyTxt.Contains(t)) spyTxt.Add(t); }
		Check(FibInstrumentRules.SessionLabel(pltrFull) == (spyRth ? "RTH" : "Other"), "#223 session label: PLTR stock daily (SPY dump sessions " + string.Join(",", spyTxt) + ") is " + (spyRth ? "RTH" : "Other") + ", got " + FibInstrumentRules.SessionLabel(pltrFull));
		var pltrRth = pltr.WithSessions(rth, rth, FB, null);
		Check(FibInstrumentRules.SessionLabel(pltrRth) == "RTH", "#223 session label: PLTR daily on a 09:30-16:00 template is RTH, got " + FibInstrumentRules.SessionLabel(pltrRth));
		// host wiring: the labels are appended when FIB CONFIG is written (first calculated bar), not baked in startFib (StartCalc)
		string host = System.IO.File.ReadAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "_CustomSignal.Strategy.CS")));
		int sf = host.IndexOf("private void startFib()", StringComparison.Ordinal), sfEnd = host.IndexOf("private void stepFib()", sf, StringComparison.Ordinal);
		Check(sf > 0 && sfEnd > sf && host.IndexOf("fibSessionLabel(", sf, sfEnd - sf, StringComparison.Ordinal) < 0
			&& host.Contains("m_fibConfigLine + fibSessionLabels()") && host.Contains("dailySession=\" + dailySession"),
			"#223 host: startFib (StartCalc) does not compute the session labels; FIB CONFIG appends them on the first calculated bar");
	}
}
