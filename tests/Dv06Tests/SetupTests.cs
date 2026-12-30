using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The _Dv06Book state machine (spec 48 sections 4, 5, 5a, 9) driven bar by bar: the once-per-day window-start evaluation, the arm and its gates, the
// resting-limit lifecycle, the cancel paths (each disarms GX while flat) and the attempt bookkeeping. Long and short (mirror) separately.
static partial class Program
{
	static readonly DateTime Day1 = new DateTime(2024, 6, 4), Day2 = new DateTime(2024, 6, 5);
	static int s_sizeCalls, s_sizeQ = 2;
	static int SizeFn(int side, double entry, double structural, double widened) { s_sizeCalls++; return s_sizeQ; }

	static _Dv06Book Book(int floorTicks = 14)
	{
		var bk = new _Dv06Book();
		bk.ResetRun();
		bk.Tick = Tick; bk.Bpv = Bpv; bk.FloorTicks = floorTicks;
		s_sizeCalls = 0; s_sizeQ = 2;
		return bk;
	}

	/// <summary>A plain closed Data1 bar (RTH value bar inside the entry window unless told otherwise).</summary>
	static _Dv06Bar B(int hh, int mm, double high, double low, double close, bool rth = true, bool open = true)
	{
		return new _Dv06Bar { Day = Day1, CloseEt = new TimeSpan(hh, mm, 0), High = high, Low = low, Close = close, Rth = rth, EntryOpen = open };
	}

	/// <summary>The long scenario's window-start bar: RTH open 5000, high 5040, low 4995 (span 45), close 5035 (move 35 >= 31.5): trend-up; HVNs with peaks
	/// 5010 and 5030 (nearest the 5040 high) -> edge = 5032; ATR20d 40 -> stop 5026 (beyond the 14-tick floor), target 5038. The short scenario mirrors it.</summary>
	static _Dv06Bar W(int side, double atr = 40, int hh = 14, int mm = 0)
	{
		var b = new _Dv06Bar { Day = Day1, CloseEt = new TimeSpan(hh, mm, 0), Rth = true, EntryOpen = true, Atr = atr, ProfileOk = true, Coverage = 1.0 };
		if (side > 0)
		{
			b.RthOpen = 5000; b.RthHigh = 5040; b.RthLow = 4995; b.High = 5036; b.Low = 5033; b.Close = 5035;
			b.HvnLow = new[] { 5008.0, 5028.0 }; b.HvnHigh = new[] { 5012.0, 5032.0 }; b.HvnPeak = new[] { 5010.0, 5030.0 };
		}
		else
		{
			b.RthOpen = 5040; b.RthHigh = 5045; b.RthLow = 5000; b.High = 5007; b.Low = 5004; b.Close = 5005;
			b.HvnLow = new[] { 5008.0, 5028.0 }; b.HvnHigh = new[] { 5012.0, 5032.0 }; b.HvnPeak = new[] { 5010.0, 5030.0 };
		}
		return b;
	}

	static double Edge(int side) { return side > 0 ? 5032 : 5008; }
	static bool Has(_Dv06Book bk, string key) { foreach (string e in bk.Events) if (e.StartsWith(key + "|", StringComparison.Ordinal)) return true; return false; }
	static bool Disarm(_Dv06Book bk) { return (bk.Act & _Dv06Act.Disarm) != 0; }
	static bool Send(_Dv06Book bk) { return (bk.Act & _Dv06Act.SendLimit) != 0; }

	/// <summary>One flat bar: Begin, the lifecycle (pending), then the setup step, as CalcBar orders them.</summary>
	static void Step(_Dv06Book bk, _Dv06Bar b, bool rollReset = false)
	{
		bk.Begin(b.Day, rollReset);
		bk.Lifecycle(b, SizeFn);
		if (bk.State == _Dv06Book.None || bk.State == _Dv06Book.Setup) bk.SetupStep(b, SizeFn);
	}

	static _Dv06Book Armed(int side, int floorTicks = 14)
	{
		var bk = Book(floorTicks);
		Step(bk, B(13, 59, 5036, 5030, 5034));
		Step(bk, W(side));
		return bk;
	}

