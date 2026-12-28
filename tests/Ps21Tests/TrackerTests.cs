using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps21Tracker (spec 32 section 3, Rev 1.1 B1 / G10a / G10b, Rev 1.2 B2 / R1 / R2): registration, the incremental naked update, the post-RTH buffer
// replay, pruning, the roll exclusion, (sessionKey, levelKind) keys, the candidates, the nearest level and the passive touch use.
static partial class Program
{
	static double E { get { return _Ps21Rules.Eps(Tick); } }

	static void Tracker()
	{
		// Registration: three levels naked and unused; price <= 0 is not registered; keys must rise.
		var t = new _Ps21Tracker();
		Check(t.Register(100, 1, 5000, 5010, 4990, E) && t.ProfileCount == 1 && t.LevelCount == 3 && t.LastSessionKey == 100, "register: POC, VAH and VAL of a completed profile, sessionKey = e.endBar");
		_Ps21Level poc = t.Find(100, EPs21Kind.Poc);
		Check(poc != null && poc.Naked && !poc.Used && Near(poc.Price, 5000) && t.Find(100, EPs21Kind.Vah).Naked && t.Find(100, EPs21Kind.Val).Naked, "register: every level starts naked and unused");
		Check(!t.Register(100, 1, 5000, 5010, 4990, E) && !t.Register(90, 1, 5000, 5010, 4990, E) && t.ProfileCount == 1, "register: a sessionKey at or below the last registered one is ignored");
		Check(t.Register(200, 101, 5100, 0, -1, E) && t.Find(200, EPs21Kind.Vah) == null && t.Find(200, EPs21Kind.Val) == null && t.Find(200, EPs21Kind.Poc) != null, "register: levels with price <= 0 are not registered");

		// Naked update: a closed bar trading the price clears it; a bar beside it does not.
		var u = new _Ps21Tracker();
		u.Register(100, 1, 5000, 5010, 4990, E);
		u.UpdateNaked(5005, 5001, E);
		Check(u.Find(100, EPs21Kind.Poc).Naked && u.Find(100, EPs21Kind.Vah).Naked, "naked: a bar 5001-5005 trades neither 5000 nor 5010");
		u.UpdateNaked(5001, 4999.75, E);
		Check(!u.Find(100, EPs21Kind.Poc).Naked && u.Find(100, EPs21Kind.Val).Naked, "naked: a bar 4999.75-5001 trades the POC: no longer naked");
		// A level traded long ago (beyond any MaxBarsBack) stays traded: the state is incremental, no history is read back.
		var m = new _Ps21Tracker();
		m.Register(100, 1, 5000, 5010, 4990, E);
		m.UpdateNaked(5000.5, 4999.5, E);
		for (int i = 0; i < 30000; i++) m.UpdateNaked(5030 + (i % 7), 5020, E);
		Check(!m.Find(100, EPs21Kind.Poc).Naked && m.Find(100, EPs21Kind.Val).Naked, "naked: a POC traded 30,000 bars ago (beyond MaxBarsBack) is not naked (incremental tracking, no IsLevelNaked)");
		// Traded while in a position: the update runs on every closed bar regardless of the position (the tracker has no position input).
		var ip = new _Ps21Tracker();
		ip.Register(100, 1, 5000, 5010, 4990, E);
		ip.UpdateNaked(5011, 5009, E);
		Check(!ip.Find(100, EPs21Kind.Vah).Naked, "naked: a VAH traded while a position is open is not naked");
		// Exact touch with floating-point rounding (R1): a GC level built as k x tick.
		var gc = new _Ps21Tracker();
		gc.Register(10, 1, 20003 * 0.1, 20010 * 0.1, 19990 * 0.1, _Ps21Rules.Eps(0.1));
		gc.UpdateNaked(2002.0, 2000.3, _Ps21Rules.Eps(0.1));
		Check(!gc.Find(10, EPs21Kind.Poc).Naked && gc.Find(10, EPs21Kind.Val).Naked, "naked: a GC low exactly at a k x tick POC trades it (eps)");

		// Post-RTH buffer (B2): bars between e.endBar (16:00 ET) and the 18:01 ET registration are replayed; bars at or before e.endBar are not.
		var b = new _Ps21Tracker();
		b.PushBar(100, 5011, 5009);                       // the profile's own last bar (16:00 ET) trades the VAH: never tested
		for (int bar = 101; bar <= 220; bar++) b.PushBar(bar, bar == 150 ? 5000.5 : 5004, bar == 150 ? 4999.5 : 5002);   // 16:01-18:00 ET; bar 150 (16:50 ET) trades the POC
		b.PushBar(221, 5003, 5002);                       // 18:01 ET: the registration bar
		Check(b.BufferCount == 122, "buffer: 122 closed Data1 bars since the last registration");
		b.Register(100, 1, 5000, 5010, 4990, E);
		Check(!b.Find(100, EPs21Kind.Poc).Naked, "buffer: a POC traded between 16:00 and 18:00 ET, before the 18:01 ET registration, is not naked (replay)");
		Check(b.Find(100, EPs21Kind.Vah).Naked, "buffer: the completion bar itself (barNo == e.endBar) is never tested");
		Check(b.BufferCount == 121, "buffer: bars with barNo <= e.endBar are dropped after the replay (" + b.BufferCount + ")");
		// The next day's registration drops every bar at or before its e.endBar.
		for (int bar = 222; bar <= 1600; bar++) b.PushBar(bar, 5004, 5002);
		Check(b.BufferCount == _Ps21Tracker.BufferCapacity, "buffer: capped at 400 bars (the oldest are lost)");
		b.Register(1500, 400, 5003, 5004, 5002, E);
		Check(b.BufferCount == 100 && !b.Find(1500, EPs21Kind.Poc).Naked, "buffer: the replay covers bars 1501-1600 only; the rest are dropped (" + b.BufferCount + ")");
		// Overflow: a trading bar older than 400 buffered bars is lost (above the longest normal 16:00-18:00 ET gap).
		var o = new _Ps21Tracker();
		o.PushBar(11, 5000.5, 4999.5);
		for (int bar = 12; bar <= 411; bar++) o.PushBar(bar, 5004, 5002);
		o.Register(10, 1, 5000, 5010, 4990, E);
		Check(o.Find(10, EPs21Kind.Poc).Naked, "buffer: after 400 newer bars the oldest buffered bar is lost (documented overflow)");

		// Reset (R2): Clear empties the levels, the naked flags, the used keys, the buffer and the last-registered marker.
		var c = new _Ps21Tracker();
		c.PushBar(5, 1, 1); c.Register(4, 1, 5000, 5010, 4990, E); c.Find(4, EPs21Kind.Poc).Used = true; c.PushBar(6, 1, 1);
		c.Clear();
		Check(c.ProfileCount == 0 && c.LevelCount == 0 && c.BufferCount == 0 && c.LastSessionKey == 0, "reset: Clear empties the tracked list, the used keys, the buffer and the marker");
		Check(c.Register(4, 1, 5000, 5010, 4990, E) && !c.Find(4, EPs21Kind.Poc).Used && c.Find(4, EPs21Kind.Poc).Naked, "reset: the same profile registers again naked and unused after a recalculation");

		// Pruning past MaxAgeSessions: the oldest profiles go with their used keys; Age counts completed non-partial sessions (1 = newest).
		var p = new _Ps21Tracker();
		for (int k = 1; k <= 25; k++) p.Register(k * 1000, k * 1000 - 400, 5000 + k, 5010 + k, 4990 + k, E);
		p.Find(6000, EPs21Kind.Poc).Used = true;
		List<int> gone = p.Prune(20);
		Check(gone.Count == 5 && gone[0] == 1000 && gone[4] == 5000 && p.ProfileCount == 20, "prune: 25 profiles at MaxAgeSessions 20 drop the 5 oldest");
		Check(p.Age(25000) == 1 && p.Age(6000) == 20 && p.Age(5000) == 0, "age: the newest profile is 1, the oldest kept is 20, a pruned one is not tracked");
		Check(p.Find(6000, EPs21Kind.Poc).Used, "prune: a kept profile keeps its used key");
		p.Prune(5);
		Check(p.ProfileCount == 5 && p.Find(6000, EPs21Kind.Poc) == null && p.Candidates(false).Count == 5, "prune: MaxAgeSessions 5 keeps the 5 newest; the used key of a pruned profile is gone");

		// Roll exclusion (sections 3 / 7): a profile with e.crossesRoll || profileCrossesRoll(e) gives no level; it still counts toward the age.
		var r = new _Ps21Tracker();
		r.Register(100, 1, 5000, 5010, 4990, E); r.Register(200, 101, 5100, 5110, 5090, E);
		Check(r.Exclude(100) && !r.Exclude(100) && !r.Exclude(999), "roll: Exclude drops a tracked profile once");
		Check(r.Candidates(false).Count == 1 && r.Candidates(false)[0].SessionKey == 200 && r.Find(100, EPs21Kind.Poc) == null && r.Age(100) == 2 && r.ActiveKeys().Count == 1 && r.ActiveKeys()[0] == 200,
			"roll: an excluded profile gives no candidate and no used key but still counts toward the age");

		// Keys (G10b): two profiles with the same POC price are kept apart by (sessionKey, levelKind).
		var k2 = new _Ps21Tracker();
		k2.Register(100, 1, 5000, 5010, 4990, E); k2.Register(200, 101, 5000, 5020, 4980, E);
		k2.Find(100, EPs21Kind.Poc).Used = true;
		List<_Ps21Level> kc = k2.Candidates(false);
		Check(kc.Count == 1 && kc[0].SessionKey == 200 && !k2.Find(200, EPs21Kind.Poc).Used, "keys: the same POC price on two profiles; using one leaves the other (no raw-price key)");

		// Candidates (section 4 step 3): LevelSet, naked, unused; order newest first, then Poc, Vah, Val.
		var cs = new _Ps21Tracker();
		cs.Register(100, 1, 5000, 5010, 4990, E); cs.Register(200, 101, 5100, 5110, 5090, E);
		List<_Ps21Level> pocs = cs.Candidates(false), edges = cs.Candidates(true);
		Check(pocs.Count == 2 && pocs[0].SessionKey == 200 && pocs[0].Kind == EPs21Kind.Poc && pocs[1].Kind == EPs21Kind.Poc, "candidates: LevelSet Poc gives the POCs, newest first");
		Check(edges.Count == 4 && edges[0].Kind == EPs21Kind.Vah && edges[1].Kind == EPs21Kind.Val && edges[0].SessionKey == 200 && edges[2].SessionKey == 100, "candidates: LevelSet ValueEdges gives VAH then VAL per profile, newest first");
		cs.Find(200, EPs21Kind.Poc).Used = true; cs.UpdateNaked(5000.25, 4999.75, E);
		Check(cs.Candidates(false).Count == 0, "candidates: a used level and a traded (not naked) level are not candidates");

		// Nearest (section 4 step 3, section 14 item 2): nearest to the previous close; ties -> the newer profile, then Poc, Vah, Val; equal -> skipped.
		var n = new _Ps21Tracker();
		n.Register(100, 1, 5007, 5020, 4980, E); n.Register(200, 101, 5000, 5030, 4970, E);
		Check(_Ps21Tracker.Nearest(n.Candidates(false), 5003).SessionKey == 200, "nearest: 5000 (3 away) beats 5007 (4 away)");
		Check(_Ps21Tracker.Nearest(n.Candidates(false), 5003.5).SessionKey == 200, "nearest: a tie (3.5 away each side) goes to the newer profile");
		Check(_Ps21Tracker.Nearest(n.Candidates(false), 5000).SessionKey == 100, "nearest: a level equal to the previous close has no side and is skipped");
		var nt = new _Ps21Tracker();
		nt.Register(100, 1, 5000, 5010, 4990, E);
		Check(_Ps21Tracker.Nearest(nt.Candidates(true), 5000).Kind == EPs21Kind.Vah, "nearest: VAH and VAL equally far go to VAH (Poc, Vah, Val order)");
		Check(_Ps21Tracker.Nearest(new List<_Ps21Level>(), 5000) == null && _Ps21Tracker.Nearest(null, 5000) == null, "nearest: no candidate -> null (no-level)");
		Check(_Ps21Rules.SideOf(5003, 5000) == 1 && _Ps21Rules.SideOf(4996, 5000) == -1, "approach side: from above = long (support), from below = short (resistance)");

		// Passive touch use (G10a): while busy, every candidate whose touch rule holds is used for good; NaN deltas mark none.
		var pu = new _Ps21Tracker();
		pu.Register(100, 1, 5000, 5010, 4990, E); pu.Register(200, 101, 5020, 5030, 5010.5, E);
		var used = new List<_Ps21Level>();
		Check(pu.PassiveUse(false, 5003, 5004, 5000.5, double.NaN, 0.5, E, used) == 0 && used.Count == 0 && !pu.Find(100, EPs21Kind.Poc).Used, "passive: ATR5 warm-up (NaN delta) marks nothing");
		Check(pu.PassiveUse(false, 5003, 5004, 5000.5, 0.5, 0.5, E, used) == 1 && used.Count == 1 && pu.Find(100, EPs21Kind.Poc).Used && !pu.Find(200, EPs21Kind.Poc).Used, "passive: a touch while in a position marks that level used (touch-while-busy)");
		Check(pu.Find(100, EPs21Kind.Poc).Naked, "passive: a touch within delta that does not trade the level leaves it naked but used");
		Check(_Ps21Tracker.Nearest(pu.Candidates(false), 5003).SessionKey == 200, "passive: a level used while busy is never a later first touch");
		Check(pu.PassiveUse(false, 5025, 5026, 5020.75, 0.5, 0.5, E, used) == 0 && !pu.Find(200, EPs21Kind.Poc).Used, "passive: a candidate one tick outside delta is not used");
		Check(pu.PassiveUse(false, 5025, 5026, 5020.5, 0.5, 0.5, E, used) == 1 && pu.Find(200, EPs21Kind.Poc).Used, "passive: Low exactly at lv + delta uses the level (touch while another touch is pending)");
	}
}
