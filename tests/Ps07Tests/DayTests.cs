using System;
using PowerLanguage.Function;

// _Ps07Day (spec 10 sections 4, 5): opening range, classification, drive extreme D in member state, first-HL lock, the pending stop and the
// one attempt per day.
static partial class Program
{
	/// <summary>The host's pivot step (pivotBar) reduced to the rules: an unused, unlocked, classified day locks the first deep enough pivot.</summary>
	static bool OfferPivot(_Ps07Day d, double pivot, double pct)
	{
		if (d.Side == 0 || d.Used || d.Locked) return false;
		if (!_Ps07Rules.DeepEnough(d.Side, d.Extreme, d.Open, pivot, pct)) return false;
		d.Lock(pivot, _Ps07Rules.Depth(d.Side, d.Extreme, d.Open, pivot), _Ps07Rules.StopTrigger(d.Side, pivot + 2, pivot - 2, Tick), _Ps07Rules.PivotStop(d.Side, pivot, Tick));
		d.Arm();
		return true;
	}

	static void Days()
	{
		var d = new _Ps07Day();
		var day = new DateTime(2024, 6, 3);
		Check(d.Roll(day) && !d.Roll(day) && d.Day == day, "Roll: true once per new trading day");
		d.WindowBar(5003, 5000, 5002); d.WindowBar(5008, 5001, 5007); d.WindowBar(5010, 5006, 5009);
		Check(d.WindowBars == 3 && Near(d.Hi, 5010) && Near(d.Lo, 5000) && Near(d.Close0945, 5009), "opening range from the window bars; close0945 = the last window close");
		d.Classify(+1, 5000.25);
		Check(d.Classified && d.Side == 1 && Near(d.Extreme, 5010) && Near(d.Open, 5000.25), "L classify: D starts at the range high");
		d.WindowBar(5020, 4990, 5000);
		Check(Near(d.Hi, 5010) && d.WindowBars == 3, "no window update after classification");
		d.Track(5012, 5008); d.Track(5011, 5005);
		Check(Near(d.Extreme, 5012), "D = highest high since 09:30, kept in member state (5012)");
		// Shallow pivot: not locked; the next deeper HL locks; a later HL never replaces it (first-HL lock, I9).
		Check(!OfferPivot(d, 5010, 0.30) && !d.Locked, "shallow HL (depth 0.17) is not locked");
		d.Track(5014, 5009);
		Check(Near(d.Extreme, 5014), "D keeps rising while nothing is locked");
		Check(OfferPivot(d, 5008, 0.30) && d.Locked && Near(d.Pivot, 5008) && Near(d.Depth, (5014 - 5008) / (5014 - 5000.25)), "first deep HL locks (depth " + d.Depth + ")");
		Check(d.Used && d.Pending, "arming uses the attempt and makes the stop pending");
		d.Track(5020, 5015);
		Check(Near(d.Extreme, 5014), "D freezes once the pivot locks");
		Check(!OfferPivot(d, 5006, 0.30) && Near(d.Pivot, 5008) && Near(d.Stop, 5007.75), "a later HL does not replace the locked one (stop HL - 1 tick = 5007.75)");
		d.Cancel();
		Check(!d.Pending && d.Used, "expiry / gate / size-0 cancel keeps the attempt used (no re-arm)");
		Check(!OfferPivot(d, 5006, 0.30), "after a cancel no later HL is armed that day");
		Check(d.Roll(day.AddDays(1)) && !d.Used && !d.Locked && d.Side == 0 && d.WindowBars == 0 && double.IsNaN(d.Extreme), "the next trading day resets everything");

		// Short mirror.
		var s = new _Ps07Day();
		s.Roll(day);
		s.WindowBar(5010, 5004, 5005); s.WindowBar(5006, 5000, 5001);
		s.Classify(-1, 5009.75);
		Check(Near(s.Extreme, 5000), "S classify: D starts at the range low");
		s.Track(4998, 4996);
		Check(Near(s.Extreme, 4996), "S D = lowest low since 09:30");
		Check(!OfferPivot(s, 5000, 0.30), "S shallow LH (depth 4 / 13.75 = 0.29) not locked");
		Check(OfferPivot(s, 5001, 0.30) && Near(s.Depth, 5.0 / 13.75) && Near(s.Stop, 5001.25) && Near(s.Trigger, 5001 - 2 - Tick), "S deep LH locks: stop LH + 1 tick, sell-stop 1 tick below the confirming bar");
		s.Filled();
		Check(!s.Pending && s.Used, "fill: no longer pending, attempt used");

		// Spend (gate / size-0 / rejected plan at the arm) and a blocked side.
		var g = new _Ps07Day();
		g.Roll(day); g.WindowBar(5010, 5000, 5009); g.Classify(0, 5000);
		Check(g.Classified && g.Side == 0 && !OfferPivot(g, 5005, 0.0), "a non-drive / side-off / roll day never arms");
		var p = new _Ps07Day();
		p.Roll(day); p.WindowBar(5010, 5000, 5009); p.Classify(1, 5000.5); p.Spend();
		Check(p.Used && !p.Pending && !OfferPivot(p, 5005, 0.0), "Spend uses the attempt without a resting stop");
	}
}