	static void Setup()
	{
		foreach (int side in new[] { +1, -1 })
		{
			string s = S(side);
			double edge = Edge(side);

			// Arm at the window start: limit at the edge, frozen stop / target, attempt used, first send in the same bar.
			var bk = Book();
			Step(bk, B(13, 59, 5036, 5030, 5034));
			Check(bk.State == _Dv06Book.None && !bk.Evaluated, s + ": 13:59 is not the window start");
			Step(bk, W(side));
			Check(bk.EvalNow && bk.EvalDir == side && bk.LevelNow, s + ": DAY evaluated at 14:00 ET, dir " + bk.EvalDir + ", LEVEL picked");
			Check(bk.State == _Dv06Book.Pending && Send(bk) && (bk.Act & _Dv06Act.Plan) != 0 && bk.ArmedNow && Near(bk.Edge, edge) && bk.Q == 2, s + ": armed, limit at the edge " + bk.Edge + " q " + bk.Q + ", planned and sent in the same CalcBar");
			Check(Near(bk.Structural, edge - side * 6) && Near(bk.Stop, edge - side * 6) && Near(bk.Target, edge + side * 6), s + ": stop edge -/+ 6 (0.15 x ATR 40), target edge +/- 6");
			Check(bk.AttemptUsed && s_sizeCalls == 1, s + ": the attempt is used at the arm; proposeSize called once");
			Check(Near(bk.PickPeak, side > 0 ? 5030 : 5010) && Near(bk.PickHigh, side > 0 ? 5032 : 5012) && bk.HvnCount == 2, s + ": HVN nearest the trend extreme");

			// Working limit resent on the next RTH bars, edge / stop / target frozen.
			var w = W(side);
			Step(bk, B(14, 1, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004));
			Check(bk.State == _Dv06Book.Pending && Send(bk) && !Disarm(bk) && Near(bk.Edge, edge) && (bk.Act & _Dv06Act.Plan) == 0, s + ": resent at 14:01 at the same edge; no new plan while q is unchanged");
			s_sizeQ = 3;
			Step(bk, B(14, 2, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004));
			Check(Send(bk) && (bk.Act & _Dv06Act.Plan) != 0 && bk.Q == 3, s + ": q recomputed each send; a new q re-plans GX");
			s_sizeQ = 2;

			// First touch consumes the level, not filled: touch-unfilled, disarm, no resend after.
			Step(bk, B(14, 3, side > 0 ? 5034 : edge, side > 0 ? edge : 5003, side > 0 ? 5033 : 5007));
			Check(bk.State == _Dv06Book.Done && Has(bk, "touch-unfilled") && Disarm(bk) && !Send(bk), s + ": first touch while working, not filled -> touch-unfilled, GX disarmed, level spent");
			Check(bk.Events[0].Contains("risk$/ct(300.00)") && bk.Events[0].Contains("q(3) risk$(900.00)"), s + ": skip line after the stop exists carries risk$: " + bk.Events[0]);
			Step(bk, B(14, 10, side > 0 ? 5040 : 5006, side > 0 ? 5035 : 5000, side > 0 ? 5038 : 5002));
			Check(bk.State == _Dv06Book.Done && !Send(bk) && bk.Events.Count == 0, s + ": nothing more that day");

			// Filled: InTrade, then Done after the exit; never re-armed (one setup per day).
			bk = Armed(side);
			bk.Begin(Day1, false); bk.Filled();
			Check(bk.State == _Dv06Book.InTrade && bk.AttemptUsed, s + ": a fill -> InTrade, attempt used");
			bk.Exited();
			Step(bk, B(14, 30, 5040, 5000, 5020));
			Check(bk.State == _Dv06Book.Done && !Send(bk), s + ": after the exit no new setup that day");

			// Same-bar fill and exit (the host sees !GxArmed while flat after exitBar): Filled + Exited, never resent.
			bk = Armed(side);
			bk.Begin(Day1, false); bk.Filled(); bk.Exited();
			Step(bk, B(14, 2, 5040, 5000, 5020));
			Check(bk.State == _Dv06Book.Done && !Send(bk) && bk.AttemptUsed, s + ": same-bar fill and exit -> attempt used, the limit never resent");

			// Paused (blackout), then a touch while paused -> touch-while-paused.
			bk = Armed(side);
			var bl = B(14, 1, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004); bl.Blackout = true;
			Step(bk, bl);
			Check(bk.State == _Dv06Book.Pending && bk.Paused && !Send(bk) && Has(bk, "event-blackout"), s + ": tier-1 blackout pauses the pending limit (not resent)");
			Step(bk, B(14, 2, side > 0 ? 5037 : edge, side > 0 ? edge : 5003, side > 0 ? 5036 : 5004));
			Check(bk.State == _Dv06Book.Done && Has(bk, "touch-while-paused") && Disarm(bk), s + ": touch while paused -> touch-while-paused, level spent, disarm");
			bk = Armed(side);
			var nw = B(14, 1, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004); nw.News = true;
			Step(bk, nw);
			Check(bk.Paused && !Send(bk) && Has(bk, "news"), s + ": news window pauses the pending limit");
			Step(bk, B(14, 2, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004));
			Check(!bk.Paused && Send(bk), s + ": resumed when the block clears");

			// Never resent outside RTH value bars (evening session; entryOpen() is true there).
			bk = Armed(side);
			Step(bk, B(19, 0, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004, false, true));
			Check(bk.State == _Dv06Book.Pending && bk.Paused && !Send(bk), s + ": not resent on a non-RTH bar (evening session)");

			// Cancel at the entry cut-off.
			bk = Armed(side);
			Step(bk, B(15, 31, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004, true, false));
			Check(bk.State == _Dv06Book.Done && Has(bk, "entry-expired") && Disarm(bk) && !Send(bk), s + ": entryOpen() false -> entry-expired, disarm");

			// size-0 while pending cancels and never resends.
			bk = Armed(side);
			s_sizeQ = 0;
			Step(bk, B(14, 1, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004));
			Check(bk.State == _Dv06Book.Done && Has(bk, "size-0") && Disarm(bk) && !Send(bk), s + ": size-0 while pending -> limit cancelled, disarm");
			s_sizeQ = 2;
			Step(bk, B(14, 2, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004));
			Check(!Send(bk) && bk.State == _Dv06Book.Done, s + ": size-0 while pending is never resent (q back to 2)");

			// Roll: rollResetOn(1) cancels a pending limit (disarm); a roll-window day blocks the arm and cancels pending.
			bk = Armed(side);
			Step(bk, B(14, 1, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004), true);
			Check(bk.State == _Dv06Book.Done && Has(bk, "roll-window") && Disarm(bk) && !Send(bk), s + ": rollResetOn(1) cancels the pending limit and disarms");
			bk = Armed(side);
			var rw = B(14, 1, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004); rw.RollWindow = true;
			Step(bk, rw);
			Check(bk.State == _Dv06Book.Done && Has(bk, "roll-window") && Disarm(bk), s + ": roll-window day cancels the pending limit");
			bk = Book();
			var wr = W(side); wr.RollWindow = true;
			Step(bk, wr);
			Check(bk.State == _Dv06Book.Done && Has(bk, "roll-window") && !bk.AttemptUsed && !Send(bk) && s_sizeCalls == 0, s + ": roll-window day at the window start: no arm, attempt kept");

			// Day reset: a pending limit left over is disarmed; the next day evaluates again.
			bk = Armed(side);
			var nd = B(18, 1, 5040, 5000, 5020, false, true); nd.Day = Day2;
			Step(bk, nd);
			Check(Disarm(bk) && bk.State == _Dv06Book.None && !bk.AttemptUsed && !bk.Evaluated && double.IsNaN(bk.Edge), s + ": day reset disarms a pending limit and clears the attempt, direction and level");

			// Blackout at the window start keeps the setup pending (attempt kept), armed when the block clears.
			bk = Book();
			var wb = W(side); wb.Blackout = true;
			Step(bk, wb);
			Check(bk.State == _Dv06Book.Setup && Has(bk, "event-blackout") && !bk.AttemptUsed && !Send(bk) && s_sizeCalls == 0, s + ": blackout at the window start keeps the setup pending, attempt kept");
			Step(bk, B(14, 12, side > 0 ? 5037 : 5006, side > 0 ? 5033 : 5003, side > 0 ? 5036 : 5004));
			Check(bk.State == _Dv06Book.Pending && Send(bk) && bk.AttemptUsed && bk.ArmedNow, s + ": armed on the first bar after the blackout clears");
			bk = Book();
			wb = W(side); wb.News = true;
			Step(bk, wb);
			Check(bk.State == _Dv06Book.Setup && Has(bk, "news"), s + ": news window at the window start keeps the setup pending");
			Step(bk, B(14, 5, side > 0 ? 5037 : edge, side > 0 ? edge : 5003, side > 0 ? 5036 : 5004));
			Check(bk.State == _Dv06Book.Done && Has(bk, "touch-while-blocked") && !bk.AttemptUsed && !Send(bk), s + ": a touch while blocked spends the level (attempt kept, cannot arm)");
			bk = Book();
			var wc = W(side); wc.EntryOpen = false;
			Step(bk, wc);
			Check(bk.State == _Dv06Book.Done && Has(bk, "entry-cutoff") && !bk.AttemptUsed, s + ": entryOpen() false at the window start -> entry-cutoff, attempt kept");
			bk = Book();
			var wp = W(side); wp.PositionOpen = true;
			Step(bk, wp);
			Check(bk.State == _Dv06Book.Setup && Has(bk, "position-open") && !bk.AttemptUsed, s + ": a position open at the window start keeps the setup pending");

			// Side filter: side-off uses the attempt.
			bk = Book();
			if (side > 0) bk.LongAllowed = false; else bk.ShortAllowed = false;
			Step(bk, W(side));
			Check(bk.State == _Dv06Book.Done && Has(bk, "side-off") && bk.AttemptUsed && !Send(bk) && s_sizeCalls == 0, s + ": Side blocks the side -> side-off, attempt used");

			// Sizer q 0 at the arm.
			bk = Book(); s_sizeQ = 0;
			Step(bk, W(side));
			Check(bk.State == _Dv06Book.Done && Has(bk, "size-0") && bk.AttemptUsed && !Send(bk), s + ": q 0 at the arm -> size-0, attempt used");
			s_sizeQ = 2;

			// StopOk on the structural and the widened stop BEFORE proposeSize (AV-07 / AV-03 regression). GX spec rev 1.3 §4.14.4: the structural stop is rounded away
			// from the edge first, so a stop that is only float noise off the edge (ATR20d 1e-9) snaps to the edge and fails, while ATR20d 1 (structural 0.15 points,
			// inside 1 tick) now rounds out to 1 tick and passes (before rev 1.3 it was stop-beyond-entry).
			foreach (int floor in new[] { 14, 0 })
			{
				bk = Book(floor);
				bk.TargetFracLong = 1.0; bk.TargetFracShort = 1.0;
				Step(bk, W(side, 1e-9));
				Check(bk.State == _Dv06Book.Done && Has(bk, "stop-beyond-entry") && bk.AttemptUsed && s_sizeCalls == 0 && !Send(bk),
					s + ": structural stop at the edge (float noise off it) with floor " + floor + " -> stop-beyond-entry before proposeSize (size calls " + s_sizeCalls + ")");
				bk = Book(floor);
				bk.TargetFracLong = 1.0; bk.TargetFracShort = 1.0;   // target 1 point: valid
				Step(bk, W(side, 1.0));
				Check(bk.State == _Dv06Book.Pending && !Has(bk, "stop-beyond-entry") && bk.Structural == edge - side * 0.25 && s_sizeCalls >= 1,
					s + ": a 0.15-point structural stop rounds away to 1 tick (" + bk.Structural + ") and passes StopOk with floor " + floor);
			}
			// Floor widening from the stored FloorTicks: ATR20d 10 -> structural 1.5 points, widened to 14 ticks.
			bk = Book(14);
			Step(bk, W(side, 10));
			Check(bk.State == _Dv06Book.Pending && Near(bk.Structural, edge - side * 1.5) && Near(bk.Stop, edge - side * 3.5) && Near(bk.Target, edge + side * 1.5), s + ": floor widening from FloorTicks 14 (stop " + bk.Stop + "), target edge +/- 0.15 x 10");
			bk = Book(0);
			Step(bk, W(side, 10));
			Check(bk.State == _Dv06Book.Pending && Near(bk.Stop, edge - side * 1.5), s + ": no cost row (floor 0): the stop is unchanged");
			// no-target: TargetAtrFrac 0 puts the target on the edge (stop still valid).
			bk = Book();
			if (side > 0) bk.TargetFracLong = 0; else bk.TargetFracShort = 0;
			Step(bk, W(side));
			Check(bk.State == _Dv06Book.Done && Has(bk, "no-target") && bk.AttemptUsed && s_sizeCalls == 0, s + ": target on the edge -> no-target, attempt used");
			// GX spec rev 1.3 §4.14.4 step 5: a target inside 1 tick (0.04 points) rounds away from the edge to 1 tick and passes (before rev 1.3: no-target).
			bk = Book();
			if (side > 0) bk.TargetFracLong = 0.001; else bk.TargetFracShort = 0.001;
			Step(bk, W(side));
			Check(bk.State == _Dv06Book.Pending && !Has(bk, "no-target") && bk.Target == edge + side * 0.25, s + ": a target inside 1 tick rounds away to 1 tick (" + bk.Target + ") and arms");

			// No setup outcomes (no attempt arises).
			bk = Book();
			var nt = W(side); nt.Close = side > 0 ? 5020 : 5025;
			Step(bk, nt);
			Check(bk.State == _Dv06Book.Done && Has(bk, "no-trend") && !bk.AttemptUsed && bk.Evaluated, s + ": not a trend day -> no-trend, no attempt");
			Step(bk, W(side, 40, 14, 1));
			Check(!bk.EvalNow && bk.State == _Dv06Book.Done && !Send(bk), s + ": evaluated once at the window start (14:01 does not re-evaluate)");
			bk = Book();
			Step(bk, W(side, double.NaN));
			Check(Has(bk, "warmup") && !bk.AttemptUsed && bk.State == _Dv06Book.Done, s + ": ATR20d NaN -> warmup");
			bk = Book();
			var np = W(side); np.ProfileOk = false; np.Coverage = 0.9;
			Step(bk, np);
			Check(Has(bk, "no-profile") && !bk.AttemptUsed, s + ": coverage < 0.95 -> no-profile");
			bk = Book();
			var nh = W(side); nh.HvnPeak = new double[0]; nh.HvnLow = new double[0]; nh.HvnHigh = new double[0];
			Step(bk, nh);
			Check(Has(bk, "no-profile"), s + ": no HVN -> no-profile");
			bk = Book();
			var ns = W(side); ns.Close = side > 0 ? 5032 : 5008; ns.High = side > 0 ? 5034 : 5009; ns.Low = side > 0 ? 5031 : 5007; ns.RthHigh = side > 0 ? 5040 : 5045; ns.RthOpen = side > 0 ? 5000 : 5045;
			Step(bk, ns);
			Check(Has(bk, side > 0 ? "edge-not-below" : "edge-not-above") && !bk.AttemptUsed && bk.State == _Dv06Book.Done, s + ": edge not strictly on the pullback side of the close -> " + (side > 0 ? "edge-not-below" : "edge-not-above") + " " + string.Join(",", bk.Events.ToArray()));
			bk = Book();
			var et = W(side); if (side > 0) et.Low = 5032; else et.High = 5008;
			Step(bk, et);
			Check(Has(bk, "edge-touched") && !bk.AttemptUsed && bk.State == _Dv06Book.Done && s_sizeCalls == 0, s + ": window-start bar already at the edge -> edge-touched");

			// No bar exactly at the window start: the first RTH bar after it is used.
			bk = Book();
			Step(bk, B(13, 59, 5036, 5030, 5034));
			Step(bk, W(side, 40, 14, 2));
			Check(bk.EvalNow && bk.State == _Dv06Book.Pending, s + ": no 14:00 bar -> evaluated and armed on the 14:02 bar");
			// WindowStartHHMM sweep value 1330.
			bk = Book(); bk.WindowStart = new TimeSpan(13, 30, 0);
			Step(bk, W(side, 40, 13, 30));
			Check(bk.EvalNow && bk.State == _Dv06Book.Pending, s + ": WindowStartHHMM 1330 evaluates at 13:30");
		}
	}
}
