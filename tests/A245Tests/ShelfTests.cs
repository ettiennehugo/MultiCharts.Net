using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 24 section 4 steps 2-4 and 10, section 14 items 1-3 and 6: the shelf list (filled, roll, per-side rows, extreme tails), the nearest pick, the per-shelf used set.
static partial class Program
{
	static A245Profile Prof(int startBar, double low, double high, bool crossesRoll, params double[] runs)
	{
		var p = new A245Profile { StartBar = startBar, Low = low, High = high, Vah = high - 2, Val = low + 2, CrossesRoll = crossesRoll };
		for (int i = 0; i + 1 < runs.Length; i += 2) p.Runs.Add(new[] { runs[i], runs[i + 1] });
		return p;
	}

	static void Shelves()
	{
		// Newest first. Profile 0 (yesterday) traded 4990-5000; profile 1 (two sessions ago) left a shelf 5010-5012 (9 rows) and one 4980-4981.75 (8 rows);
		// profile 2 left a shelf 4994-4995 (5 rows) that yesterday traded through (filled by a later session).
		var profs = new List<A245Profile> { Prof(3000, 4990, 5000, false), Prof(2000, 4978, 5013, false, 5010, 5012, 4980, 4981.75), Prof(1000, 4990, 5005, false, 4994, 4995) };
		List<A245Shelf> sh = _A245Rules.BuildShelves(profs, 5, Tick, 5002, 4996);
		Check(sh.Count == 3, "shelves: every run of the profiles in the age window (" + sh.Count + ")");
		A245Shelf up = sh.Find(s => s.Lo == 5010), dn = sh.Find(s => s.Lo == 4980), old = sh.Find(s => s.Lo == 4994);
		Check(up != null && up.Rows == 9 && up.Age == 1 && !up.Filled && dn != null && dn.Rows == 8 && !dn.Filled, "shelves: rows lo..hi inclusive (9 and 8), age 1, unfilled");
		Check(old != null && old.Filled && old.Age == 2, "filled: a later completed session's range (4990-5000) traded inside the shelf");
		Check(_A245Rules.FilledByLater(4994, 4995, profs, 2) && !_A245Rules.FilledByLater(5010, 5012, profs, 1), "filled: only later sessions (lower index) count");

		// Filled by today's RTH range before the decision (I5), guarded by rthHigh > 0 and rthLow > 0 (N6).
		List<A245Shelf> today = _A245Rules.BuildShelves(profs, 5, Tick, 5010.5, 4996);
		Check(today.Find(s => s.Lo == 5010).Filled, "filled today: the snapshotted RTH high 5010.5 reached into the shelf before the decision");
		Check(_A245Rules.FilledToday(5010, 5012, 5012, 5011) && !_A245Rules.FilledToday(5010, 5012, 5009.75, 5000) && !_A245Rules.FilledToday(4980, 4982, 0, 0) && !_A245Rules.FilledToday(5010, 5012, 5011, 0), "filled today: overlap test, not before rthHigh / rthLow are set");

		// Section 3 B1: a profile whose profileCrossesRoll is true keeps its shelves in the list (SHELVES counts) but they are never candidates.
		var rolled = new List<A245Profile> { Prof(3000, 4990, 5000, false), Prof(2000, 4978, 5013, true, 5010, 5012) };
		List<A245Shelf> rs = _A245Rules.BuildShelves(rolled, 5, Tick, 5002, 4996);
		string why;
		Check(rs.Count == 1 && rs[0].CrossesRoll && _A245Rules.Pick(+1, rs, 5005, 4, 4, 0.5, 2.5, null, out why) == null && why == "no-shelf", "roll: a shelf across a splice is excluded");

		// Age window: ShelfAgeSessions 1 keeps only the newest profile's runs (sweep cell {1}).
		Check(_A245Rules.BuildShelves(profs, 1, Tick, 5002, 4996).Count == 0 && _A245Rules.BuildShelves(profs, 2, Tick, 5002, 4996).Count == 2, "age: ShelfAgeSessions 1 / 2 limit the sessions read");
		Check(_A245Rules.BuildShelves(new List<A245Profile>(), 5, Tick, 0, 0).Count == 0, "warmup: no completed profile, no shelf");

		// Extreme tails (I9): a run reaching the profile's high row is a shelf like any other.
		var tail = new List<A245Profile> { Prof(4000, 4990, 5013, false, 5010, 5013) };
		Check(_A245Rules.BuildShelves(tail, 5, Tick, 5002, 4996).Count == 1, "extreme tails: a run ending at the profile high is included");

		// Nearest near edge (section 14 item 3) with the distance band at ATR30 = 4 (2 to 10 points).
		var two = new List<A245Profile> { Prof(3000, 4990, 5000, false), Prof(2000, 4978, 5030, false, 5010, 5012, 5006, 5007) };
		List<A245Shelf> tw = _A245Rules.BuildShelves(two, 5, Tick, 5002, 4996);
		A245Shelf pick = _A245Rules.Pick(+1, tw, 5003, 4, 4, 0.5, 2.5, null, out why);
		Check(pick != null && pick.Lo == 5006 && why == null, "nearest: of two shelves above, the near edge closest to the close (5006 over 5010)");
		Check(_A245Rules.Pick(-1, tw, 5003, 4, 4, 0.5, 2.5, null, out why) == null && why == "no-shelf", "side: shelves above are not short candidates");
		// Distance: the 5006 shelf is 1 point away at close 5005 (< 0.5 x ATR30 = 2) so the 5010 shelf (5 points) is chosen.
		pick = _A245Rules.Pick(+1, tw, 5005, 4, 4, 0.5, 2.5, null, out why);
		Check(pick != null && pick.Lo == 5010, "distance: a shelf nearer than 0.5 x ATR30 is skipped, the next in band is taken");
		// Ties go to the older shelf.
		var tie = new List<A245Profile> { Prof(3000, 4990, 5000, false, 5006, 5007), Prof(2000, 4978, 5005, false, 5006, 5008) };
		pick = _A245Rules.Pick(+1, _A245Rules.BuildShelves(tie, 5, Tick, 5002, 4996), 5003, 4, 4, 0.5, 2.5, null, out why);
		Check(pick != null && pick.Age == 1 && pick.StartBar == 2000, "nearest: a tie goes to the older shelf");

		// Per-side minimum rows (I1): a 5-row shelf is a long candidate with ShelfMinRowsLong 4 but not with 6; the short side reads its own minimum.
		var five = new List<A245Profile> { Prof(3000, 4990, 5000, false, 5006, 5007, 4994 - 5, 4995 - 5) };
		List<A245Shelf> fs = _A245Rules.BuildShelves(five, 5, Tick, 5002, 4996);
		Check(_A245Rules.Pick(+1, fs, 5003, 4, 4, 0.5, 2.5, null, out why) != null && _A245Rules.Pick(+1, fs, 5003, 4, 6, 0.5, 2.5, null, out why) == null, "rows: ShelfMinRowsLong applies to longs");
		Check(_A245Rules.Pick(-1, fs, 4996, 4, 4, 0.5, 2.5, null, out why) != null && _A245Rules.Pick(-1, fs, 4996, 4, 6, 0.5, 2.5, null, out why) == null, "rows: ShelfMinRowsShort applies to shorts (short mirror, shelf below)");

		// Decision close inside an unfilled shelf: inside-shelf.
		var ins = new List<A245Profile> { Prof(3000, 4990, 5000, false, 5006, 5008) };
		Check(_A245Rules.Pick(+1, _A245Rules.BuildShelves(ins, 5, Tick, 0, 0), 5007, 4, 4, 0.5, 2.5, null, out why) == null && why == "inside-shelf", "inside-shelf: a decision close inside [lo, hi] makes the shelf unusable for that bar");
		Check(_A245Rules.Placement(5006, 5008, 5006) == 0 && _A245Rules.Placement(5006, 5008, 5005.75) == 1 && _A245Rules.Placement(5006, 5008, 5008.25) == -1, "placement: edges count as inside; above = long, below = short");
		Check(_A245Rules.Near(+1, 5006, 5008) == 5006 && _A245Rules.Far(+1, 5006, 5008) == 5008 && _A245Rules.Near(-1, 4992, 4994) == 4994 && _A245Rules.Far(-1, 4992, 4994) == 4992, "edges: E_n is the edge nearer the close, E_f the other");

		// One trade per shelf (section 14 item 6): a used shelf drops out; the second shelf is still available the same day.
		var used = new A245UsedSet();
		pick = _A245Rules.Pick(+1, tw, 5003, 4, 4, 0.5, 2.5, used, out why);
		used.Use(pick);
		A245Shelf second = _A245Rules.Pick(+1, tw, 5003, 4, 4, 0.5, 2.5, used, out why);
		Check(pick.Lo == 5006 && second != null && second.Lo == 5010, "one trade per shelf: after the 5006 shelf is used, the 5010 shelf can still trade the same day");
		// A skipped signal does not use the shelf: Use is only called after the entry is sent, so picking again returns the same shelf.
		var none = new A245UsedSet();
		A245Shelf p1 = _A245Rules.Pick(+1, tw, 5003, 4, 4, 0.5, 2.5, none, out why), p2 = _A245Rules.Pick(+1, tw, 5003, 4, 4, 0.5, 2.5, none, out why);
		Check(p1.Key == p2.Key && none.Count == 0, "skipped signal: without a sent entry the same shelf signals again on a later decision bar");

		// Identity across days (I8): startBar + lo + hi. The next day the profile list shifts (age 1 -> 2) but the key is the same, so the used shelf stays used.
		var nextDay = new List<A245Profile> { Prof(4000, 4985, 4995, false), Prof(3000, 4990, 5000, false), Prof(2000, 4978, 5030, false, 5010, 5012, 5006, 5007) };
		List<A245Shelf> nd = _A245Rules.BuildShelves(nextDay, 5, Tick, 4996, 4990);
		A245Shelf again = _A245Rules.Pick(+1, nd, 5001, 4, 4, 0.5, 2.5, used, out why);
		Check(nd.Find(s => s.Lo == 5006).Age == 2 && again != null && again.Lo == 5010 && _A245Rules.Key(2000, 5006, 5007, Tick) == pick.Key, "identity: the used 5006 shelf stays used the next day (age 2, same key)");
		Check(_A245Rules.Key(2000, 5006, 5007, Tick) != _A245Rules.Key(2001, 5006, 5007, Tick) && _A245Rules.Key(2000, 5006, 5007, Tick) != _A245Rules.Key(2000, 5006, 5007.25, Tick), "identity: a different startBar or edge is a different shelf");
		// Prune: once the shelf's session leaves the age window, its key is dropped.
		used.Prune(new HashSet<int> { 4000, 3000 });
		Check(used.Count == 0, "used set: keys whose session left the ShelfAgeSessions window are dropped");
		used.Use(pick); used.Prune(new HashSet<int> { 2000 });
		Check(used.Count == 1 && used.Contains(pick.Key), "used set: keys inside the window stay");
	}
}
