using System;
using PowerLanguage.Function;

// Spec 07 section 4 step 9 (locked 2026-12-26): AttemptScope PerSetup (default) vs PerSession.
static partial class Program
{
	static void Attempts()
	{
		var a = new _Ps25Attempts();
		DateTime d1 = new DateTime(2024, 6, 3), d2 = new DateTime(2024, 6, 4);
		DateTime t1 = new DateTime(2024, 6, 3, 10, 0, 0), t2 = new DateTime(2024, 6, 3, 11, 30, 0);
		const int vah = 30, val = 31, poc = 29;
		// PerSetup.
		Check(a.Blocked(false, +1, vah, t1, d1) == null, "PerSetup: a new setup may arm");
		a.Spend(+1, vah, t1, d1);
		Check(a.Blocked(false, +1, vah, t1, d1) != null, "PerSetup: the same trigger (side, rail, trigger time) is not re-armed after its attempt");
		Check(a.Blocked(false, +1, vah, t2, d1) == null, "PerSetup: a new trigger on a later bar starts a new setup the same day");
		Check(a.Blocked(false, -1, val, t1, d1) == null, "PerSetup: the other side's setup is its own record");
		Check(a.Blocked(false, +1, poc, t1, d1) == null, "PerSetup: a different event-rail kind is its own record");
		Check(a.Blocked(false, +1, vah, t1, d2) != null, "PerSetup: the record is not reset by a new trading day");
		// PerSession on the same tracker state: d1's attempt is used.
		var b = new _Ps25Attempts();
		Check(b.Blocked(true, +1, vah, t1, d1) == null, "PerSession: the first setup of the day may arm");
		b.Spend(+1, vah, t1, d1);
		Check(b.Blocked(true, +1, vah, t2, d1) != null, "PerSession: a later long setup the same session is attempt-used");
		Check(b.Blocked(true, -1, val, t2, d1) != null, "PerSession: a short setup the same session is attempt-used (both sides together)");
		Check(b.Blocked(true, -1, val, t2, d2) == null, "PerSession: the flag resets on the next trading day");
		b.Spend(-1, val, t2, d2);
		Check(b.Blocked(true, +1, vah, new DateTime(2024, 6, 4, 13, 0, 0), d2) != null, "PerSession: the second day's attempt is used after its spend");
		Check(b.Blocked(false, +1, vah, new DateTime(2024, 6, 4, 13, 0, 0), d2) == null, "PerSetup ignores the session flag (a new trigger may arm)");
		a.Reset();
		Check(a.Blocked(false, +1, vah, t1, d1) == null && a.SpentSetups == 0, "Reset (StartCalc / recalc) clears the records");
		Check(_Ps25Attempts.Key(+1, vah, t1) != _Ps25Attempts.Key(-1, vah, t1) && _Ps25Attempts.Key(+1, vah, t1) == "L:30:20240603100000", "setup key = side : rail kind : trigger bar time");
	}
}
