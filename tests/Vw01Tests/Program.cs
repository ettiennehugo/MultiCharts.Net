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

	static int Main()
	{
		Ticks();   // GX spec rev 1.3 §4.14.4 tick rounding (TickTests.cs)
		TestRthVwapAccumulator();
		TestClassifier();
		TestTouchEpisodesAndLvn();
		TestTriggerStopFloorAndT1();
		TestAcceptAcross();
		TestEx04TrailAndGxIntegration();
		TestNewsExitAndPrecedence();
		TestAdds();
		TestValidation();
		TestSourceHeaderAndD2();
		TestTimeSpanFormatsAndAddSegment();
		Console.WriteLine("Vw01Tests: " + s_pass + " passed, " + s_fail + " failed");
		return s_fail == 0 ? 0 : 1;
	}

	// ---- A1. RTH VWAP / sigma accumulator & control series (spec 03 §2, §10, §12) ----
	static void TestRthVwapAccumulator()
	{
		var acc = new Vw01RthVwapAccumulator();
		acc.Reset(new DateTime(2024, 5, 15));
		Check(acc.Count == 0 && double.IsNaN(acc.Vwap) && double.IsNaN(acc.Sigma) && double.IsNaN(acc.Slope30m()), "A1 empty accumulator returns NaN");

		// Hand-computed 3-bar session:
		// Bar 1: H=102, L=99, C=99 -> tp = 100, V = 10
		// Bar 2: H=105, L=102, C=105 -> tp = 104, V = 30
		// Bar 3: H=108, L=105, C=105 -> tp = 106, V = 10
		// sumV = 50, sumPV = 1000 + 3120 + 1060 = 5180, vwap = 103.6
		// sumP2V = 100000 + 324480 + 112360 = 536840
		// var = 536840/50 - 103.6^2 = 10736.8 - 10732.96 = 3.84 -> sigma = sqrt(3.84)
		acc.Update(102, 99, 99, 10);
		Check(Near(acc.Vwap, 100.0) && Near(acc.Sigma, 0.0), "A1 bar 1 vwap=100, sigma=0");
		acc.Update(105, 102, 105, 30);
		acc.Update(108, 105, 105, 10);
		Check(Near(acc.Vwap, 103.6) && Near(acc.Sigma, Math.Sqrt(3.84)), "A1 3-bar hand-computed VWAP=103.6 and sigma=sqrt(3.84)");
		Check(Near(acc.MedianVolume(), 10.0), "A1 odd median volume (10,10,30) = 10");

		// Even median volume with 4th bar vol=20 -> sorted (10,10,20,30) -> median = 15
		acc.Update(110, 107, 107, 20);
		Check(Near(acc.MedianVolume(), 15.0), "A1 even median volume (10,10,20,30) = 15");
		Check(double.IsNaN(acc.Slope30m()), "A1 slope30m NaN with < 7 bars");

		// Add bars 5, 6, 7 so Slope30m() = (vwap[6] - vwap[0]) / 6
		acc.Update(112, 109, 109, 25);
		acc.Update(114, 111, 111, 25);
		acc.Update(116, 113, 113, 25);
		double expectedSlope = (acc.Vwap - 100.0) / 6.0;
		Check(Near(acc.Slope30m(), expectedSlope), "A1 slope30m exact (vwap_t - vwap_{t-6})/6 at bar 7");

		// Control series: P2 volume-shuffled VWAP is deterministic for same date/bars; SMA control matches mean of last N tp
		double p2a = acc.ShuffledVwap();
		double p2b = acc.ShuffledVwap();
		Check(!double.IsNaN(p2a) && p2a == p2b, "A1 P2 shuffled VWAP is deterministic");
		double sma3 = acc.SmaControl(3); // last 3 tps: 110, 112, 114 -> mean 112
		Check(Near(sma3, 112.0), "A1 SMA control(3) exact mean of last 3 typical prices");

		// Reset clears state
		acc.Reset(new DateTime(2024, 5, 16));
		acc.Update(100, 100, 100, 0);
		Check(acc.Count == 1 && double.IsNaN(acc.Vwap), "A1 reset clears state and 0-volume bar leaves VWAP NaN");
	}

	// ---- A2. Trend-day classifier edge cases (spec 03 §4 item 1, §5a) ----
	static void TestClassifier()
	{
		// Trend-up passes with closesBelow == 1 (exact boundary), slope > 0.15*atr5, pocMig >= 0.5*atr5
		double atr5 = 4.0;
		int up1 = _Vw01Rules.ClassifyDay(1, 10, 0.61, 5002.0, 5000.0, atr5, 1, 0.15, 0.5, 1, 0.15, 0.5);
		Check(up1 == +1, "A2 trend-up classifies at exact boundaries (closesBelow=1, pocMig=0.5*atr5, slope>0.15*atr5)");
		// closesBelow == 2 fails
		int upFailCloses = _Vw01Rules.ClassifyDay(2, 10, 0.80, 5003.0, 5000.0, atr5, 1, 0.15, 0.5, 1, 0.15, 0.5);
		Check(upFailCloses == 0, "A2 trend-up rejected when closesBelow=2 > maxCloses(1)");
		// slope == 0.15*atr5 (not strictly >) fails
		int upFailSlope = _Vw01Rules.ClassifyDay(0, 10, 0.60, 5003.0, 5000.0, atr5, 1, 0.15, 0.5, 1, 0.15, 0.5);
		Check(upFailSlope == 0, "A2 trend-up rejected when slope == 0.15*atr5 (requires strictly >)");
		// pocMig < 0.5*atr5 fails
		int upFailPoc = _Vw01Rules.ClassifyDay(0, 10, 0.80, 5001.9, 5000.0, atr5, 1, 0.15, 0.5, 1, 0.15, 0.5);
		Check(upFailPoc == 0, "A2 trend-up rejected when POC migration < 0.5*atr5");

		// Trend-down (short mirror) passes with closesAbove == 1, slope < -0.15*atr5, pocMig <= -0.5*atr5
		int dn1 = _Vw01Rules.ClassifyDay(10, 1, -0.61, 4998.0, 5000.0, atr5, 1, 0.15, 0.5, 1, 0.15, 0.5);
		Check(dn1 == -1, "A2 trend-down classifies at exact mirror boundaries");
		int dnFailCloses = _Vw01Rules.ClassifyDay(10, 2, -0.80, 4997.0, 5000.0, atr5, 1, 0.15, 0.5, 1, 0.15, 0.5);
		Check(dnFailCloses == 0, "A2 trend-down rejected when closesAbove=2 > maxCloses(1)");

		// Asymmetric Long/Short pairs
		int dnAsym = _Vw01Rules.ClassifyDay(10, 2, -0.80, 4997.0, 5000.0, atr5, 1, 0.15, 0.5, 2, 0.15, 0.5);
		Check(dnAsym == -1, "A2 asymmetric MaxClosesThroughVwapShort=2 allows down classification");

		// Missing / invalid inputs
		Check(_Vw01Rules.ClassifyDay(0, 0, 1.0, 5005, double.NaN, atr5, 1, 0.15, 0.5, 1, 0.15, 0.5) == 0, "A2 NaN ibPoc returns 0");
		Check(_Vw01Rules.ClassifyDay(0, 0, 1.0, 5005, 5000, 0.0, 1, 0.15, 0.5, 1, 0.15, 0.5) == 0, "A2 zero atr5 returns 0");
	}

	// ---- A3. Touch episodes, TouchMode, separation, failure, LVN skip (spec 03 §4 item 2, §5a) ----
	static void TestTouchEpisodesAndLvn()
	{
		// Long: vwap=5000, sigma=4, touchBand=0.25 -> zone is low <= 5001.0; separation is low > 5001.0; fail is close < 4996.0
		Check(_Vw01Rules.InTouchZone(+1, 5003, 5001.0, 5000, 4, 0.25), "A3 long touch zone inclusive at vwap + 0.25*sigma");
		Check(!_Vw01Rules.InTouchZone(+1, 5003, 5001.25, 5000, 4, 0.25), "A3 long above touch zone does not trigger");
		Check(_Vw01Rules.SeparatedFromZone(+1, 5003, 5001.25, 5000, 4, 0.25), "A3 long separation bar above vwap + 0.25*sigma");
		Check(_Vw01Rules.EpisodeFailed(+1, 4995.75, 5000, 4, 1.0), "A3 long episode fails on close < vwap - 1*sigma");
		Check(!_Vw01Rules.EpisodeFailed(+1, 4996.0, 5000, 4, 1.0), "A3 long episode does not fail at exact vwap - 1*sigma");

		// Short: vwap=5000, sigma=4, touchBand=0.25 -> zone is high >= 4999.0; separation is high < 4999.0; fail is close > 5004.0
		Check(_Vw01Rules.InTouchZone(-1, 4999.0, 4997, 5000, 4, 0.25), "A3 short touch zone inclusive at vwap - 0.25*sigma");
		Check(_Vw01Rules.SeparatedFromZone(-1, 4998.75, 4996, 5000, 4, 0.25), "A3 short separation bar below vwap - 0.25*sigma");
		Check(_Vw01Rules.EpisodeFailed(-1, 5004.25, 5000, 4, 1.0), "A3 short episode fails on close > vwap + 1*sigma");

		// TouchMode rules
		Check(_Vw01Rules.EpisodeAllowed(EVw01TouchMode.FirstOrSecond, 1) && _Vw01Rules.EpisodeAllowed(EVw01TouchMode.FirstOrSecond, 2) && !_Vw01Rules.EpisodeAllowed(EVw01TouchMode.FirstOrSecond, 3), "A3 FirstOrSecond allows episodes 1 and 2 only");
		Check(_Vw01Rules.EpisodeAllowed(EVw01TouchMode.FirstOnly, 1) && !_Vw01Rules.EpisodeAllowed(EVw01TouchMode.FirstOnly, 2) && _Vw01Rules.EpisodesExhausted(EVw01TouchMode.FirstOnly, 1), "A3 FirstOnly allows episode 1 only");
		Check(!_Vw01Rules.EpisodeAllowed(EVw01TouchMode.SecondOnly, 1) && _Vw01Rules.EpisodeAllowed(EVw01TouchMode.SecondOnly, 2) && !_Vw01Rules.EpisodesExhausted(EVw01TouchMode.SecondOnly, 1) && _Vw01Rules.EpisodesExhausted(EVw01TouchMode.SecondOnly, 2), "A3 SecondOnly skips episode 1 and trades episode 2");

		// LVN skip
		var lows = new List<double> { 4998.0, 5010.0 };
		var highs = new List<double> { 5002.0, 5012.0 };
		Check(_Vw01Rules.VwapInLvn(5000.0, lows, highs), "A3 VWAP inside LVN [4998, 5002] triggers lvn-touch");
		Check(_Vw01Rules.VwapInLvn(4998.0, lows, highs) && _Vw01Rules.VwapInLvn(5002.0, lows, highs), "A3 LVN boundaries are inclusive");
		Check(!_Vw01Rules.VwapInLvn(5005.0, lows, highs), "A3 VWAP outside LVNs passes");

		// Pivot trigger matching
		Check(_Vw01Rules.TriggerPivotMatches(+1, true, EVw01PivotLabel.HL) && !_Vw01Rules.TriggerPivotMatches(+1, true, EVw01PivotLabel.Other), "A3 long requires pivot low with HL");
		Check(_Vw01Rules.TriggerPivotMatches(-1, false, EVw01PivotLabel.LH) && !_Vw01Rules.TriggerPivotMatches(-1, false, EVw01PivotLabel.HL), "A3 short requires pivot high with LH");
	}

	// ---- A4. Trigger, structural stop, cost floor (with & without cost row), T1-SKIPPED ----
	static void TestTriggerStopFloorAndT1()
	{
		double tick = 0.25;
		Check(Near(_Vw01Rules.TriggerPrice(+1, 5005.0, 5001.0, tick), 5005.25), "A4 long trigger = confirming high + 1 tick");
		Check(Near(_Vw01Rules.TriggerPrice(-1, 5005.0, 5001.0, tick), 5000.75), "A4 short trigger = confirming low - 1 tick");

		// Farther of (VWAP - 1*sigma) and (HL - 1 tick)
		Check(Near(_Vw01Rules.StructuralStop(+1, 5000.0, 3.0, 1.0, 4999.0, tick), 4997.0), "A4 long stop picks VWAP-1sigma when farther");
		Check(Near(_Vw01Rules.StructuralStop(+1, 5000.0, 1.0, 1.0, 4997.0, tick), 4996.75), "A4 long stop picks HL-1tick when farther");
		Check(Near(_Vw01Rules.StructuralStop(-1, 5000.0, 3.0, 1.0, 5001.0, tick), 5003.0), "A4 short stop picks VWAP+1sigma when farther");
		Check(Near(_Vw01Rules.StructuralStop(-1, 5000.0, 1.0, 1.0, 5003.0, tick), 5003.25), "A4 short stop picks LH+1tick when farther");

		// Cost floor widening: ES 14 ticks = 3.50 pts
		Check(Near(_Vw01Rules.Widen(+1, 5005.0, 5003.0, 14 * tick), 5001.5), "A4 long stop widened to 14-tick ES cost floor");
		Check(Near(_Vw01Rules.Widen(+1, 5005.0, 4999.0, 14 * tick), 4999.0), "A4 long stop already wider than floor unchanged");
		Check(Near(_Vw01Rules.Widen(-1, 5000.0, 5002.0, 14 * tick), 5003.5), "A4 short stop widened upward to 14-tick ES cost floor");
		// Ettienne 2026-12-20 no-cost-row rule: floorTicks = 0 leaves structural stop unchanged
		Check(Near(_Vw01Rules.Widen(+1, 5005.0, 5004.0, 0), 5004.0) && Near(_Vw01Rules.Widen(-1, 5000.0, 5001.0, 0), 5001.0), "A4 floor 0 (no cost row) leaves structural stop unchanged on both sides");

		// T1-SKIPPED & Reward-to-Risk b
		Check(_Vw01Rules.IsT1Passed(+1, 5010.0, 5010.0) && _Vw01Rules.IsT1Passed(+1, 5011.0, 5010.0) && !_Vw01Rules.IsT1Passed(+1, 5009.75, 5010.0), "A4 long IsT1Passed at or above T1");
		Check(_Vw01Rules.IsT1Passed(-1, 4990.0, 4990.0) && _Vw01Rules.IsT1Passed(-1, 4989.0, 4990.0) && !_Vw01Rules.IsT1Passed(-1, 4990.25, 4990.0), "A4 short IsT1Passed at or below T1");
		Check(Near(_Vw01Rules.RewardToRisk(+1, 5005.0, 5000.0, 5015.0), 2.0), "A4 long reward-to-risk b = 2.0");
		Check(Near(_Vw01Rules.RewardToRisk(-1, 5000.0, 5005.0, 4990.0), 2.0), "A4 short reward-to-risk b = 2.0");
	}

	// ---- A5. Accept-across invalidation & declassification (spec 03 §5, §5a) ----
	static void TestAcceptAcross()
	{
		int c = 0;
		c = _Vw01Rules.AcceptAcrossStep(c, +1, 4999.0, 5000.0, 1200, 1000);
		Check(c == 1, "A5 long close < VWAP with vol >= median -> count 1");
		c = _Vw01Rules.AcceptAcrossStep(c, +1, 4998.0, 5000.0, 900, 1000);
		Check(c == 0, "A5 low-volume close below VWAP resets count to 0");
		c = _Vw01Rules.AcceptAcrossStep(c, +1, 4999.0, 5000.0, 1000, 1000);
		c = _Vw01Rules.AcceptAcrossStep(c, +1, 4998.5, 5000.0, 1500, 1000);
		Check(c == 2, "A5 two consecutive >= median-vol closes below VWAP -> count 2 (declassify & invalidate)");

		int cs = 0;
		cs = _Vw01Rules.AcceptAcrossStep(cs, -1, 5001.0, 5000.0, 1000, 1000);
		cs = _Vw01Rules.AcceptAcrossStep(cs, -1, 5002.0, 5000.0, 1100, 1000);
		Check(cs == 2, "A5 short two consecutive >= median-vol closes above VWAP -> count 2");
	}

	// ---- A6. EX-04 VWAP trail monotonicity & GX integration (spec 03 §5, §5a, Prog §7.2a) ----
	static void TestEx04TrailAndGxIntegration()
	{
		double tick = 0.25;
		// Long GX host level: TrailLow = vwap - (offset - 1)*tick so GX TrailCandidate = TrailLow - tick = vwap - offset*tick
		double hostL = _Vw01Rules.GxVwapTrailHostLevel(+1, 5010.0, 2, tick);
		Check(Near(hostL - tick, 5009.5), "A6 long GxVwapTrailHostLevel gives VWAP - 2 ticks after GX BarExtreme -1 tick");
		double hostS = _Vw01Rules.GxVwapTrailHostLevel(-1, 4990.0, 2, tick);
		Check(Near(hostS + tick, 4990.5), "A6 short GxVwapTrailHostLevel gives VWAP + 2 ticks after GX BarExtreme +1 tick");
		Check(_Vw01Rules.VwapLossClose(+1, 5009.25, 5010.0, 2, tick) && !_Vw01Rules.VwapLossClose(+1, 5009.5, 5010.0, 2, tick), "A6 long VWAP-loss close strictly < VWAP - 2 ticks");
		Check(_Vw01Rules.VwapLossClose(-1, 4990.75, 4990.0, 2, tick) && !_Vw01Rules.VwapLossClose(-1, 4990.5, 4990.0, 2, tick), "A6 short VWAP-loss close strictly > VWAP + 2 ticks");

		// End-to-end GX SessionHigh long (q=2): 50% at T1, runner trails one-way on VWAP - 2 ticks
		var cfg = new ExitConfig
		{
			Id = "VW01", Embedded = true, InitialStop = EInitialStop.EntryProvided,
			TargetMode = ETargetMode.ScaleOutThenRunner, T1Mode = ET1Mode.Trigger, T1Unit = ETriggerUnit.Points, T1Value = 10.0, T1ScalePct = 0.5,
			FinalTargetUnit = ETriggerUnit.Points, FinalTargetValue = 0, SingleLotMode = ESingleLotMode.ExitAtT1,
			BreakEven = EBreakEven.Off, TrailMode = ETrailMode.BarExtreme, TrailStart = ETrailStart.AfterT1,
			SessionExit = ESessionExit.FlatBy, FlatByHHMM = 1555
		};
		var mkt = new ExitMarket { Tick = tick, Bpv = 50, FloorTicks = 14, BarKind = EGxBarKind.Minute, BarMinutes = 5 };
		var gx = new ExitSession { Config = cfg };
		gx.Start(mkt);
		var p = new ExitPosition();
		gx.Open(p, true, 5000.0, 4996.0, 5000.0, 4996.0, 2, tick, 50, 100000, "VW01LE", new DateTime(2024, 5, 15, 11, 0, 0), 1);
		Check(p.T1Qty == 1 && Near(p.T1Level, 5010.0) && !p.T1Skipped && !p.TrailOn, "A6 GX SessionHigh q=2 arms T1Qty=1 at 5010, trail off before T1");

		// Bar hits T1 -> 1 lot scaled out, runner trail activates at VWAP=5004 -> stop moves to 5003.5
		var b1 = new ExitBar { High = 5011.0, Low = 5003.0, Close = 5008.0, Tick = tick, Bpv = 50, BarMinutes = 5, TimeEt = new DateTime(2024, 5, 15, 11, 5, 0), TrailLow = _Vw01Rules.GxVwapTrailHostLevel(+1, 5004.0, 2, tick), TrailHigh = double.PositiveInfinity };
		var d1 = gx.Manage(p, b1);
		Check(d1.Reason == null && p.T1Filled && p.OpenQty == 1 && p.TrailOn && Near(p.Stop, 5003.5), "A6 GX T1 fills 1 lot, runner trail moves stop to VWAP-2t=5003.5");

		// Next bar VWAP drops to 5002 -> one-way monotonicity keeps stop at 5003.5!
		var b2 = new ExitBar { High = 5009.0, Low = 5005.0, Close = 5007.0, Tick = tick, Bpv = 50, BarMinutes = 5, TimeEt = new DateTime(2024, 5, 15, 11, 10, 0), TrailLow = _Vw01Rules.GxVwapTrailHostLevel(+1, 5002.0, 2, tick), TrailHigh = double.PositiveInfinity };
		gx.Manage(p, b2);
		Check(Near(p.Stop, 5003.5), "A6 EX-04 trail stop is strictly one-way (does not widen when VWAP drops)");

		// Next bar VWAP rises to 5006 -> stop tightens to 5005.5
		var b3 = new ExitBar { High = 5012.0, Low = 5007.0, Close = 5010.0, Tick = tick, Bpv = 50, BarMinutes = 5, TimeEt = new DateTime(2024, 5, 15, 11, 15, 0), TrailLow = _Vw01Rules.GxVwapTrailHostLevel(+1, 5006.0, 2, tick), TrailHigh = double.PositiveInfinity };
		gx.Manage(p, b3);
		Check(Near(p.Stop, 5005.5), "A6 EX-04 trail stop tightens upward to 5005.5 when VWAP rises");

		// T1-SKIPPED when fill slippage puts fill >= T1 (Prog §7.2a)
		var pSkip = new ExitPosition();
		gx.Log.Clear();
		gx.Open(pSkip, true, 5000.0, 4996.0, 5010.5, 5006.5, 2, tick, 50, 100000, "VW01LE", new DateTime(2024, 5, 15, 11, 0, 0), 2);
		Check(pSkip.T1Skipped && pSkip.TrailOn && pSkip.T1Qty == 0 && gx.Log.Exists(l => l.Contains("VW01 Info: T1-SKIPPED")), "A6 GX T1-SKIPPED skips T1, trails all, logs VW01 Info: T1-SKIPPED");

		// Short SessionHigh (q=2): T1 at session low 4990, trail one-way downward on VWAP + 2 ticks
		var pS = new ExitPosition();
		gx.Open(pS, false, 5000.0, 5004.0, 5000.0, 5004.0, 2, tick, 50, 100000, "VW01SE", new DateTime(2024, 5, 15, 11, 0, 0), 3);
		var bs1 = new ExitBar { High = 4998.0, Low = 4989.0, Close = 4992.0, Tick = tick, Bpv = 50, BarMinutes = 5, TimeEt = new DateTime(2024, 5, 15, 11, 5, 0), TrailLow = double.NegativeInfinity, TrailHigh = _Vw01Rules.GxVwapTrailHostLevel(-1, 4996.0, 2, tick) };
		gx.Manage(pS, bs1);
		Check(pS.T1Filled && pS.OpenQty == 1 && pS.TrailOn && Near(pS.Stop, 4996.5), "A6 short GX T1 fills 1 lot at 4990, runner trail moves stop down to VWAP+2t=4996.5");
		var bs2 = new ExitBar { High = 4995.0, Low = 4991.0, Close = 4993.0, Tick = tick, Bpv = 50, BarMinutes = 5, TimeEt = new DateTime(2024, 5, 15, 11, 10, 0), TrailLow = double.NegativeInfinity, TrailHigh = _Vw01Rules.GxVwapTrailHostLevel(-1, 4998.0, 2, tick) };
		gx.Manage(pS, bs2);
		Check(Near(pS.Stop, 4996.5), "A6 short EX-04 trail stop never widens upward when VWAP rises");

		// TargetMode = Trail: no T1, activates at +1R close
		var cfgTr = new ExitConfig
		{
			Id = "VW01", Embedded = true, InitialStop = EInitialStop.EntryProvided,
			TargetMode = ETargetMode.None, BreakEven = EBreakEven.Off,
			TrailMode = ETrailMode.BarExtreme, TrailStart = ETrailStart.AtTrigger, TrailStartUnit = ETriggerUnit.RMultiple, TrailStartValue = 1.0,
			SessionExit = ESessionExit.FlatBy, FlatByHHMM = 1555
		};
		var gxTr = new ExitSession { Config = cfgTr }; gxTr.Start(mkt);
		var pTr = new ExitPosition();
		gxTr.Open(pTr, true, 5000.0, 4996.0, 5000.0, 4996.0, 2, tick, 50, 100000, "VW01LE", new DateTime(2024, 5, 15, 11, 0, 0), 4);
		var bt1 = new ExitBar { High = 5003.0, Low = 4999.0, Close = 5003.0, Tick = tick, Bpv = 50, BarMinutes = 5, TimeEt = new DateTime(2024, 5, 15, 11, 5, 0), TrailLow = _Vw01Rules.GxVwapTrailHostLevel(+1, 5000.0, 2, tick) };
		gxTr.Manage(pTr, bt1);
		Check(!pTr.TrailOn, "A6 Trail mode stays off before +1R");
		var bt2 = new ExitBar { High = 5005.0, Low = 5001.0, Close = 5004.5, Tick = tick, Bpv = 50, BarMinutes = 5, TimeEt = new DateTime(2024, 5, 15, 11, 10, 0), TrailLow = _Vw01Rules.GxVwapTrailHostLevel(+1, 5001.0, 2, tick) };
		gxTr.Manage(pTr, bt2);
		Check(pTr.TrailOn && Near(pTr.Stop, 5000.5), "A6 Trail mode activates at +1R and trails whole position");
	}

	// ---- A7. NewsExitMinutes boundary & same-bar precedence (Prog §7.4, §7.6, spec 03 §12) ----
	static void TestNewsExitAndPrecedence()
	{
		// Exact boundary: MinutesTo == N + B is NOT reached; N + B - eps IS reached
		Check(!_Vw01Rules.InNewsExitWindow(15.0, 10, 5), "A7 NewsExit boundary: MinutesTo == N + B (15 == 10+5) is NOT reached");
		Check(_Vw01Rules.InNewsExitWindow(14.999, 10, 5), "A7 NewsExit boundary: MinutesTo == N + B - eps is reached");
		Check(!_Vw01Rules.InNewsExitWindow(0.0, 10, 5), "A7 NewsExit boundary: MinutesTo == 0 is NOT reached");
		Check(!_Vw01Rules.InNewsExitWindow(5.0, 0, 5), "A7 NewsExit off when NewsExitMinutes == 0");

		// Precedence: MM force-close > STOP > T1 > NEWS > FLATBY > INVALIDATE
		Check(ExitSession.Precedence(true, true, true, true, true, true, true, true, true, "T1") == "FLAT-BY-MM", "A7 precedence #1 FLAT-BY-MM");
		Check(ExitSession.Precedence(false, true, true, true, true, true, true, true, true, "T1") == "STOP", "A7 precedence #2 STOP over T1");
		Check(ExitSession.Precedence(false, false, true, true, true, true, true, true, true, "T1") == "T1", "A7 precedence #3 T1 over NEWS");
		Check(ExitSession.Precedence(false, false, false, true, true, true, true, true, true, "T1") == "NEWS", "A7 precedence #4 NEWS over FLATBY");
		Check(ExitSession.Precedence(false, false, false, false, true, true, true, true, true, "T1") == "FLATBY", "A7 precedence #5 FLATBY over INVALIDATE");
		Check(ExitSession.Precedence(false, false, false, false, false, false, true, true, true, "T1") == "INVALIDATE", "A7 precedence #6 INVALIDATE over TIME");
	}

	// ---- A8. Adds (AddMode = OnNewPullback, spec 03 §5, §5a, Prog §7.7) ----
	static void TestAdds()
	{
		double tick = 0.25;
		Check(_Vw01Rules.AddProfitGateOk(+1, 5004.0, 5000.0, 1.0, 4.0), "A8 long add profit gate passes at +1R");
		Check(!_Vw01Rules.AddProfitGateOk(+1, 5003.75, 5000.0, 1.0, 4.0), "A8 long add profit gate fails below +1R");
		Check(_Vw01Rules.AddProfitGateOk(-1, 4996.0, 5000.0, 1.0, 4.0), "A8 short add profit gate passes at -1R");

		Check(Near(_Vw01Rules.AddStopCandidate(+1, EVw01AddStopMode.RaiseToAddLow, 5001.0, 5003.0, tick), 5002.75), "A8 RaiseToAddLow tightens long stop to HL - 1 tick");
		Check(Near(_Vw01Rules.AddStopCandidate(+1, EVw01AddStopMode.RaiseToAddLow, 5004.0, 5003.0, tick), 5004.0), "A8 RaiseToAddLow never widens long stop");
		Check(Near(_Vw01Rules.AddStopCandidate(-1, EVw01AddStopMode.RaiseToAddLow, 4999.0, 4997.0, tick), 4997.25), "A8 RaiseToAddLow lowers short stop to LH + 1 tick");
		Check(Near(_Vw01Rules.AddStopCandidate(+1, EVw01AddStopMode.KeepCurrent, 5001.0, 5003.0, tick), 5001.0), "A8 KeepCurrent leaves stop unchanged");

		// Open-risk check: equity=$100,000, RiskPct=0.01 ($1,000), BPV=$50
		// Existing 1 lot @ 5000, add 1 lot @ 5006, newStop = 5002 -> existingRisk = 0, addRisk = 4*50*1 = $200 <= $1000 -> OK
		Check(_Vw01Rules.AddOpenRiskOk(+1, 1, 5000.0, 1, 5006.0, 5002.0, 50.0, 100000.0, 0.01), "A8 add open-risk passes within 1% equity");
		// Existing 2 lots @ 5000, add 2 lots @ 5006, newStop = 4992 -> existingRisk = 800, addRisk = 1400 -> $2200 > $1000 -> SKIP add-risk
		Check(!_Vw01Rules.AddOpenRiskOk(+1, 2, 5000.0, 2, 5006.0, 4992.0, 50.0, 100000.0, 0.01), "A8 add open-risk fails above 1% equity (SKIP add-risk)");
	}

	// ---- A9. Input validation (spec 03 §8.1, §8.2) ----
	static void TestValidation()
	{
		var ok = _Vw01Rules.Validate(1030, 2, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 6, 6, 2, 2, 2, 1, 1.0, 1.0, 1530, 1555, 0, 0.01, 0.1, 0.01, 25);
		Check(ok.Count == 0, "A9 default inputs validate with 0 errors");

		Check(_Vw01Rules.Validate(930, 2, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 6, 6, 2, 2, 2, 1, 1.0, 1.0, 1530, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "A9 ClassifyHHMM < 0945 rejected");
		Check(_Vw01Rules.Validate(1030, 0, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 6, 6, 2, 2, 2, 1, 1.0, 1.0, 1530, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "A9 AcceptAcrossClosesLong=0 rejected");
		Check(_Vw01Rules.Validate(1030, 2, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 2, 6, 2, 2, 2, 1, 1.0, 1.0, 1530, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "A9 EpisodeMaxBarsLong=2 (<3) rejected");
		Check(_Vw01Rules.Validate(1030, 2, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 6, 6, 2, 2, 2, 1, 1.0, 1.0, 1530, 1555, 0, 1.5, 0.1, 0.01, 25).Count > 0, "A9 RiskPct=1.5 (>1, not 0-1 fraction) rejected");
		Check(_Vw01Rules.Validate(1030, 2, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 6, 6, 2, 2, 2, 1, 1.0, 1.0, 1530, 1555, 121, 0.01, 0.1, 0.01, 25).Count > 0, "A9 NewsExitMinutes=121 (>120) rejected");
		Check(_Vw01Rules.Validate(1030, 2, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 6, 6, 2, 2, 2, 1, 1.0, 1.0, 1555, 1530, 0, 0.01, 0.1, 0.01, 25).Count > 0, "A9 FlatHHMM < EntryEndHHMM rejected");
		Check(_Vw01Rules.Validate(1030, 2, 2, 0.25, 0.25, 1.0, 1.0, 0.15, 0.15, 0.5, 0.5, 1, 1, 6, 6, 2, 2, 2, 1, 0.2, 1.0, 1530, 1555, 0, 0.01, 0.1, 0.01, 25).Count > 0, "A9 AddMinRLong < 0.5 rejected");
	}

	// ---- A11. TimeSpan journal formats (runtime FormatException regression) & add old-segment R close ----
	static void TestTimeSpanFormatsAndAddSegment()
	{
		// Runtime: the escaped literal-colon format works for TimeSpan; the unescaped form throws FormatException.
		TimeSpan et = new TimeSpan(10, 35, 0);
		string ok = null;
		try { ok = et.ToString(@"hh\:mm", CultureInfo.InvariantCulture); } catch (FormatException) { }
		Check(ok == "10:35", "A11 TimeSpan.ToString(@\"hh\\:mm\") formats 10:35 without FormatException (got " + (ok ?? "exception") + ")");
		bool threw = false;
		try { et.ToString("hh:mm", CultureInfo.InvariantCulture); } catch (FormatException) { threw = true; }
		Check(threw, "A11 unescaped TimeSpan.ToString(\"hh:mm\") throws FormatException on .NET (documents the blocker)");

		string raw = File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_VW_01_TrendDayFirst.Strategy.CS")));
		// Source scan: every custom TimeSpan/DateTime format literal whose text contains an unescaped ':' is flagged.
		// ':' is not a valid TimeSpan format specifier and is only legal when escaped (\: or ':').
		int scanned = 0;
		var badHits = new List<string>();
		foreach (Match m in Regex.Matches(raw, @"\.ToString\(\s*(@?)""((?:[^""\\]|\\.|"""")*)"""))
		{
			scanned++;
			string fmt = m.Groups[2].Value;
			bool verbatim = m.Groups[1].Value == "@";
			string probe = verbatim ? fmt.Replace("\"\"", "\"") : fmt.Replace("\\\\", "\\");
			// remove escaped colons (\: in regular/verbatim strings, ':' quoted in regular strings)
			string stripped = probe.Replace("\\:", "");
			if (!verbatim) stripped = stripped.Replace("':'", "");
			if (stripped.Contains(":") && LooksLikeTimeSpanFormat(probe)) badHits.Add(fmt);
		}
		Check(scanned >= 10, "A11 scanned ToString format literals in VW-01 (" + scanned + ")");
		Check(badHits.Count == 0, "A11 no TimeSpan format with an unescaped ':' in VW-01" + (badHits.Count == 0 ? "" : ": " + string.Join(" | ", badHits.ToArray())));
		Check(Regex.Matches(raw, @"ToString\(@""hh\\:mm""").Count == 3, "A11 the 3 CLASSIFY / after-cutoff / TOUCH TimeSpan lines use hh\\:mm");

		// Self-test of the scanner on the bad form
		Check(ScannerFlags(".ToString(@\"hh:mm\", CultureInfo.InvariantCulture)"), "A11 scanner self-test flags unescaped @\"hh:mm\"");
		Check(!ScannerFlags(".ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && !ScannerFlags(".ToString(\"yyyy-MM-dd HH:mm\", CultureInfo.InvariantCulture)"), "A11 scanner self-test passes escaped TimeSpan and DateTime formats");

		// onAddFill closes the old segment's R like _GenericExit.OnAdd
		int a = raw.IndexOf("private void onAddFill(", StringComparison.Ordinal);
		int b = raw.IndexOf("private void manageAdds(", StringComparison.Ordinal);
		string body = a >= 0 && b > a ? raw.Substring(a, b - a) : "";
		int close = body.IndexOf("if (p.SegmentOneR > 0) p.ClosedSegmentR += segOpen / p.SegmentOneR;", StringComparison.Ordinal);
		int zero = body.IndexOf("p.SegmentRealized = 0;", StringComparison.Ordinal);
		int lots = body.IndexOf("p.Lots.Add(", StringComparison.Ordinal);
		int reseg = body.IndexOf("p.SegmentOneR = segR * bpv * p.SegmentQty;", StringComparison.Ordinal);
		Check(close >= 0 && zero > close && lots > zero && reseg > lots, "A11 onAddFill closes old-segment R (ClosedSegmentR, SegmentRealized = 0) before adding lots and resetting SegmentOneR");
	}

	static bool LooksLikeTimeSpanFormat(string fmt)
	{
		// DateTime formats use uppercase tokens (HH, MM-dd) or date fields; TimeSpan uses h/m/s/f/d and literals.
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

	// ---- A10. Source, §17 header completeness, & Check D2 behavioral diff assertions ----
	static void TestSourceHeaderAndD2()
	{
		string path = Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_VW_01_TrendDayFirst.Strategy.CS"));
		string raw = File.ReadAllText(path);

		// Short-side unconfirmed notice in header AND code (§12)
		int unconfCount = Regex.Matches(raw, @"SHORT SIDE UNCONFIRMED — testing must confirm short-side trades \(Prog §7\.9 item 11\)").Count;
		Check(unconfCount >= 4, "A10 SHORT SIDE UNCONFIRMED notice appears in header and short branches (" + unconfCount + " occurrences)");

		// Every [Input] property is documented in header §17 with full 7-field block
		var inputs = Regex.Matches(raw, @"\[Input\]\s*public\s+\S+\s+(\w+)\s*\{");
		Check(inputs.Count == 44, "A10 VW-01 declares all 44 full-spec [Input] properties (found " + inputs.Count + ")");
		int sec17Start = raw.IndexOf("// ## 17. Parameters", StringComparison.Ordinal);
		int sec18Start = raw.IndexOf("// ## 18. Acceptance policy", StringComparison.Ordinal);
		string sec17 = raw.Substring(sec17Start, sec18Start - sec17Start);
		int missingDoc = 0;
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			if (!sec17.Contains(name)) { missingDoc++; Console.WriteLine("  missing §17 doc for input: " + name); }
		}
		Check(missingDoc == 0, "A10 every [Input] property is documented in header §17");
		int firstInput = sec17.IndexOf("// Input:", StringComparison.Ordinal);
		string sec17Blocks = firstInput >= 0 ? sec17.Substring(firstInput) : "";
		int blocks = Regex.Matches(sec17Blocks, @"// Input:").Count;
		Check(Regex.Matches(sec17Blocks, @"// Purpose:").Count == blocks
			&& Regex.Matches(sec17Blocks, @"// Default:").Count == blocks
			&& Regex.Matches(sec17Blocks, @"// Units:").Count == blocks
			&& Regex.Matches(sec17Blocks, @"// Range:").Count == blocks
			&& Regex.Matches(sec17Blocks, @"// Effect:").Count == blocks
			&& Regex.Matches(sec17Blocks, @"// Interactions:").Count == blocks
			&& Regex.Matches(sec17Blocks, @"// Fixed or research-tuned:").Count == blocks,
			"A10 every §17 input block has all 7 required fields (" + blocks + " blocks)");

		// Check D2 behavioral diff verification:
		// 1. Old sandbox VW-01 had no POC-migration leg: a day with strong VWAP slope but 0 POC migration would have passed old slope check,
		//    whereas full-spec VW-01 rejects it (ClassifyDay == 0).
		Check(_Vw01Rules.ClassifyDay(0, 10, 1.0, 5000.0, 5000.0, 4.0, 1, 0.15, 0.5, 1, 0.15, 0.5) == 0, "D2 diff #1: full-spec rejects trend day with 0 POC migration (old port had no POC-migration leg)");
		// 2. Old sandbox VW-01 was long-only; full-spec classifies and trades down trend days (-1) with mirror stop/T1/trail.
		Check(_Vw01Rules.ClassifyDay(10, 0, -1.0, 4997.0, 5000.0, 4.0, 1, 0.15, 0.5, 1, 0.15, 0.5) == -1, "D2 diff #2: full-spec supports short side on down trend days (old port was long-only)");
		// 3. Old sandbox VW-01 used full exit at RTH high with TrailMode.None; full-spec scales 50% at T1 + EX-04 VWAP trail (verified in A6).
		// 4. Old sandbox VW-01 skipped entry when target <= entry (m_done = true); full-spec skips T1 and trails whole position (T1-SKIPPED).
		Check(_Vw01Rules.IsT1Passed(+1, 5012.0, 5010.0), "D2 diff #3: full-spec skips T1 and trails whole position when entry >= RTH high (old port skipped the trade)");
		// 5. Old sandbox VW-01 had no LVN skip or accept-across invalidation; full-spec has both.
		Check(_Vw01Rules.VwapInLvn(5000.0, new[] { 4999.0 }, new[] { 5001.0 }), "D2 diff #4: full-spec skips LVN touches (old port had no LVN skip)");
		Check(_Vw01Rules.AcceptAcrossStep(1, +1, 4999.0, 5000.0, 1000, 1000) == 2, "D2 diff #5: full-spec invalidates & declassifies on 2 high-vol closes across VWAP (old port had none)");
	}
}
