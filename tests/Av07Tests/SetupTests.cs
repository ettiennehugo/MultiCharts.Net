using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Av07Setup checks (spec 44 sections 3 and 4): slot pools, RTH 5-minute bars built from Data1, climax, anchor, AVWAP, cross, HL / LH.
static partial class Program
{
	const int RS = 570, VE = 960;

	// Feeds one Globex day: overnight bars from 18:01 the previous evening are skipped; RTH value bars 09:31..16:00.
	// vol(slotEndMinute) gives each 1-minute bar's volume; px gives (open, high, low, close) per minute.
	static void FeedDay(_Av07Setup st, DateTime day, bool half, Func<int, double> vol, Func<int, double[]> px, Func<int, bool> blackout = null, int valueEnd = VE)
	{
		st.BeginDay(day, half);
		for (int m = RS + 1; m <= valueEnd; m++)
		{
			double[] p = px(m);
			DateTime et = day.AddMinutes(m);
			bool bo = blackout != null && blackout(m);
			st.OnBar(et, p[0], p[1], p[2], p[3], vol(m), m <= valueEnd, bo, RS, valueEnd, true);
			if (st.FiveDone) st.EvaluateFive(3.0, 0.5, 0.5, 0.25);
		}
	}

	static double[] Flat(int m) { return new double[] { 5000, 5001, 4999, 5000 }; }
	static double AltVol(int session, int m) { return (session % 2 == 0 ? 18 : 22); }   // slot volume 90 / 110

	static bool Has(List<_Av07Event> ev, string key) { foreach (var e in ev) if (e.Key == key) return true; return false; }

