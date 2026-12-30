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
	static string Src() { return File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_AV_01_SwingHighAVWAP.Strategy.CS"))); }
	static string Code() { return Regex.Replace(Src(), @"//[^\n]*", ""); }

	static int Main()
	{
		Ticks();   // GX spec rev 1.4 §4.14.4 tick rounding (TickTests.cs)
		TestAvwapAtr();
		TestSetupStateMachine();
		TestFilterDelta();
		TestTriggerStopFloorT1();
		TestTrailInvalidationRoll();
		TestWindowNewsAnchor();
		TestAdds();
		TestValidation();
		TestSourceWiring();
		TestHeader17();
		TestTimeSpanFormatsAndAddSegment();
		TestD2();
		Console.WriteLine("Av01Tests: " + s_pass + " passed, " + s_fail + " failed");
		return s_fail == 0 ? 0 : 1;
	}

	// ---- A1. Anchor AVWAP accumulator and Wilder ATR (spec 05 §3) ----
	static void TestAvwapAtr()
	{
		var a = new Av01Avwap();
		Check(a.Bars == 0 && double.IsNaN(a.Value) && double.IsNaN(a.Sma), "A1 empty accumulator is NaN");
		a.Add(102, 99, 99, 10); a.Add(105, 102, 105, 30); a.Add(108, 105, 105, 10);
		Check(Near(a.Value, 103.6), "A1 hand-computed AVWAP 103.6 (tp 100 v10, 104 v30, 106 v10)");
		Check(Near(a.Sma, (100.0 + 104 + 106) / 3), "A1 K-SMA control = mean typical price since the anchor");
		a.Add(110, 110, 110, 0);
		Check(a.Bars == 4 && Near(a.Value, 103.6), "A1 zero-volume bar counts for SMA but not for the AVWAP");
		var c = new Av01Avwap(); c.CopyFrom(a);
		Check(c.Bars == 4 && Near(c.Value, 103.6), "A1 CopyFrom copies the accumulator");
		a.Reset();
		Check(a.Bars == 0 && double.IsNaN(a.Value) && Near(c.Value, 103.6), "A1 reset clears only the original");
		var atr = new Av01Atr(3);
		atr.Add(10, 8, 9);
		Check(double.IsNaN(atr.Value), "A1 ATR NaN during warm-up");
		atr.Add(11, 9, 10); atr.Add(12, 10, 11);
		Check(Near(atr.Value, 2), "A1 ATR(3) seeds with the mean true range (2)");
		atr.Add(15, 11, 14);   // TR = max(4, |15-11|, |11-11|) = 4 -> (2*2 + 4)/3
		Check(Near(atr.Value, 8.0 / 3), "A1 Wilder smoothing (2*2+4)/3");
		var s = new Av01Side(+1);
		s.Has = true; s.Count = 7; s.Reclaimed = true; s.Pending = true; s.Trigger = 5;
		s.Disarm();
		Check(s.Has && s.Reclaimed && !s.Pending && double.IsNaN(s.Trigger), "A1 Disarm clears the pending trigger but keeps anchor and reclaim");
		s.ResetSetup();
		Check(s.Has && s.Count == 0 && !s.Reclaimed, "A1 ResetSetup clears the spell and the reclaim");
		s.Clear();
		Check(!s.Has && s.Side == +1, "A1 Clear drops the anchor");
	}

	// ---- A2. Spell / reclaim / cancel state machine with the δ60 dead band (spec 05 §4 items 2-3) ----
	static void TestSetupStateMachine()
	{
		int n = 0; bool rec = false;
		const double av = 100, d = 0.5;
		for (int i = 0; i < 9; i++) Check(_Av01Rules.SetupStep(+1, 99, av, d, 10, ref n, ref rec) == EAv01SetupEvent.Spell, "A2 close below AVWAP extends the spell (" + (i + 1) + ")");
		Check(_Av01Rules.SetupStep(+1, 100.3, av, d, 10, ref n, ref rec) == EAv01SetupEvent.DeadBand && n == 9 && !rec, "A2 close inside [AVWAP, AVWAP+δ] neither extends nor resets");
		Check(_Av01Rules.SetupStep(+1, 100.6, av, d, 10, ref n, ref rec) == EAv01SetupEvent.Reset && n == 0 && !rec, "A2 reclaim close after only 9 bars resets the spell");
		for (int i = 0; i < 10; i++) _Av01Rules.SetupStep(+1, 99.9, av, d, 10, ref n, ref rec);
		Check(n == 10, "A2 ten closes below counted");
		Check(_Av01Rules.SetupStep(+1, 100.5, av, d, 10, ref n, ref rec) == EAv01SetupEvent.DeadBand && !rec, "A2 a close exactly at AVWAP+δ is not a reclaim (strictly above)");
		Check(_Av01Rules.SetupStep(+1, 100.51, av, d, 10, ref n, ref rec) == EAv01SetupEvent.Reclaim && rec, "A2 close > AVWAP+δ after >= 10 closes below = RECLAIM");
		Check(_Av01Rules.SetupStep(+1, 99.8, av, d, 10, ref n, ref rec) == EAv01SetupEvent.None && rec, "A2 after reclaim a close in (AVWAP-δ, AVWAP) keeps the setup");
		Check(_Av01Rules.SetupStep(+1, 99.4, av, d, 10, ref n, ref rec) == EAv01SetupEvent.Cancel && !rec && n == 1, "A2 close < AVWAP-δ cancels; that close is bar 1 of a fresh spell");
		Check(_Av01Rules.SetupStep(+1, double.NaN, av, d, 10, ref n, ref rec) == EAv01SetupEvent.None && _Av01Rules.SetupStep(+1, 99, double.NaN, d, 10, ref n, ref rec) == EAv01SetupEvent.None, "A2 NaN close / AVWAP is ignored");
		int m = 0; bool r2 = false;
		for (int i = 0; i < 3; i++) _Av01Rules.SetupStep(-1, 101, av, d, 3, ref m, ref r2);
		Check(_Av01Rules.SetupStep(-1, 99.4, av, d, 3, ref m, ref r2) == EAv01SetupEvent.Reclaim && r2, "A2 short mirror: closes above then a close < AVWAP-δ = loss");
		Check(_Av01Rules.SetupStep(-1, 100.6, av, d, 3, ref m, ref r2) == EAv01SetupEvent.Cancel, "A2 short mirror: close > AVWAP+δ cancels");
	}

	// ---- A3. Trend filter and δ60 (spec 05 §4 item 1, §3) ----
	static void TestFilterDelta()
	{
		Check(_Av01Rules.TrendFilter(+1, EAv01TrendFilter.Sma50, 101, 100, double.NaN) == EAv01Filter.Ok, "A3 long: prior close > SMA50 = Ok");
		Check(_Av01Rules.TrendFilter(+1, EAv01TrendFilter.Sma50, 100, 100, double.NaN) == EAv01Filter.Off, "A3 long: prior close = SMA50 is Off (strict)");
		Check(_Av01Rules.TrendFilter(-1, EAv01TrendFilter.Sma50, 99, 100, double.NaN) == EAv01Filter.Ok, "A3 short: prior close < SMA50 = Ok");
		Check(_Av01Rules.TrendFilter(+1, EAv01TrendFilter.Sma50, double.NaN, 100, 1) == EAv01Filter.Warmup, "A3 SMA warm-up");
		Check(_Av01Rules.TrendFilter(+1, EAv01TrendFilter.Tsmom, double.NaN, double.NaN, 0.05) == EAv01Filter.Ok && _Av01Rules.TrendFilter(-1, EAv01TrendFilter.Tsmom, 0, 0, 0.05) == EAv01Filter.Off, "A3 TSMOM sign gates the side");
		Check(_Av01Rules.TrendFilter(+1, EAv01TrendFilter.Tsmom, 1, 0, double.NaN) == EAv01Filter.Warmup, "A3 TSMOM warm-up");
		Check(Near(_Av01Rules.Delta60(0.25, 10), 1.0) && Near(_Av01Rules.Delta60(0.25, 3), 0.5) && Near(_Av01Rules.Delta60(0.25, double.NaN), 0.5), "A3 δ60 = max(2 ticks, 0.10 x ATR14(60m)); NaN ATR = 2 ticks");
	}

	// ---- A4. Trigger, stop, floor, T1 (spec 05 §4 items 4-5, §5) ----
	static void TestTriggerStopFloorT1()
	{
		Check(_Av01Rules.TriggerPivotMatches(+1, false, EAv01PivotLabel.HL, 101, 100), "A4 long: 15m HL above AVWAP triggers");
		Check(!_Av01Rules.TriggerPivotMatches(+1, false, EAv01PivotLabel.HL, 100, 100) && !_Av01Rules.TriggerPivotMatches(+1, false, EAv01PivotLabel.Other, 101, 100) && !_Av01Rules.TriggerPivotMatches(+1, true, EAv01PivotLabel.HL, 101, 100), "A4 long: HL at/below AVWAP, an LL or a high pivot do not");
		Check(_Av01Rules.TriggerPivotMatches(-1, true, EAv01PivotLabel.LH, 99, 100) && !_Av01Rules.TriggerPivotMatches(-1, true, EAv01PivotLabel.LH, 101, 100), "A4 short mirror: LH below AVWAP");
		Check(!_Av01Rules.TriggerPivotMatches(+1, false, EAv01PivotLabel.HL, 101, double.NaN), "A4 NaN AVWAP never triggers");
		Check(Near(_Av01Rules.TriggerPrice(+1, 105, 100, 0.25), 105.25) && Near(_Av01Rules.TriggerPrice(-1, 105, 100, 0.25), 99.75), "A4 buy-stop confirming high + 1 tick / sell-stop low - 1 tick");
		Check(Near(_Av01Rules.StructuralStop(+1, 101, 0.25), 100.75) && Near(_Av01Rules.StructuralStop(-1, 101, 0.25), 101.25), "A4 structural stop HL - 1 tick / LH + 1 tick");
		Check(Near(_Av01Rules.MinStopDistance(0.3, 40, 2), 12) && Near(_Av01Rules.MinStopDistance(0.3, 40, 15), 15) && Near(_Av01Rules.MinStopDistance(0.3, double.NaN, 2), 2) && Near(_Av01Rules.MinStopDistance(0.3, 40, 0), 12), "A4 min stop = max(0.3 x ATR20d, cost floor); no floor (no cost row) = swing floor only");
		Check(Near(_Av01Rules.Widen(+1, 105, 100, 12), 93) && Near(_Av01Rules.Widen(+1, 105, 90, 12), 90) && Near(_Av01Rules.Widen(-1, 100, 105, 12), 112) && Near(_Av01Rules.Widen(+1, 105, 100, 0), 100), "A4 widening only moves the stop farther; zero floor leaves it");
		Check(_Av01Rules.IsT1Passed(+1, 110, 110) && !_Av01Rules.IsT1Passed(+1, 109.75, 110) && _Av01Rules.IsT1Passed(-1, 90, 90) && !_Av01Rules.IsT1Passed(+1, 120, double.NaN), "A4 T1 passed at or beyond the swing extreme; NaN never");
		Check(Near(_Av01Rules.RewardToRisk(+1, 100, 95, 110), 2) && Near(_Av01Rules.RewardToRisk(-1, 100, 105, 90), 2) && double.IsNaN(_Av01Rules.RewardToRisk(+1, 100, 100, 110)), "A4 b = (T1 - entry) / risk, NaN on zero risk");
	}

	// ---- A5. EX-04 trail, trail close, invalidation, roll (spec 05 §5, §5a) ----
	static void TestTrailInvalidationRoll()
	{
		Check(Near(_Av01Rules.TrailLevel(+1, 100, 2, 0.25), 99.5) && Near(_Av01Rules.TrailLevel(-1, 100, 2, 0.25), 100.5), "A5 trail = impulse AVWAP -/+ offset ticks");
		Check(Near(_Av01Rules.GxTrailHostLevel(+1, 100, 2, 0.25), 99.75) && Near(_Av01Rules.GxTrailHostLevel(-1, 100, 2, 0.25), 100.25), "A5 GX host level is one tick inside (GX BarExtreme adds one more tick)");
		Check(_Av01Rules.TrailCloseExit(+1, 99.25, 100, 2, 0.25) && !_Av01Rules.TrailCloseExit(+1, 99.5, 100, 2, 0.25) && !_Av01Rules.TrailCloseExit(+1, 1, double.NaN, 2, 0.25), "A5 60m close below the trail level exits; at the level or NaN AVWAP does not");
		Check(_Av01Rules.TrailCloseExit(-1, 100.75, 100, 2, 0.25), "A5 short trail close mirror");
		Check(_Av01Rules.InvalidationClose(+1, 99.4, 100, 0.5) && !_Av01Rules.InvalidationClose(+1, 99.5, 100, 0.5) && _Av01Rules.InvalidationClose(-1, 100.6, 100, 0.5) && !_Av01Rules.InvalidationClose(+1, 0, double.NaN, 0.5), "A5 invalidation: 60m close beyond anchor AVWAP -/+ δ60 (strict)");
		Check(Near(_Av01Rules.TightenOneWay(+1, 95, 94), 95) && Near(_Av01Rules.TightenOneWay(+1, 95, 96), 96) && Near(_Av01Rules.TightenOneWay(-1, 105, 106), 105), "A5 stop only tightens");
		var rolls = new List<DateTime> { new DateTime(2025, 3, 14), new DateTime(2025, 6, 13) };
		Check(_Av01Rules.SessionsToRoll(new DateTime(2025, 3, 14), rolls) == 0, "A5 roll date itself = 0 sessions");
		Check(_Av01Rules.SessionsToRoll(new DateTime(2025, 3, 13), rolls) == 1, "A5 Thursday before a Friday roll = 1 session");
		Check(_Av01Rules.SessionsToRoll(new DateTime(2025, 3, 7), rolls) == 5, "A5 weekends skipped (Fri -> next Fri = 5)");
		Check(_Av01Rules.SessionsToRoll(new DateTime(2025, 3, 15), rolls) > 60 && _Av01Rules.SessionsToRoll(new DateTime(2026, 1, 1), rolls) == int.MaxValue && _Av01Rules.SessionsToRoll(DateTime.Today, null) == int.MaxValue, "A5 next roll after the date; none = MaxValue");
		Check(_Av01Rules.RollLead(1, 1) && _Av01Rules.RollLead(0, 1) && !_Av01Rules.RollLead(2, 1), "A5 roll lead blocks entries within RollFlattenSessions");
		Check(!_Av01Rules.RollFlattenDue(1, 1, 15 * 60 + 30, 1545) && _Av01Rules.RollFlattenDue(1, 1, 15 * 60 + 45, 1545) && _Av01Rules.RollFlattenDue(0, 1, 0, 1545) && !_Av01Rules.RollFlattenDue(2, 1, 16 * 60, 1545), "A5 roll flatten at 15:45 ET of the session before the roll (any time on/after the roll date)");
	}

	// ---- A6. Entry window, news window, anchor age, K-FL control (spec 05 §4, §10) ----
	static void TestWindowNewsAnchor()
	{
		Check(!_Av01Rules.InEntryWindow(9 * 60 + 44, 945, 1530) && _Av01Rules.InEntryWindow(9 * 60 + 45, 945, 1530) && _Av01Rules.InEntryWindow(15 * 60 + 30, 945, 1530) && !_Av01Rules.InEntryWindow(15 * 60 + 31, 945, 1530), "A6 09:45-15:30 ET window inclusive");
		Check(!_Av01Rules.InNewsExitWindow(10, 0, 15) && _Av01Rules.InNewsExitWindow(20, 10, 15) && !_Av01Rules.InNewsExitWindow(25, 10, 15) && !_Av01Rules.InNewsExitWindow(0, 10, 15) && !_Av01Rules.InNewsExitWindow(double.NaN, 10, 15), "A6 news window = (0, NewsExitMinutes + bar); off when 0");
		Check(!_Av01Rules.AnchorExpired(30, 30) && _Av01Rules.AnchorExpired(31, 30), "A6 anchor expires after 30 sessions");
		bool inRange = true; var seen = new HashSet<int>();
		for (long k = 0; k < 200; k++) { int o = _Av01Rules.FakeAnchorOffset(202501020000L * 1000 + k * 600000000L); seen.Add(o); if (o < 20 || o > 60) inRange = false; }
		Check(inRange && seen.Count > 20, "A6 K-FL fake-anchor offset is 20..60 bars and varies by anchor");
		Check(_Av01Rules.FakeAnchorOffset(123456789012L) == _Av01Rules.FakeAnchorOffset(123456789012L) && _Av01Rules.FakeAnchorOffset(-5) >= 20, "A6 fake-anchor offset is deterministic");
	}

	// ---- A7. Adds OnNewPullback (spec 05 §5b) ----
	static void TestAdds()
	{
		Check(_Av01Rules.AddPivotOk(+1, false, EAv01PivotLabel.HL, 105, 104) && !_Av01Rules.AddPivotOk(+1, false, EAv01PivotLabel.HL, 103, 104), "A7 add needs a new HL above the impulse AVWAP");
		Check(_Av01Rules.AddProfitGateOk(+1, 110, 100, 1, 10) && !_Av01Rules.AddProfitGateOk(+1, 109.75, 100, 1, 10) && _Av01Rules.AddProfitGateOk(-1, 90, 100, 1, 10) && !_Av01Rules.AddProfitGateOk(+1, 200, 100, 1, 0), "A7 profit gate: close >= avg entry + AddMinR x R; no R = no add");
		Check(Near(_Av01Rules.AddStopCandidate(+1, EAv01AddStopMode.KeepCurrent, 95, 104, 0.25), 95) && Near(_Av01Rules.AddStopCandidate(+1, EAv01AddStopMode.RaiseToAddLow, 95, 104, 0.25), 103.75) && Near(_Av01Rules.AddStopCandidate(+1, EAv01AddStopMode.RaiseToAddLow, 105, 104, 0.25), 105), "A7 add stop: keep, or raise to add HL - 1 tick, never loosen");
		// 1 lot at 100 + 1 lot at 110, stop 103.75: avg 105, risk 1.25 x 50 x 2 = 125 <= 1% of 25,000 = 250
		Check(_Av01Rules.AddOpenRiskOk(+1, 1, 100, 1, 110, 103.75, 50, 25000, 0.01), "A7 open risk after add within RiskPct x equity");
		Check(!_Av01Rules.AddOpenRiskOk(+1, 1, 100, 1, 110, 95, 50, 10000, 0.01), "A7 open risk above budget blocks the add (risk 1000 > 100)");
		Check(_Av01Rules.AddOpenRiskOk(+1, 1, 100, 1, 110, 95, 50, double.NaN, 0.01), "A7 unknown equity leaves the decision to the sizer / MM");
	}

	// ---- A8. Input validation (spec 05 §17 ranges; fractions 0-1) ----
	static List<string> V(double ak = 3, int bb = 10, int mh = 20, int rf = 1, int ma = 2, int ac = 1, double amr = 1, int news = 0, int es = 945, int ee = 1530, double risk = 0.01, double mst = 0.1, double orp = 0.01)
	{
		return _Av01Rules.Validate(ak, ak, bb, bb, 0.3, 0.3, mh, rf, 2, 2, ma, ac, amr, amr, news, es, ee, risk, mst, orp);
	}
	static void TestValidation()
	{
		Check(V().Count == 0, "A8 defaults validate");
		Check(V(ak: 0).Count == 2 && V(bb: 0).Count == 2, "A8 AnchorK > 0, BarsBelow/Above >= 1");
		Check(V(mh: 4).Count == 1 && V(mh: 31).Count == 1 && V(mh: 5).Count == 0, "A8 MaxHoldSessions 5..30");
		Check(V(rf: 0).Count == 1 && V(rf: 4).Count == 1, "A8 RollFlattenSessions 1..3");
		Check(V(ma: 5).Count == 1 && V(ac: 0).Count == 1 && V(ac: 6).Count == 1, "A8 MaxAdds 0..4, AddContracts 1..5");
		Check(V(amr: 0.4).Count == 2 && V(amr: 3.1).Count == 2, "A8 AddMinR 0.5..3");
		Check(V(news: 121).Count == 1, "A8 NewsExitMinutes <= 120");
		Check(V(es: 960).Count == 1 && V(es: 1530, ee: 945).Count == 1 && V(es: 1530, ee: 1530).Count == 1, "A8 invalid clock and start < end");
		Check(V(risk: 0).Count == 1 && V(risk: 1.5).Count == 1 && V(risk: 1).Count == 0 && V(risk: double.NaN).Count == 1, "A8 RiskPct in (0, 1] (fraction, owner rule)");
		Check(V(mst: 10).Count == 1 && V(orp: 0.2).Count == 1, "A8 MaxSingleTradeNetProfitPct (0,1], OutlierRemovalPct (0,0.1]");
	}

	static void TestSourceWiring()
	{
		string raw = Src(), code = Code();
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "A9 IOG disabled");
		Check(code.Contains("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));"), "A9 #159 shared sizer inputs passed first in StartCalc");
		Check(code.IndexOf("sizerNeeds(", StringComparison.Ordinal) < code.IndexOf("base.StartCalc();", StringComparison.Ordinal), "A9 sizerNeeds before base.StartCalc");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"), "A9 ThreeCap default, RiskPct shared default");
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && code.Contains("m_floorResolved = false;") && !code.Contains("requireCostFloor("), "A9 optionalCostFloor(1) resolved once per run behind m_floorResolved (reset in resetRun)");
		int sc = code.IndexOf("protected override void StartCalc()", StringComparison.Ordinal);
		string startCalc = code.Substring(sc, code.IndexOf("private void resetRun()", StringComparison.Ordinal) - sc);
		Check(startCalc.IndexOf("base.StartCalc();", StringComparison.Ordinal) < startCalc.IndexOf("ensureFloor();", StringComparison.Ordinal), "A9 cost floor resolved eagerly at startup");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "A9 PortfolioFamily = AV");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "A9 Table rolls");
		Check(code.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && code.Contains("GxConfig.MaxHoldDays = MaxHoldSessions;") && !code.Contains("ESessionExit.FlatBy"), "A9 swing hold: GX HoldOvernight, MaxHoldDays = MaxHoldSessions (trading sessions)");
		Check(raw.Contains("// Exit orders: embedded GX exitPlan and exitBar. Hold up to 20 sessions"), "A9 header declares the multi-day hold (SandboxCompile HoldChecks)");
		Check(code.Contains("MaxHoldSessions = 20;") && code.Contains("EntryStartHHMM = 945;") && code.Contains("EntryEndHHMM = 1530;") && code.Contains("RollFlattenSessions = 1;"), "A9 defaults: hold 20, window 09:45-15:30, roll lead 1");
		Check(code.Contains("TargetMode = ETargetMode.SwingHigh;") && code.Contains("AddMode = EAddMode.None;") && code.Contains("Side = ESide.Both;") && code.Contains("TrendFilter = ETrendFilter.Sma50;") && code.Contains("SignalTf = ESignalTf.H60;"), "A9 primary defaults SwingHigh / None / Both / Sma50 / H60");
		Check(code.Contains("AcceptancePolicy = EAcceptancePolicy.BigWinnerTrend;") && raw.Contains("big-winner-trend"), "A9 acceptance policy big-winner-trend");
		Check(code.Contains("pivotMode = EPivotMode.AtrZigZag") && code.Contains("role = \"hl\"") && code.Contains("role = \"lh\"") && code.Contains("FractalStrength15m = 3") && code.Contains("PriceActionConfig.dataStream = 2;"), "A9 60m zigzag anchor plus 15m fractal HL/LH (strength 3)");
		Check(code.Contains("ETargetMode.ScaleOutThenRunner") && code.Contains("GxConfig.T1ScalePct = 0.5;") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;"), "A9 half at the swing high, runner, no break-even");
		Check(code.Contains("GxTrailLow = hostLvl") && code.Contains("GxTrailHigh = hostLvl") && code.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme"), "A9 EX-04 impulse-AVWAP trail through GxTrailLow / GxTrailHigh");
		Check(code.Contains("m_hostExit = \"INVALIDATION\"") && code.Contains("m_hostExit = \"TRAIL-CLOSE\"") && code.Contains("m_hostExit = \"ROLL\""), "A9 invalidation, trail close and roll flatten through GxInvalidate with host reasons");
		Check(code.Contains("reason == \"TIME\" ? \"MAXHOLD\""), "A9 GX TIME close journals as MAXHOLD");
		Check(code.Contains("AV01 Info: T1-SKIPPED") && code.Contains("if (m_plannedT1Skipped && traceOn(ETraceLevel.Info))"), "A9 host T1-SKIPPED only for the planned skip (GX Open logs the fill-gap skip itself)");
		Check(code.Contains("\"AV01LE\"") && code.Contains("\"AV01SE\"") && code.Contains("\"AV01LA1\"") && code.Contains("\"AV01SA2\"") && code.Contains("GxOrderPrefix"), "A9 order names AV01LE/SE and add legs");
		Check(Regex.Matches(code, @"if \(hostGate\((true|false)\)\) m_\w+\.Send\(").Count == Regex.Matches(code, @"m_\w+\.Send\(").Count, "A9 every entry/add Send sits behind hostGate");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "A9 no arbitrary position-size cap");
		Check(!code.Contains("Enum.Parse") && !code.Contains("GetField(") && !code.Contains("System.Reflection"), "A9 no enum/member lookup by string");
		Check(!Regex.IsMatch(code.Replace("(hhmm / 100)", "").Replace("hhmm % 100", ""), @"/\s*100(\.0)?\b"), "A9 no /100 on percentage inputs (HHMM clock split excluded)");
		Check(!code.Contains("[Obsolete"), "A9 no Obsolete members");
		Check(!Regex.IsMatch(code, @"\bESandbox(Gate|Exit|Side)\b") && !code.Contains("EEntryGate Gate") && !code.Contains("EGxPreset ExitMode") && !code.Contains("sandboxBook"), "A9 old Gate / ExitMode inputs and sandboxBook removed");
		Check(code.Contains("trace(ETraceLevel.Info, ID + \" Info: SKIP \" + reason"), "A9 skipped entries logged at Info with the reason");
		foreach (string rsn in new[] { "no-anchor", "side-off", "filter-warmup", "reclaim-cancel", "event-blackout", "roll-window", "roll-lead", "risk-budget", "after-cutoff", "news-window", "invalid-stop", "add-profit", "add-risk" })
			Check(code.Contains("skip(\"" + rsn + "\""), "A9 skip reason " + rsn + " logged");
		Check(code.Contains("riskBudget$(") && code.Contains("riskPerContract$("), "A9 size-0 skip names risk$ and the budget");
		Check(code.Contains("ID + \" ANCHOR ") && code.Contains("ID + \" RECLAIM ") && code.Contains("ID + \" CANCEL ") && code.Contains("ID + \" HOLD ") && code.Contains("ID + \" ROLL-EXIT ") && code.Contains("ID + \" EXIT "), "A9 §9 ANCHOR / RECLAIM / CANCEL / HOLD / ROLL-EXIT / EXIT journal lines");
		Check(code.Contains("logSignal(\"AV01\""), "A9 logSignal AV01 on triggers");
		Check(code.Contains("ctx[\"fakeAnchorAvwap\"]") && code.Contains("ctx[\"smaCtrl\"]") && code.Contains("ctx[\"delta60\"]"), "A9 signal ctx carries K-FL fake anchor, SMA control and δ60");
		Check(code.Contains("EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10;"), "A9 tier-1 blackout -2/+10");
		Check(code.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;") && code.Contains("GxMinutesToNews = minutesToNews();"), "A9 NewsExitMinutes wired to GX");
		Check(code.Contains("portfolioArmAdd("), "A9 adds armed with portfolioArmAdd");
		Check(code.Contains("m_tradeAnchor.AnchorDone = true;"), "A9 FLAT-BY-MM blocks re-entry on that anchor");
		Check(code.Contains("a.ResetSetup();") , "A9 one trade per reclaim: setup reset at fill");
		Check(raw.Contains("Data1 15m") && raw.Contains("Data2 60m"), "A9 header names the Data1 15m / Data2 60m layout");
	}

	// ---- A10. Header §17 completeness and short-side notice ----
	static void TestHeader17()
	{
		string raw = Src();
		int unconf = Regex.Matches(raw, @"SHORT SIDE UNCONFIRMED — testing must confirm short-side trades \(Prog §7\.9 item 11\)").Count;
		Check(unconf >= 4, "A10 SHORT SIDE UNCONFIRMED notice in header and short branches (" + unconf + ")");
		var inputs = Regex.Matches(raw, @"\[Input\]\s*public\s+\S+\s+(\w+)\s*\{");
		Check(inputs.Count == 34, "A10 AV-01 declares 34 [Input] properties (found " + inputs.Count + ")");
		int a = raw.IndexOf("// ## 17. Parameters", StringComparison.Ordinal);
		int b = raw.IndexOf("// ## 18. Acceptance policy", StringComparison.Ordinal);
		string sec17 = raw.Substring(a, b - a);
		var documented = new HashSet<string>();
		foreach (Match m in Regex.Matches(sec17, @"// Input: ([^\n]*)"))
			foreach (string n in m.Groups[1].Value.Split('/')) documented.Add(n.Trim());
		int missing = 0;
		foreach (Match m in inputs) if (!documented.Contains(m.Groups[1].Value)) { missing++; Console.WriteLine("  missing §17 doc for input: " + m.Groups[1].Value); }
		Check(missing == 0, "A10 every [Input] has its own §17 block");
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
		Check(badBlocks == 0 && blocks == 29, "A10 every §17 block has all 7 fields (" + blocks + " blocks; Long/Short pairs share one block)");
	}

	// ---- A11. TimeSpan format regression and onAddFill segment R (VW-01 #237 lessons) ----
	static void TestTimeSpanFormatsAndAddSegment()
	{
		TimeSpan et = new TimeSpan(10, 35, 0);
		string ok = null;
		try { ok = et.ToString(@"hh\:mm", CultureInfo.InvariantCulture); } catch (FormatException) { }
		Check(ok == "10:35", "A11 TimeSpan.ToString(@\"hh\\:mm\") formats 10:35");
		bool threw = false;
		try { et.ToString("hh:mm", CultureInfo.InvariantCulture); } catch (FormatException) { threw = true; }
		Check(threw, "A11 unescaped TimeSpan.ToString(\"hh:mm\") throws FormatException");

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
		Check(scanned >= 5, "A11 scanned ToString format literals in AV-01 (" + scanned + ")");
		Check(badHits.Count == 0, "A11 no TimeSpan format with an unescaped ':' in AV-01" + (badHits.Count == 0 ? "" : ": " + string.Join(" | ", badHits.ToArray())));
		Check(ScannerFlags(".ToString(@\"hh:mm\", CultureInfo.InvariantCulture)"), "A11 scanner self-test flags unescaped @\"hh:mm\"");
		Check(!ScannerFlags(".ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && !ScannerFlags(".ToString(\"yyyy-MM-dd HH:mm\", CultureInfo.InvariantCulture)"), "A11 scanner passes escaped TimeSpan and DateTime formats");

		int a = raw.IndexOf("private void onAddFill(", StringComparison.Ordinal);
		int b = raw.IndexOf("private void manageAdds(", StringComparison.Ordinal);
		string body = a >= 0 && b > a ? raw.Substring(a, b - a) : "";
		int close = body.IndexOf("if (p.SegmentOneR > 0) p.ClosedSegmentR += segOpen / p.SegmentOneR;", StringComparison.Ordinal);
		int zero = body.IndexOf("p.SegmentRealized = 0;", StringComparison.Ordinal);
		int lots = body.IndexOf("p.Lots.Add(", StringComparison.Ordinal);
		int reseg = body.IndexOf("p.SegmentOneR = segR * bpv * p.SegmentQty;", StringComparison.Ordinal);
		Check(close >= 0 && zero > close && lots > zero && reseg > lots, "A11 onAddFill closes old-segment R before adding lots and resetting SegmentOneR");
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

	// ---- D2. Behavioural differences vs the pre-rebuild sandbox AV-01 (origin/main) ----
	static void TestD2()
	{
		string code = Code();
		Check(code.Contains("[Input] public ESide Side { get; set; }") && code.Contains("m_seStp = OrderCreator.Stop("), "D2 #1 full-spec adds the short side (old port long only)");
		Check(code.Contains("TriggerMinutes = 15") && code.Contains("AnchorMinutes = 60"), "D2 #2 Data1 15m / Data2 60m (old port Data1 1m)");
		Check(code.Contains("pivotMode = EPivotMode.AtrZigZag") && !code.Contains("AvwapManager"), "D2 #3 anchor = 60m AtrZigZag swing high with a strategy AVWAP (old port M-AVWAP Latest(SwingHigh))");
		int n = 0; bool r = false;
		for (int i = 0; i < 10; i++) _Av01Rules.SetupStep(+1, 99, 100, 0.5, 10, ref n, ref r);
		Check(_Av01Rules.SetupStep(+1, 100.25, 100, 0.5, 10, ref n, ref r) == EAv01SetupEvent.DeadBand, "D2 #4 reclaim needs a close > AVWAP + δ60 (old port close >= AVWAP)");
		Check(code.Contains("_Av01Rules.TriggerPivotMatches("), "D2 #5 trigger is a confirmed 15m fractal HL above AVWAP (old port 15-bar 1m HL proxy)");
		Check(!code.Contains("ETargetMode.SingleTarget") && code.Contains("ETrailMode.BarExtreme"), "D2 #6 half at the swing high + impulse-AVWAP runner trail (old port SingleTarget full exit, no trail)");
		Check(code.Contains("_Av01Rules.InvalidationClose("), "D2 #7 pre-T1 invalidation close (old port none)");
		Check(code.Contains("MaxHoldSessions = 20;"), "D2 #8 max hold 20 sessions (old port 10)");
		Check(code.Contains("_Av01Rules.InEntryWindow("), "D2 #9 09:45-15:30 ET RTH entry window (old port only the flat-by cutoff)");
		Check(code.Contains("_Av01Rules.RollFlattenDue("), "D2 #10 roll-lead flatten and entry block (old port none)");
		Check(code.Contains("_Av01Rules.TrendFilter("), "D2 #11 daily SMA50 / TSMOM trend filter (old port none)");
		Check(code.Contains("optionalCostFloor(1)"), "D2 #12 cost floor via optionalCostFloor(1) (old port profile floor)");
	}
}
