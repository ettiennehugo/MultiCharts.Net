using System;
using PowerLanguage.Function;

// _Ps03Day (spec 29 section 4 steps 1, 6-8, section 5): the day reset (before the pending-stop resend, I7), the frozen level, one attempt per day across both
// episodes, the arm / spend / cancel / fill transitions, the entry life counted in RTH 5-minute closes after the first send.
static partial class Program
{
	static void Day()
	{
		var d = new _Ps03Day();
		Check(d.Roll(new DateTime(2024, 6, 4)) && !d.Roll(new DateTime(2024, 6, 4)), "day: Roll is true once per trading day");
		Check(!d.LevelRead && !d.HasLevel && !d.Used && !d.Pending && !d.Up.Active && !d.Down.Active, "day: a new day starts with no level, no attempt, no episodes");
		Check(d.Episode(-1) == d.Up && d.Episode(+1) == d.Down && d.Up.Side == -1 && d.Down.Side == +1, "day: the upside episode is the short side, the downside the long side");
		d.SetLevel(Vah, Val, Poc);
		Check(d.LevelRead && d.HasLevel && Near(d.Vah, Vah) && Near(d.Val, Val) && Near(d.Poc, Poc), "day: the prior VAH / VAL / POC are frozen for the day");
		var n = new _Ps03Day(); n.Roll(new DateTime(2024, 6, 4)); n.NoLevel();
		Check(n.LevelRead && !n.HasLevel, "day: a warmup / prior-crosses-roll level skips the day once");

		// Episodes live within the day: a new day clears both episodes and both awaitInside flags.
		d.Up.Bar(T(9, 40), 5012, 5009, 5011, Vah, Val, D, 1, 2); d.Up.Bar(T(9, 45), 5012, 5010.5, 5011, Vah, Val, D, 1, 2);
		d.Down.Bar(T(9, 50), 4995, 4989, 4991, Vah, Val, D, 1, 2);
		Check(d.Up.AwaitInside && d.Down.Active, "day: an accepted upside episode and an active downside one");

		// The arm uses the attempt; the entry life counts new RTH 5-minute closes after the first send only.
		d.FiveMinuteClose();
		Check(d.BarsSinceSend == 0, "day: 5-minute closes before the arm do not count");
		d.Arm(-1, 5004.75, 5012.25, 5012, 5000, 4990.25);
		Check(d.Used && d.Pending && d.Side == -1 && Near(d.Trigger, 5004.75) && Near(d.Stop, 5012.25) && Near(d.Extreme, 5012) && Near(d.T1, 5000) && Near(d.Final, 4990.25) && d.BarsSinceSend == 0,
			"day: Arm uses the attempt and freezes trigger, stop, poke extreme, T1 and final");
		d.FiveMinuteClose();
		Check(d.BarsSinceSend == 1 && !_Ps03Rules.Expired(d.BarsSinceSend, 2), "day: one 5-minute close after the send, not expired (EntryValidBars 2)");
		d.FiveMinuteClose();
		Check(d.BarsSinceSend == 2 && _Ps03Rules.Expired(d.BarsSinceSend, 2), "day: expired on the second 5-minute close after the send");
		d.Cancel();
		Check(!d.Pending && d.Used, "day: a cancelled or expired stop does not give the attempt back");
		d.FiveMinuteClose();
		Check(d.BarsSinceSend == 2, "day: no counting once the stop is no longer pending");

		// One attempt per day across both episodes (locked item 7): the downside episode cannot arm after the upside used the attempt.
		Check(d.Used && d.Down.Active, "day: the other episode is still tracked but the day's attempt is used (attempt-used)");

		// Day reset before the pending-stop resend (I7): a stop pending from the prior day is gone on the new day's first bar.
		var p = new _Ps03Day(); p.Roll(new DateTime(2024, 6, 4)); p.SetLevel(Vah, Val, Poc);
		p.Arm(+1, 4995.25, 4987.75, 4988, 5000, 5009.75);
		Check(p.Pending, "day: a stop pending at the end of the day");
		Check(p.Roll(new DateTime(2024, 6, 5)) && !p.Pending && !p.Used && p.Side == 0 && double.IsNaN(p.Trigger) && !p.LevelRead, "day: the next trading day clears the pending stop, the attempt and the level before any resend");

		// Spend (side-off, gate, trigger-passed, no-target, stop-beyond-entry at the arm) uses the attempt without a resting stop.
		var s = new _Ps03Day(); s.Roll(new DateTime(2024, 6, 4));
		s.Spend();
		Check(s.Used && !s.Pending, "day: Spend uses the attempt (side-off consumes it, I6)");
		// Filled.
		var f = new _Ps03Day(); f.Roll(new DateTime(2024, 6, 4)); f.Arm(-1, 5004.75, 5012.25, 5012, 5000, 4990.25); f.Filled();
		Check(f.Used && !f.Pending, "day: a fill ends the pending state; the attempt stays used");
		// The opening block keeps the attempt: nothing is spent until a gate / arm path runs.
		var o = new _Ps03Day(); o.Roll(new DateTime(2024, 6, 4));
		Check(_Ps03Rules.OpeningBlock(Et(9, 40)) && !o.Used, "day: a signal on a bar closing before 09:45 leaves the attempt unused (the episode continues)");
		// Clear (StartCalc) also forgets the day key so the first bar of a new run rolls.
		f.Clear();
		Check(f.Day == DateTime.MinValue && f.Roll(new DateTime(2024, 6, 4)), "day: Clear resets the day key (a re-run rolls on its first bar)");
	}
}