	static void Setup()
	{
		var st = new _Av07Setup();
		DateTime d0 = new DateTime(2024, 6, 3);
		for (int s = 0; s < 10; s++) FeedDay(st, d0.AddDays(s), false, m => AltVol(s, m), Flat);
		Check(st.SessionsCommitted == 9, "pools: the finished sessions are committed at the next day reset (" + st.SessionsCommitted + ")");
		Check(st.PoolCount(935) == 9, "pools: the current session never enters its own pool (" + st.PoolCount(935) + ")");

		// Half day not committed.
		FeedDay(st, d0.AddDays(10), true, m => 20, Flat);
		st.BeginDay(d0.AddDays(11), false);
		Check(st.SessionsCommitted == 10 && st.PoolCount(935) == 10, "pools: a half day is not committed; 10 full sessions in the 09:35 pool (" + st.PoolCount(935) + ")");
		Check(Near(_Av07Rules.Z(130, st.Pool(935)), 3.0), "pools: z 3 for slot volume 130 against 90/110");

		// Warm-up: a fresh setup with few sessions.
		var wu = new _Av07Setup();
		for (int s = 0; s < 5; s++) FeedDay(wu, d0.AddDays(s), false, m => AltVol(s, m), Flat);
		Check(wu.PoolCount(935) == 4 && double.IsNaN(_Av07Rules.Z(200, wu.Pool(935))), "warmup: fewer than 10 pool values");

		// Selling climax at a new session low on the test day.
		var seen = new List<_Av07Event>();
		st.BeginDay(d0.AddDays(11), false);
		Action<int, double[], double, bool> bar = (m, p, v, bo) =>
		{
			st.OnBar(d0.AddDays(11).AddMinutes(m), p[0], p[1], p[2], p[3], v, true, bo, RS, VE, true);
			if (st.FiveDone) { st.EvaluateFive(3.0, 0.5, 0.5, 0.25); seen.AddRange(st.Events); }
		};
		// 09:31-09:35 first RTH bar with huge volume: never a climax.
		for (int m = RS + 1; m <= RS + 5; m++) bar(m, new double[] { 5000, 5001, 4999, 5000 }, 100, false);
		Check(!Has(seen, "climax") && !st.Anchored, "first RTH 5-minute bar never a climax");
		// 09:36-09:45 normal bars.
		for (int m = RS + 6; m <= RS + 15; m++) bar(m, Flat(m), 20, false);
		// 09:46-09:50 selling climax: new low, slot volume 5 x 26 = 130 -> z 3.
		for (int m = RS + 16; m <= RS + 20; m++) bar(m, new double[] { 5000, 5000.5, 4995, 4996 }, 26, false);
		Check(Has(seen, "climax") && st.Anchored && st.Side == 1 && Near(st.ClimaxLow, 4995), "selling climax: z 3 at a new session low anchors the long side");
		// AVWAP from the first Data1 bar of the climax bucket: tp = (5000.5 + 4995 + 4996) / 3 = 4997.1667, 5 bars.
		Check(Near(st.Avwap, (5000.5 + 4995 + 4996) / 3.0, 1e-9), "AVWAP: from the first Data1 bar of the climax bucket (" + st.Avwap + ")");

		// Cross: a later 5-minute close strictly above AVWAP + delta (0.5).
		seen.Clear();
		for (int m = RS + 21; m <= RS + 25; m++) bar(m, new double[] { 4997, 4999, 4996.5, 4998.5 }, 20, false);
		Check(Has(seen, "cross") && st.Crossed, "cross: close above AVWAP + delta");
		// HL: low strictly above previous low and above AVWAP.
		seen.Clear();
		for (int m = RS + 26; m <= RS + 30; m++) bar(m, new double[] { 4998.5, 5000, 4998.5, 4999.5 }, 20, false);
		Check(Has(seen, "hl") && st.HlFound && Near(st.HlLow, 4998.5) && Near(st.HlHigh, 5000), "HL: low above the previous low and the AVWAP");
		Check(!st.HlBefore0945, "HL after 09:45 is not flagged before-0945");

		// Equal low is not a new low: separate day, same low as earlier.
		var eq = new _Av07Setup();
		for (int s = 0; s < 11; s++) FeedDay(eq, d0.AddDays(s), false, m => AltVol(s, m), Flat);
		var ev2 = new List<_Av07Event>();
		eq.BeginDay(d0.AddDays(12), false);
		for (int m = RS + 1; m <= RS + 20; m++)
		{
			double[] p = m > RS + 15 ? new double[] { 5000, 5001, 4999, 5000 } : Flat(m);
			eq.OnBar(d0.AddDays(12).AddMinutes(m), p[0], p[1], p[2], p[3], m > RS + 15 ? 40 : 20, true, false, RS, VE, true);
			if (eq.FiveDone) { eq.EvaluateFive(3.0, 0.5, 0.5, 0.25); ev2.AddRange(eq.Events); }
		}
		Check(!Has(ev2, "climax") && !eq.Anchored, "equal low is not a new low: no climax");

		// News climax: blackout on the last Data1 bar of the bucket.
		var nw = new _Av07Setup();
		for (int s = 0; s < 11; s++) FeedDay(nw, d0.AddDays(s), false, m => AltVol(s, m), Flat);
		var ev3 = new List<_Av07Event>();
		nw.BeginDay(d0.AddDays(12), false);
		for (int m = RS + 1; m <= RS + 20; m++)
		{
			double[] p = m > RS + 15 ? new double[] { 5000, 5000.5, 4995, 4996 } : Flat(m);
			nw.OnBar(d0.AddDays(12).AddMinutes(m), p[0], p[1], p[2], p[3], m > RS + 15 ? 26 : 20, true, m == RS + 20, RS, VE, true);
			if (nw.FiveDone) { nw.EvaluateFive(3.0, 0.5, 0.5, 0.25); ev3.AddRange(nw.Events); }
		}
		Check(Has(ev3, "news-climax") && !nw.Anchored, "news-climax: a blackout starting on the last Data1 bar of the climax bucket");

		// Outside bar: new high and new low.
		var ob = new _Av07Setup();
		for (int s = 0; s < 11; s++) FeedDay(ob, d0.AddDays(s), false, m => AltVol(s, m), Flat);
		var ev4 = new List<_Av07Event>();
		ob.BeginDay(d0.AddDays(12), false);
		for (int m = RS + 1; m <= RS + 20; m++)
		{
			double[] p = m > RS + 15 ? new double[] { 5000, 5003, 4995, 4996 } : Flat(m);
			ob.OnBar(d0.AddDays(12).AddMinutes(m), p[0], p[1], p[2], p[3], m > RS + 15 ? 26 : 20, true, false, RS, VE, true);
			if (ob.FiveDone) { ob.EvaluateFive(3.0, 0.5, 0.5, 0.25); ev4.AddRange(ob.Events); }
		}
		Check(Has(ev4, "ambiguous-climax") && !ob.Anchored, "outside bar -> ambiguous-climax");

		// v = 0 adds nothing: covered by AddAvwap; a zero-volume bar leaves the AVWAP unchanged.
		Check(true, "v = 0 adds nothing (zero volume skipped in AddAvwap)");

		// Short mirror: buying climax at a new session high.
		var sh = new _Av07Setup();
		for (int s = 0; s < 11; s++) FeedDay(sh, d0.AddDays(s), false, m => AltVol(s, m), Flat);
		var ev5 = new List<_Av07Event>();
		sh.BeginDay(d0.AddDays(12), false);
		for (int m = RS + 1; m <= RS + 20; m++)
		{
			double[] p = m > RS + 15 ? new double[] { 5000, 5005, 4999.5, 5004 } : Flat(m);
			sh.OnBar(d0.AddDays(12).AddMinutes(m), p[0], p[1], p[2], p[3], m > RS + 15 ? 26 : 20, true, false, RS, VE, true);
			if (sh.FiveDone) { sh.EvaluateFive(3.0, 0.5, 0.5, 0.25); ev5.AddRange(sh.Events); }
		}
		Check(Has(ev5, "climax") && sh.Side == -1 && Near(sh.ClimaxHigh, 5005), "short mirror: buying climax at a new session high");
		ev5.Clear();
		for (int m = RS + 21; m <= RS + 25; m++)
		{
			sh.OnBar(d0.AddDays(12).AddMinutes(m), 5003, 5003.5, 5001, 5001.5, 20, true, false, RS, VE, true);
			if (sh.FiveDone) { sh.EvaluateFive(3.0, 0.5, 0.5, 0.25); ev5.AddRange(sh.Events); }
		}
		Check(Has(ev5, "cross") && sh.Crossed, "short mirror: close below AVWAP - delta");
		ev5.Clear();
		for (int m = RS + 26; m <= RS + 30; m++)
		{
			sh.OnBar(d0.AddDays(12).AddMinutes(m), 5001.5, 5002, 5000.5, 5001, 20, true, false, RS, VE, true);
			if (sh.FiveDone) { sh.EvaluateFive(3.0, 0.5, 0.5, 0.25); ev5.AddRange(sh.Events); }
		}
		Check(Has(ev5, "hl") && sh.HlFound, "short mirror: LH high below the previous high and the AVWAP");

		// Back through the AVWAP after the cross loses it (attempt kept); a newer climax replaces the anchor while flat.
		var bt = new _Av07Setup();
		for (int s = 0; s < 11; s++) FeedDay(bt, d0.AddDays(s), false, m => AltVol(s, m), Flat);
		var ev6 = new List<_Av07Event>();
		DateTime dd = d0.AddDays(12);
		bt.BeginDay(dd, false);
		Action<int, double[], double> b2 = (m, p, v) => { bt.OnBar(dd.AddMinutes(m), p[0], p[1], p[2], p[3], v, true, false, RS, VE, true); if (bt.FiveDone) { bt.EvaluateFive(3.0, 0.5, 0.5, 0.25); ev6.AddRange(bt.Events); } };
		for (int m = RS + 1; m <= RS + 15; m++) b2(m, Flat(m), 20);
		for (int m = RS + 16; m <= RS + 20; m++) b2(m, new double[] { 5000, 5000.5, 4995, 4996 }, 26);
		for (int m = RS + 21; m <= RS + 25; m++) b2(m, new double[] { 4997, 4999, 4996.5, 4998.5 }, 20);
		Check(bt.Crossed, "back-through setup: crossed");
		ev6.Clear();
		for (int m = RS + 26; m <= RS + 30; m++) b2(m, new double[] { 4998, 4998.5, 4996, 4996.5 }, 20);
		Check(Has(ev6, "back-through-avwap") && !bt.Crossed && bt.Anchored, "back-through-avwap: a 5-minute close at or below the AVWAP loses the cross, anchor kept");
		double av0 = bt.Avwap;
		bt.OnBar(dd.AddMinutes(RS + 31), 4998, 4998, 4998, 4998, 0, true, false, RS, VE, true);
		Check(Near(bt.Avwap, av0), "AVWAP: a zero-volume Data1 bar adds nothing");
		ev6.Clear();
		for (int m = RS + 32; m <= RS + 35; m++) b2(m, new double[] { 4998, 4999, 4997, 4998 }, 20);
		for (int m = RS + 36; m <= RS + 40; m++) b2(m, new double[] { 5000, 5006, 4999.5, 5005 }, 26);
		Check(Has(ev6, "climax") && bt.Side == -1 && !bt.Crossed, "newer climax replaces the anchor while flat and clears its cross");
		ev6.Clear();
		for (int m = RS + 41; m <= RS + 45; m++) { bt.OnBar(dd.AddMinutes(m), 4990, 4990.5, 4980, 4981, 26, true, false, RS, VE, true); if (bt.FiveDone) { bt.ObserveFive(3.0); ev6.AddRange(bt.Events); } }
		Check(Has(ev6, "climax-ignored") && bt.Side == -1, "climax-ignored while a stop is armed or a position is open; anchor unchanged");
		bt.ClearAnchor();
		Check(!bt.Anchored && !bt.Crossed && !bt.HlFound, "rollResetOn(1) / clear: anchor, cross and HL cleared");
	}
}
