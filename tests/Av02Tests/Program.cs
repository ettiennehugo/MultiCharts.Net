using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PowerLanguage.Function;

partial class Program
{
	static int s_pass, s_fail;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b, double eps = 1e-9) { return !double.IsNaN(a) && !double.IsNaN(b) && Math.Abs(a - b) <= eps; }
	static string Src() { return File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_AV_02_ImpulseOriginAVWAP.Strategy.CS"))); }
	static string Code() { return Regex.Replace(Src(), @"//[^\n]*", ""); }

	static int Main()
	{
		Ticks();   // GX spec rev 1.4 §4.14.4 tick rounding (TickTests.cs)
		TestAvwapAccumulator();
		TestTouchZoneAndFailure();
		TestTriggerStopFloorT1();
		TestTrailAndInvalidation();
		TestDailyLimitWindowNews();
		TestAdds();
		TestValidation();
		TestSourceWiring();
		TestHeader17();
		TestTimeSpanFormatsAndAddSegment();
		TestD2();
		Console.WriteLine("Av02Tests: " + s_pass + " passed, " + s_fail + " failed");
		return s_fail == 0 ? 0 : 1;
	}

	// ---- A1. Anchor AVWAP accumulator from the extreme bar (spec 04 §3, §4 item 1) ----
	static void TestAvwapAccumulator()
	{
		var a = new Av02Avwap();
		Check(a.Bars == 0 && double.IsNaN(a.Value) && double.IsNaN(a.Sigma) && double.IsNaN(a.Sma), "A1 empty accumulator is NaN");
		// tp 100 v10; tp 104 v30; tp 106 v10 -> vwap 103.6, sigma sqrt(3.84), sma 103.333...
		a.Add(102, 99, 99, 10);
		Check(Near(a.Value, 100) && Near(a.Sigma, 0), "A1 first bar vwap = tp, sigma 0");
		a.Add(105, 102, 105, 30);
		a.Add(108, 105, 105, 10);
		Check(Near(a.Value, 103.6) && Near(a.Sigma, Math.Sqrt(3.84)), "A1 hand-computed AVWAP 103.6 and sigma sqrt(3.84)");
		Check(Near(a.Sma, (100.0 + 104 + 106) / 3), "A1 K-SMA control = mean typical price since the anchor");
		Check(Near(a.Band(-1), 103.6 - Math.Sqrt(3.84)) && Near(a.Band(0.5), 103.6 + 0.5 * Math.Sqrt(3.84)), "A1 Band(k) = AVWAP + k sigma");
		a.Add(110, 110, 110, 0);
		Check(a.Bars == 4 && Near(a.Value, 103.6), "A1 zero-volume bar counts for SMA but not for the volume-weighted AVWAP");
		a.Reset();
		Check(a.Bars == 0 && double.IsNaN(a.Value), "A1 reset clears");
		var s = new Av02Side(-1);
		s.Has = true; s.Pending = true; s.Trigger = 5;
		s.Disarm();
		Check(s.Has && !s.Pending && double.IsNaN(s.Trigger), "A1 Disarm clears the pending trigger but keeps the anchor");
		s.Clear();
		Check(!s.Has && s.Side == -1, "A1 Clear drops the anchor");
	}

	// ---- A2. First-pullback touch zone and failure (spec 04 §4 items 3, §5a) ----
	static void TestTouchZoneAndFailure()
	{
		// long: low inside [100 - 0.25*2, 100 + 0.5*2] = [99.5, 101]
		Check(_Av02Rules.InTouchZone(+1, 103, 99.5, 100, 2, 0.25, 0.5), "A2 long low at lower edge 99.5 enters");
		Check(_Av02Rules.InTouchZone(+1, 103, 101, 100, 2, 0.25, 0.5), "A2 long low at upper edge 101 enters");
		Check(!_Av02Rules.InTouchZone(+1, 103, 99.25, 100, 2, 0.25, 0.5), "A2 long low below lower edge does not enter");
		Check(!_Av02Rules.InTouchZone(+1, 103, 101.25, 100, 2, 0.25, 0.5), "A2 long low above upper edge does not enter");
		Check(_Av02Rules.InTouchZone(+1, 103, 99.0, 100, 2, 0.5, 0.5), "A2 TouchLowerSigma 0.5 widens the long lower edge to 99.0");
		// short: high inside [100 - 0.5*2, 100 + 0.25*2] = [99, 100.5]
		Check(_Av02Rules.InTouchZone(-1, 100.5, 98, 100, 2, 0.25, 0.5), "A2 short high at 100.5 (AVWAP + 0.25 sigma) enters");
		Check(_Av02Rules.InTouchZone(-1, 99, 98, 100, 2, 0.25, 0.5), "A2 short high at 99 (AVWAP - 0.5 sigma) enters");
		Check(!_Av02Rules.InTouchZone(-1, 100.75, 98, 100, 2, 0.25, 0.5), "A2 short high above AVWAP + 0.25 sigma does not enter");
		Check(!_Av02Rules.InTouchZone(-1, 98.75, 98, 100, 2, 0.25, 0.5), "A2 short high below AVWAP - 0.5 sigma does not enter");
		Check(!_Av02Rules.InTouchZone(+1, 103, 100, double.NaN, 2, 0.25, 0.5), "A2 no zone while AVWAP is NaN");

		Check(_Av02Rules.FailReason(+1, 97.9, 99, 98.5, 100, 2, 95) == "close<avwap-1s", "A2 long close < AVWAP - 1 sigma fails");
		Check(_Av02Rules.FailReason(+1, 99, 99, 94.75, 100, 2, 95) == "below-anchor", "A2 long low < anchor low fails");
		Check(_Av02Rules.FailReason(+1, 98.0, 99, 98.5, 100, 2, 95) == "", "A2 long close == AVWAP - 1 sigma does not fail (strict)");
		Check(_Av02Rules.FailReason(+1, 99, 99, 95, 100, 2, 95) == "", "A2 long low == anchor low does not fail (strict)");
		Check(_Av02Rules.FailReason(-1, 102.1, 101, 100, 100, 2, 105) == "close>avwap+1s", "A2 short close > AVWAP + 1 sigma fails");
		Check(_Av02Rules.FailReason(-1, 101, 105.25, 100, 100, 2, 105) == "above-anchor", "A2 short high > anchor high fails");
		Check(_Av02Rules.FailReason(-1, 102.0, 101, 100, 100, 2, 105) == "", "A2 short close == AVWAP + 1 sigma does not fail");
	}

	// ---- A3. Trigger, initial stop, cost floor, T1 (spec 04 §4 item 4, §5, §5a) ----
	static void TestTriggerStopFloorT1()
	{
		Check(_Av02Rules.TriggerPivotMatches(+1, false, EAv02PivotLabel.HL, 99, 95), "A3 long HL above anchor low triggers");
		Check(!_Av02Rules.TriggerPivotMatches(+1, false, EAv02PivotLabel.Other, 99, 95), "A3 long LL does not trigger");
		Check(!_Av02Rules.TriggerPivotMatches(+1, false, EAv02PivotLabel.HL, 95, 95), "A3 long HL at the anchor low does not trigger");
		Check(!_Av02Rules.TriggerPivotMatches(+1, true, EAv02PivotLabel.HL, 99, 95), "A3 long pivot high does not trigger");
		Check(_Av02Rules.TriggerPivotMatches(-1, true, EAv02PivotLabel.LH, 101, 105), "A3 short LH below anchor high triggers");
		Check(!_Av02Rules.TriggerPivotMatches(-1, true, EAv02PivotLabel.Other, 101, 105), "A3 short HH does not trigger");
		Check(!_Av02Rules.TriggerPivotMatches(-1, true, EAv02PivotLabel.LH, 105, 105), "A3 short LH at the anchor high does not trigger");

		Check(Near(_Av02Rules.TriggerPrice(+1, 101, 99, 0.25), 101.25), "A3 buy-stop = confirming bar high + 1 tick");
		Check(Near(_Av02Rules.TriggerPrice(-1, 101, 99, 0.25), 98.75), "A3 sell-stop = confirming bar low - 1 tick");

		// long: HL 99 -> 98.75; AVWAP 100 sigma 2 -> 98. farther = 98
		Check(Near(_Av02Rules.StructuralStop(+1, 100, 2, 1.0, 99, 0.25), 98), "A3 long stop = farther (lower) of HL - tick and AVWAP - 1 sigma");
		Check(Near(_Av02Rules.StructuralStop(+1, 100, 0.5, 1.0, 99, 0.25), 98.75), "A3 long stop = HL - tick when it is lower than AVWAP - 1 sigma");
		Check(Near(_Av02Rules.StructuralStop(-1, 100, 2, 1.0, 101, 0.25), 102), "A3 short stop = farther (higher) of LH + tick and AVWAP + 1 sigma");
		Check(Near(_Av02Rules.StructuralStop(-1, 100, 0.5, 1.0, 101, 0.25), 101.25), "A3 short stop = LH + tick when higher");

		Check(Near(_Av02Rules.Widen(+1, 101.25, 100, 14 * 0.25), 101.25 - 3.5), "A3 long stop widened to entry - 14 ticks (ES floor)");
		Check(Near(_Av02Rules.Widen(+1, 101.25, 95, 14 * 0.25), 95), "A3 long stop wider than the floor unchanged");
		Check(Near(_Av02Rules.Widen(-1, 98.75, 99, 14 * 0.25), 98.75 + 3.5), "A3 short stop widened upward to entry + floor");
		Check(Near(_Av02Rules.Widen(+1, 101.25, 100, 0), 100) && Near(_Av02Rules.Widen(-1, 98.75, 99, 0), 99), "A3 floor 0 (no cost row) leaves the stop unchanged on both sides");

		Check(_Av02Rules.IsT1Passed(+1, 110, 110) && _Av02Rules.IsT1Passed(+1, 111, 110) && !_Av02Rules.IsT1Passed(+1, 109.75, 110), "A3 long T1 passed when px >= impulse high");
		Check(_Av02Rules.IsT1Passed(-1, 90, 90) && !_Av02Rules.IsT1Passed(-1, 90.25, 90), "A3 short T1 passed when px <= impulse low");
		Check(!_Av02Rules.IsT1Passed(+1, 200, double.NaN), "A3 Trail mode has no T1");
		Check(Near(_Av02Rules.RewardToRisk(+1, 100, 98, 106), 3) && Near(_Av02Rules.RewardToRisk(-1, 100, 102, 94), 3), "A3 reward/risk b");
		Check(Near(_Av02Rules.HalfRetracement(90, 110), 100) && Near(_Av02Rules.HalfRetracement(110, 90), 100), "A3 50% retracement benchmark of anchor -> extreme");
	}

	// ---- A4. EX-04 trail, AVWAP-loss close, anchor invalidation (spec 04 §5, §5a) ----
	static void TestTrailAndInvalidation()
	{
		Check(Near(_Av02Rules.AvwapTrailLevel(+1, 100, 2, 0.25), 99.5) && Near(_Av02Rules.AvwapTrailLevel(-1, 100, 2, 0.25), 100.5), "A4 trail level AVWAP -/+ 2 ticks");
		Check(Near(_Av02Rules.GxTrailHostLevel(+1, 100, 2, 0.25) - 0.25, 99.5), "A4 GX BarExtreme host level - 1 tick = AVWAP - 2 ticks (long)");
		Check(Near(_Av02Rules.GxTrailHostLevel(-1, 100, 2, 0.25) + 0.25, 100.5), "A4 GX BarExtreme host level + 1 tick = AVWAP + 2 ticks (short)");
		Check(_Av02Rules.AvwapLossClose(+1, 99.25, 100, 2, 0.25) && !_Av02Rules.AvwapLossClose(+1, 99.5, 100, 2, 0.25), "A4 long AVWAP-loss close < AVWAP - 2 ticks");
		Check(_Av02Rules.AvwapLossClose(-1, 100.75, 100, 2, 0.25) && !_Av02Rules.AvwapLossClose(-1, 100.5, 100, 2, 0.25), "A4 short AVWAP reclaim close > AVWAP + 2 ticks");
		Check(!_Av02Rules.AvwapLossClose(+1, 0, double.NaN, 2, 0.25), "A4 no AVWAP-loss exit while AVWAP is NaN");
		Check(_Av02Rules.AnchorInvalidClose(+1, 94.75, 95) && !_Av02Rules.AnchorInvalidClose(+1, 95, 95), "A4 long close < anchor low invalidates");
		Check(_Av02Rules.AnchorInvalidClose(-1, 105.25, 105) && !_Av02Rules.AnchorInvalidClose(-1, 105, 105), "A4 short close > anchor high invalidates");
		Check(Near(_Av02Rules.TightenOneWay(+1, 99, 98), 99) && Near(_Av02Rules.TightenOneWay(+1, 99, 99.5), 99.5), "A4 long stop only tightens");
		Check(Near(_Av02Rules.TightenOneWay(-1, 101, 102), 101) && Near(_Av02Rules.TightenOneWay(-1, 101, 100.5), 100.5), "A4 short stop only tightens");
		Check(_Av02Rules.AnchorExpired(6, 5) && !_Av02Rules.AnchorExpired(5, 5), "A4 anchor expires after more than AnchorMaxAgeSessions completed sessions");

		// GX precedence matches spec 04 §5: MM -> stop -> T1 -> news -> FlatBy -> invalidation
		Check(ExitSession.Precedence(false, true, true, true, true, false, true, false, false, "T1") == "STOP", "A4 GX stop before T1");
		Check(ExitSession.Precedence(false, false, true, true, true, false, true, false, false, "T1") == "T1", "A4 GX T1 before news");
		Check(ExitSession.Precedence(false, false, false, true, true, false, true, false, false, "T1") == "NEWS", "A4 GX news before FlatBy");
		Check(ExitSession.Precedence(false, false, false, false, true, false, true, false, false, "T1") == "FLATBY", "A4 GX FlatBy before invalidation");
		Check(ExitSession.Precedence(false, false, false, false, false, false, true, false, false, "T1") == "INVALIDATE", "A4 GX invalidation last");
	}

	// ---- A5. TradesPerDay, entry window, news window (spec 04 §4 item 6, §5) ----
	static void TestDailyLimitWindowNews()
	{
		Check(_Av02Rules.DailyLimitReached(EAv02TradesPerDay.OnePerInstrument, -1, 1, 0), "A5 OnePerInstrument: a long fill ends the day for shorts");
		Check(!_Av02Rules.DailyLimitReached(EAv02TradesPerDay.OnePerInstrument, +1, 0, 0), "A5 OnePerInstrument: no fill yet");
		Check(!_Av02Rules.DailyLimitReached(EAv02TradesPerDay.OnePerSide, -1, 1, 0) && _Av02Rules.DailyLimitReached(EAv02TradesPerDay.OnePerSide, +1, 1, 0), "A5 OnePerSide: long fill blocks longs only");
		Check(!_Av02Rules.DailyLimitReached(EAv02TradesPerDay.Unlimited, +1, 3, 3), "A5 Unlimited: only one trade per anchor");

		Check(!_Av02Rules.InEntryWindow(_Av02Rules.Minutes(930), 945, 1500), "A5 09:30 bar close outside window");
		Check(_Av02Rules.InEntryWindow(_Av02Rules.Minutes(945), 945, 1500), "A5 09:45 included");
		Check(_Av02Rules.InEntryWindow(_Av02Rules.Minutes(1500), 945, 1500), "A5 15:00 (last 15m bar close) included");
		Check(!_Av02Rules.InEntryWindow(_Av02Rules.Minutes(1515), 945, 1500), "A5 15:15 outside window");

		Check(!_Av02Rules.InNewsExitWindow(20, 0, 15), "A5 NewsExitMinutes 0 = off");
		Check(_Av02Rules.InNewsExitWindow(19.9, 5, 15) && !_Av02Rules.InNewsExitWindow(20, 5, 15), "A5 news window edge: N + B = 20 not reached, just under reached");
		Check(!_Av02Rules.InNewsExitWindow(0, 5, 15) && !_Av02Rules.InNewsExitWindow(double.NaN, 5, 15), "A5 no news exit at/after release or without coverage");
	}

	// ---- A6. Adds (spec 04 §5 Adds, §5a) ----
	static void TestAdds()
	{
		Check(_Av02Rules.AddPivotHolds(+1, 100.6, 100, 2, 0.25) && !_Av02Rules.AddPivotHolds(+1, 100.5, 100, 2, 0.25), "A6 long add HL must hold above AVWAP + 0.25 sigma");
		Check(_Av02Rules.AddPivotHolds(-1, 99.4, 100, 2, 0.25) && !_Av02Rules.AddPivotHolds(-1, 99.5, 100, 2, 0.25), "A6 short add LH must hold below AVWAP - 0.25 sigma");
		Check(_Av02Rules.AddProfitGateOk(+1, 102, 100, 1.0, 2) && !_Av02Rules.AddProfitGateOk(+1, 101.75, 100, 1.0, 2), "A6 long add profit gate close >= avg + AddMinR x R");
		Check(_Av02Rules.AddProfitGateOk(-1, 98, 100, 1.0, 2) && !_Av02Rules.AddProfitGateOk(-1, 98.25, 100, 1.0, 2), "A6 short add profit gate close <= avg - AddMinR x R");
		Check(!_Av02Rules.AddProfitGateOk(+1, 200, 100, 1.0, 0), "A6 add gate closed while R unknown");
		Check(Near(_Av02Rules.AddStopCandidate(+1, EAv02AddStopMode.RaiseToAddLow, 98, 99, 0.25), 98.75), "A6 RaiseToAddLow raises long stop to HL - tick");
		Check(Near(_Av02Rules.AddStopCandidate(+1, EAv02AddStopMode.RaiseToAddLow, 99, 99, 0.25), 99), "A6 RaiseToAddLow never lowers a long stop");
		Check(Near(_Av02Rules.AddStopCandidate(-1, EAv02AddStopMode.RaiseToAddLow, 102, 101, 0.25), 101.25), "A6 short add lowers stop to LH + tick");
		Check(Near(_Av02Rules.AddStopCandidate(-1, EAv02AddStopMode.RaiseToAddLow, 101, 101, 0.25), 101), "A6 short add never raises the stop");
		Check(Near(_Av02Rules.AddStopCandidate(+1, EAv02AddStopMode.KeepCurrent, 98, 99, 0.25), 98), "A6 KeepCurrent keeps the stop");
		// open 2 @ 100, add 1 @ 103, stop 99 -> avg 101, risk 2 pts x 50 x 3 = 300; budget 0.01 x 100000 = 1000 -> ok
		Check(_Av02Rules.AddOpenRiskOk(+1, 2, 100, 1, 103, 99, 50, 100000, 0.01), "A6 add open risk within RiskPct x equity");
		Check(!_Av02Rules.AddOpenRiskOk(+1, 2, 100, 1, 103, 99, 50, 20000, 0.01), "A6 add open risk above budget is skipped");
	}

	// ---- A7. Input validation (spec 04 §8) ----
	static List<string> V(double risk = 0.01, int age = 5, int start = 945, int end = 1500, int flat = 1545, int trail = 2, int news = 0, double addR = 1.0, int maxAdds = 2, double impulse = 3.0)
	{
		return _Av02Rules.Validate(impulse, 3.0, 0.25, 0.25, 0.5, 0.5, 1.0, 1.0, trail, 2, maxAdds, 1, addR, 1.0, age, start, end, flat, news, risk, 0.1, 0.01, 25);
	}
	static void TestValidation()
	{
		Check(V().Count == 0, "A7 defaults validate");
		Check(V(risk: 0).Count == 1 && V(risk: 1.0).Count == 0 && V(risk: 1.5).Count == 1, "A7 RiskPct range (0, 1]");
		Check(V(age: 0).Count == 1 && V(age: 11).Count == 1 && V(age: 10).Count == 0, "A7 AnchorMaxAgeSessions 1..10");
		Check(V(start: 1500).Count == 1 && V(end: 1600).Count == 1 && V(start: 960).Count == 1, "A7 window clocks: start < end <= flat, valid clock");
		Check(V(trail: 0).Count == 1, "A7 TrailOffsetTicks >= 1");
		Check(V(news: 121).Count == 1 && V(news: 0).Count == 0, "A7 NewsExitMinutes <= 120");
		Check(V(addR: 0.25).Count == 1 && V(addR: 3.5).Count == 1, "A7 AddMinR 0.5..3");
		Check(V(maxAdds: 5).Count == 1 && V(maxAdds: 0).Count == 0, "A7 MaxAdds 0..4");
		Check(V(impulse: 0).Count == 1 && V(impulse: double.NaN).Count == 1, "A7 ImpulseAtr > 0 and finite");
	}

	// ---- A8. Strategy wiring (source assertions on the real sandbox file) ----
	static void TestSourceWiring()
	{
		string raw = Src(), code = Code();
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "A8 IOG disabled");
		Check(code.Contains("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));"), "A8 #159 shared sizer inputs passed first in StartCalc");
		Check(code.IndexOf("sizerNeeds(", StringComparison.Ordinal) < code.IndexOf("base.StartCalc();", StringComparison.Ordinal), "A8 sizerNeeds before base.StartCalc");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap;"), "A8 ThreeCap default");
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && code.Contains("m_floorResolved = false;") && !code.Contains("requireCostFloor("), "A8 optionalCostFloor(1) resolved once per run behind m_floorResolved (reset in resetRun)");
		int sc = code.IndexOf("protected override void StartCalc()", StringComparison.Ordinal);
		string startCalc = code.Substring(sc, code.IndexOf("private void resetRun()", StringComparison.Ordinal) - sc);
		Check(startCalc.IndexOf("base.StartCalc();", StringComparison.Ordinal) < startCalc.IndexOf("ensureFloor();", StringComparison.Ordinal), "A8 cost floor resolved eagerly at startup");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "A8 PortfolioFamily = AV");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "A8 Table rolls");
		Check(code.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && code.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(FlatHHMM);") && !code.Contains("HoldOvernight;"), "A8 intraday GX FlatBy at FlatHHMM");
		Check(code.Contains("FlatHHMM = 1545;") && code.Contains("EntryStartHHMM = 945;") && code.Contains("EntryEndHHMM = 1500;"), "A8 window 09:45-15:00, flat 15:45 defaults");
		Check(code.Contains("TradesPerDay = ETradesPerDay.OnePerInstrument;") && code.Contains("public enum ETradesPerDay { OnePerInstrument, OnePerSide, Unlimited }"), "A8 TradesPerDay enum default OnePerInstrument");
		Check(code.Contains("TargetMode = ETargetMode.ImpulseHigh;") && code.Contains("AddMode = EAddMode.None;") && code.Contains("Side = ESide.Both;"), "A8 primary defaults ImpulseHigh / None / Both");
		Check(code.Contains("AnchorMaxAgeSessions = 5;"), "A8 anchor max age 5 sessions");
		Check(code.Contains("pivotMode = EPivotMode.AtrZigZag") && code.Contains("role = \"hl\"") && code.Contains("role = \"lh\"") && code.Contains("FractalStrength15m = 3"), "A8 zigzag anchor plus fractal HL/LH instances (strength 3)");
		Check(code.Contains("ETargetMode.ScaleOutThenRunner") && code.Contains("GxConfig.T1ScalePct = 0.5;") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;"), "A8 half at impulse extreme, runner, no break-even");
		Check(code.Contains("GxTrailLow = hostLvl") && code.Contains("GxTrailHigh = hostLvl") && code.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme"), "A8 EX-04 AVWAP trail through GxTrailLow / GxTrailHigh");
		Check(code.Contains("GxInvalidate = true"), "A8 AVWAP-loss and anchor invalidation through GxInvalidate");
		Check(code.Contains("AV02 Info: T1-SKIPPED"), "A8 T1-SKIPPED Info line");
		Check(code.Contains("\"AV02LE\"") && code.Contains("\"AV02SE\"") && code.Contains("\"AV02LA1\"") && code.Contains("\"AV02SA2\""), "A8 order names AV02LE/SE and add legs");
		Check(Regex.Matches(code, @"if \(hostGate\((true|false)\)\) m_\w+\.Send\(").Count == Regex.Matches(code, @"m_\w+\.Send\(").Count, "A8 every entry/add Send sits behind hostGate");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "A8 no arbitrary position-size cap");
		Check(!code.Contains("Enum.Parse") && !code.Contains("GetField(") && !code.Contains("System.Reflection"), "A8 no enum/member lookup by string");
		Check(!Regex.IsMatch(code.Replace("(hhmm / 100)", ""), @"/\s*100(\.0)?"), "A8 no /100 on percentage inputs (HHMM clock split excluded)");
		Check(!code.Contains("[Obsolete"), "A8 no Obsolete members");
		Check(!Regex.IsMatch(code, @"\bESandbox(Gate|Exit|Side)\b") && !code.Contains("[Input] public EEntryGate Gate") && !code.Contains("EGxPreset ExitMode"), "A8 old Gate / ExitMode inputs removed");
		Check(code.Contains("trace(ETraceLevel.Info, ID + \" Info: SKIP \" + reason"), "A8 skipped entries logged at Info with the reason");
		foreach (string rsn in new[] { "no-anchor", "pullback-failed", "event-blackout", "roll-window", "risk-budget", "after-cutoff", "daily-limit", "side-off", "news-window" })
			Check(code.Contains("skip(\"" + rsn + "\""), "A8 skip reason " + rsn + " logged");
		Check(code.Contains("riskBudget$("), "A8 size-0 skip names risk$ and the budget");
		Check(code.Contains("ID + \" ANCHOR tag(") && code.Contains("ID + \" PULLBACK side(") && code.Contains("ID + \" FAIL side("), "A8 §9 ANCHOR / PULLBACK / FAIL journal lines");
		Check(code.Contains("logSignal(\"AV02\""), "A8 logSignal AV02 on triggers");
		Check(code.Contains("ctx[\"p2Avwap\"]") && code.Contains("ctx[\"smaCtrl\"]") && code.Contains("ctx[\"halfRetrace\"]"), "A8 signal ctx carries P2, SMA and 50% retracement shadows");
		Check(code.Contains("EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10;"), "A8 tier-1 blackout -2/+10");
		Check(code.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;") && code.Contains("GxMinutesToNews = minutesToNews();"), "A8 NewsExitMinutes wired to GX");
		Check(code.Contains("portfolioArmAdd("), "A8 adds armed with portfolioArmAdd");
		Check(raw.Contains("// Input: NoEntryMinutesBeforeFlat") && raw.Contains("// Default: 25 minutes"), "A8 NoEntryMinutesBeforeFlat documented");
		Check(code.Contains("NoEntryMinutesBeforeFlat = 25;"), "A8 NoEntryMinutesBeforeFlat default 25");
	}

	// ---- A9. Header §17 completeness and short-side notice ----
	static void TestHeader17()
	{
		string raw = Src();
		int unconf = Regex.Matches(raw, @"SHORT SIDE UNCONFIRMED — testing must confirm short-side trades \(Prog §7\.9 item 11\)").Count;
		Check(unconf >= 4, "A9 SHORT SIDE UNCONFIRMED notice in header and short branches (" + unconf + ")");
		var inputs = Regex.Matches(raw, @"\[Input\]\s*public\s+\S+\s+(\w+)\s*\{");
		Check(inputs.Count == 36, "A9 AV-02 declares 36 [Input] properties (found " + inputs.Count + ")");
		int a = raw.IndexOf("// ## 17. Parameters", StringComparison.Ordinal);
		int b = raw.IndexOf("// ## 18. Acceptance policy", StringComparison.Ordinal);
		string sec17 = raw.Substring(a, b - a);
		var documented = new HashSet<string>();
		foreach (Match m in Regex.Matches(sec17, @"// Input: ([^\n]*)"))
			foreach (string n in m.Groups[1].Value.Split('/')) documented.Add(n.Trim());
		int missing = 0;
		foreach (Match m in inputs) if (!documented.Contains(m.Groups[1].Value)) { missing++; Console.WriteLine("  missing §17 doc for input: " + m.Groups[1].Value); }
		Check(missing == 0, "A9 every [Input] has its own §17 block");
		// each block: from its // Input: line to the next, all 7 fields present
		var parts = Regex.Split(sec17.Substring(sec17.IndexOf("// Input:", StringComparison.Ordinal)), @"(?=// Input: )");
		int badBlocks = 0, blocks = 0;
		foreach (string p in parts)
		{
			if (!p.StartsWith("// Input: ", StringComparison.Ordinal)) continue;
			blocks++;
			foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" })
				if (!p.Contains(f)) { badBlocks++; Console.WriteLine("  §17 block missing " + f + ": " + p.Split('\n')[0]); break; }
		}
		Check(badBlocks == 0 && blocks >= 30, "A9 every §17 block has all 7 fields (" + blocks + " blocks)");
	}

	// ---- A10. TimeSpan format regression and onAddFill segment R (VW-01 #237 lessons) ----
	static void TestTimeSpanFormatsAndAddSegment()
	{
		TimeSpan et = new TimeSpan(10, 35, 0);
		string ok = null;
		try { ok = et.ToString(@"hh\:mm", CultureInfo.InvariantCulture); } catch (FormatException) { }
		Check(ok == "10:35", "A10 TimeSpan.ToString(@\"hh\\:mm\") formats 10:35");
		bool threw = false;
		try { et.ToString("hh:mm", CultureInfo.InvariantCulture); } catch (FormatException) { threw = true; }
		Check(threw, "A10 unescaped TimeSpan.ToString(\"hh:mm\") throws FormatException");

		string raw = Src();
		int scanned = 0; var badHits = new List<string>();
		foreach (Match m in Regex.Matches(raw, @"\.ToString\(\s*(@?)""((?:[^""\\]|\\.|"""")*)"""))
		{
			scanned++;
			string fmt = m.Groups[2].Value;
			bool verbatim = m.Groups[1].Value == "@";
			string probe = verbatim ? fmt.Replace("\"\"", "\"") : fmt.Replace("\\\\", "\\");
			string stripped = probe.Replace("\\:", "");
			if (!verbatim) stripped = stripped.Replace("':'", "");
			if (stripped.Contains(":") && LooksLikeTimeSpanFormat(probe)) badHits.Add(fmt);
		}
		Check(scanned >= 5, "A10 scanned ToString format literals in AV-02 (" + scanned + ")");
		Check(badHits.Count == 0, "A10 no TimeSpan format with an unescaped ':' in AV-02" + (badHits.Count == 0 ? "" : ": " + string.Join(" | ", badHits.ToArray())));
		Check(ScannerFlags(".ToString(@\"hh:mm\", CultureInfo.InvariantCulture)"), "A10 scanner self-test flags unescaped @\"hh:mm\"");
		Check(!ScannerFlags(".ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && !ScannerFlags(".ToString(\"yyyy-MM-dd HH:mm\", CultureInfo.InvariantCulture)"), "A10 scanner passes escaped TimeSpan and DateTime formats");

		int a = raw.IndexOf("private void onAddFill(", StringComparison.Ordinal);
		int b = raw.IndexOf("private void manageAdds(", StringComparison.Ordinal);
		string body = a >= 0 && b > a ? raw.Substring(a, b - a) : "";
		int close = body.IndexOf("if (p.SegmentOneR > 0) p.ClosedSegmentR += segOpen / p.SegmentOneR;", StringComparison.Ordinal);
		int zero = body.IndexOf("p.SegmentRealized = 0;", StringComparison.Ordinal);
		int lots = body.IndexOf("p.Lots.Add(", StringComparison.Ordinal);
		int reseg = body.IndexOf("p.SegmentOneR = segR * bpv * p.SegmentQty;", StringComparison.Ordinal);
		Check(close >= 0 && zero > close && lots > zero && reseg > lots, "A10 onAddFill closes old-segment R before adding lots and resetting SegmentOneR");
	}

	static bool LooksLikeTimeSpanFormat(string fmt)
	{
		if (fmt.Contains("yyyy") || fmt.Contains("HH") || fmt.Contains("MM") || fmt.Contains("dd")) return false;
		return Regex.IsMatch(fmt, @"[hmsf]");
	}

	static bool ScannerFlags(string src)
	{
		foreach (Match m in Regex.Matches(src, @"\.ToString\(\s*(@?)""((?:[^""\\]|\\.|"""")*)"""))
		{
			string fmt = m.Groups[2].Value;
			bool verbatim = m.Groups[1].Value == "@";
			string probe = verbatim ? fmt : fmt.Replace("\\\\", "\\");
			string stripped = probe.Replace("\\:", "");
			if (!verbatim) stripped = stripped.Replace("':'", "");
			if (stripped.Contains(":") && LooksLikeTimeSpanFormat(probe)) return true;
		}
		return false;
	}

	// ---- D2. Behavioural differences vs the pre-rebuild sandbox AV-02 (origin/main 35039dc) ----
	static void TestD2()
	{
		string code = Code();
		// old port: long only, no Side input
		Check(code.Contains("[Input] public ESide Side { get; set; }") && code.Contains("m_seStp = OrderCreator.Stop("), "D2 #1 full-spec adds the short side (old port long only)");
		// old port: buy-stop = pullback bar high + tick; full-spec: confirmed fractal HL confirming bar
		Check(code.Contains("pv.extremeTime < a.PullbackTime"), "D2 #2 trigger is a confirmed fractal HL/LH inside the first pullback (old port used the pullback bar high)");
		// old port: no first-pullback-only state
		Check(code.Contains("a.Pullback = true; a.PullbackTime = t;"), "D2 #3 first-pullback state per anchor");
		// old port: no close < AVWAP - 1 sigma failure
		Check(_Av02Rules.FailReason(+1, 97.9, 99, 98.5, 100, 2, 95) == "close<avwap-1s", "D2 #4 close < AVWAP - 1 sigma fails the pullback (old port had no such failure)");
		// old port: full exit at impulse high, no trail
		Check(!code.Contains("ETargetMode.SingleTarget") && code.Contains("ETrailMode.BarExtreme"), "D2 #5 half at impulse extreme + AVWAP trail (old port SingleTarget full exit, TrailMode.None)");
		// old port: no anchor invalidation exit
		Check(code.Contains("_Av02Rules.AnchorInvalidClose(m_side, cl, m_tradeAnchorPx)"), "D2 #6 anchor-low invalidation exit (old port none)");
		// old port: anchor max age engine default 10
		Check(code.Contains("AnchorMaxAgeSessions = 5;"), "D2 #7 anchor max age 5 (old port 10)");
		// old port: no entry window 09:45-15:00
		Check(code.Contains("_Av02Rules.InEntryWindow((int)et.TotalMinutes, EntryStartHHMM, EntryEndHHMM)"), "D2 #8 09:45-15:00 ET entry window (old port only flat-by cutoff)");
		// old port header said stop nearer of pullback low and AVWAP - 1 sigma; code used min (farther). Full-spec farther.
		Check(Near(_Av02Rules.StructuralStop(+1, 100, 2, 1.0, 99, 0.25), 98), "D2 #9 stop is the farther of HL - tick and AVWAP - 1 sigma");
	}
}
