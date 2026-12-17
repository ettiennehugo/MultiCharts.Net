using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PowerLanguage.Function;

// G0-F PR-F2 (spec g0-fib-mtf §9.1): the Gate-0 side of families 14 (Fib) and 15 (MtfConfluence).
// T-F07 (Gate-0 integration), T-F08, T-F09, T-F09b, T-F14, T-F17, T-F18, T-F19 and T-F20 (byte-identity vs the pre-G0-F engine).
static partial class Program
{
	static readonly string[] FibTypes7 = { "FIB_236", "FIB_382", "FIB_500", "FIB_618", "FIB_786", "FIB_X1272", "FIB_X1618" };
	static readonly string[] ConfTypes3 = { "CONF_MTF", "CONF_FIBFAM", "CONF_MTF_FAM" };

	static void FibGate0Tests()
	{
		FibG0ConfigTests();
		FibG0FeedTests();
		FibG0RegistrationTests();
		FibG0WitnessTests();
		FibG0VariantTableTests();
		FibG0DevEndTests();
		FibG0ByteIdentityTests();
	}

	// ---- deterministic fixture: weekday sessions, zigzag daily trend (period 60 sessions) plus intraday waves ----
	// Session i runs from 18:01 ET of the prior calendar day to its RTH end: 16:00, 13:00 on a half-day, 14:07 when the data
	// ends early. roll marks the first bar of session i in rollAt; the price jumps by gap there.
	sealed class FibFixture
	{
		public DateTime start = new DateTime(2023, 1, 2); public int sessions = 60, seed = 5; public double gap = 0;
		public HashSet<int> halfDays = new HashSet<int>(), cutDays = new HashSet<int>(), rollAt = new HashSet<int>();
		public HashSet<int> rollMidRth = new HashSet<int>();   // roll flagged on the 11:00 bar instead of the first bar
		public HashSet<int> rollFirstRth = new HashSet<int>();   // roll flagged on the first RTH bar (09:31)
		public readonly List<DateTime> days = new List<DateTime>();
		public static double Tri(int i) { int k = ((i % 60) + 60) % 60; return 4000 + 100.0 * (1 - Math.Abs(k - 30) / 30.0); }
		public List<Gate0Bar> Bars()
		{
			var r = new Random(seed); var res = new List<Gate0Bar>(); days.Clear();
			double px = Tri(0), shift = 0; var day = start; int idx = 0; long rthN = 0;
			while (idx < sessions)
			{
				if (day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday) { day = day.AddDays(1); continue; }
				days.Add(day);
				bool roll = rollAt.Contains(idx), rollMid = rollMidRth.Contains(idx); if (roll || rollMid || rollFirstRth.Contains(idx)) shift += gap;
				var end = day.AddHours(16); if (halfDays.Contains(idx)) end = day.AddHours(13); if (cutDays.Contains(idx)) end = day.AddHours(14).AddMinutes(7);
				var t0 = day.AddHours(-6).AddMinutes(1); int total = (int)(day.AddHours(16) - t0).TotalMinutes + 1, m = 0; bool first = true;
				for (var t = t0; t <= end; t = t.AddMinutes(1), m++)
				{
					// waves in RTH minutes (periods 900 / 1800 / 3000) give pivots on every τ and strength; overnight bars hold the level
					bool rth = FibRthBucket.IsRth(t.TimeOfDay); if (rth) rthN++;
					double f = (double)m / total, b = Tri(idx) + (Tri(idx + 1) - Tri(idx)) * f;
					double w = 20 * Math.Sin(2 * Math.PI * rthN / 900.0) + 30 * Math.Sin(2 * Math.PI * rthN / 1800.0 + 1) + 40 * Math.Sin(2 * Math.PI * rthN / 3000.0 + 2) + 1.5 * (r.NextDouble() - 0.5);
					double o = px, c = Math.Round((b + w + shift) * 4) / 4; px = c;
					bool rf = roll ? first : rollMid ? t == day.AddHours(11) : rollFirstRth.Contains(idx) && t == day.AddHours(9).AddMinutes(31);
					res.Add(new Gate0Bar(t, day, o, Math.Max(o, c) + 0.25, Math.Min(o, c) - 0.25, c, 50 + r.Next(200), rf)); first = false;
				}
				day = day.AddDays(1); idx++;
			}
			return res;
		}
	}

	static Gate0Engine FibEngine(int variant, EGate0Mode mode = EGate0Mode.EventStudy, List<string> journal = null, List<string> info = null, List<string> debug = null)
	{
		var e = new Gate0Engine { tick = 0.25, mode = mode, variant = variant, fibTie = EPivotTieRule.LeftInclusive, fibClass = "Future", root = "ES" };
		if (journal != null) e.journal = journal.Add; if (info != null) e.info = info.Add; if (debug != null) e.debug = debug.Add;
		return e;
	}
	static bool IsRthOpenBar(Gate0Bar b, ref DateTime lastOpenDay)
	{
		if (!FibRthBucket.IsRth(b.et.TimeOfDay) || b.day == lastOpenDay) return false;
		lastOpenDay = b.day; return true;
	}

	// ---- configuration, T-F09b, Holm constants, pre-registration ----
	static void FibG0ConfigTests()
	{
		Check(new Gate0Engine { tick = 0.25, mode = EGate0Mode.EventStudy, variant = 16 }.Configure() == "level-study Variant must be 0..15", "G0-F Variant 16 rejected: level-study Variant must be 0..15");
		Check((int)EGate0Family.Fib == 14 && (int)EGate0Family.MtfConfluence == 15 && (int)EGate0Family.SigmaMixture == 13, "G0-F EGate0Family appends Fib = 14, MtfConfluence = 15 (ordinals 0..13 unchanged)");
		Check(new Gate0Engine { tick = 0.25, mode = EGate0Mode.Canary, variant = 14 }.Configure() != null && new Gate0Engine { tick = 0.25, mode = EGate0Mode.Canary, variant = 15 }.Configure() != null,
			"G0-F Canary Variant 14/15 invalid (canary ranges unchanged)");
		string tieErr = new Gate0Engine { tick = 0.25, mode = EGate0Mode.EventStudy, variant = 14 }.Configure();
		Check(tieErr != null && tieErr.StartsWith("FIB: tie rule not set"), "G0-F Variant 14 without the host's tie rule is refused");
		// T-F09b
		foreach (int v in new[] { 14, 15 })
		{
			var e = FibEngine(v); e.rollArm = EGate0RollArm.BackAdjusted;
			Check(e.Configure() == "G0-c RollArm BackAdjusted is not available for Variant 14/15 (G0-F v1)" && e.BaShadow == null && e.Fib == null,
				"T-F09b BackAdjusted refused on Variant " + v + " with the §2.5 message; no shadow, no core");
		}
		{
			var jl = new List<string>(); var e = FibEngine(2, EGate0Mode.EventStudy, jl); e.rollArm = EGate0RollArm.BackAdjusted;
			Check(e.Configure() == null && e.BaShadow != null && e.BaShadow.Fib == null && e.Fib == null && e.FibAux == null && !jl.Any(x => x.StartsWith("G0F") || x.StartsWith("FIB")),
				"T-F09b Variant 2 BackAdjusted: the shadow m_ba and the parent allocate no Fib core, no fibAux, no G0F/FIB line");
			var fx = new FibFixture { sessions = 30, rollAt = new HashSet<int> { 15 }, gap = 20 };
			foreach (var b in fx.Bars()) e.Bar(b);
			e.Finish();
			Check(!e.BaResults.Any(g => g.type.StartsWith("FIB") || g.type.StartsWith("CONF")) && !jl.Any(x => x.Contains("FIB_") || x.Contains("CONF_")), "T-F09b no ~BA FIB/CONF rows");
		}
		// G0F PRE-REGISTERED line: after the shared line, only on 14/15
		foreach (int v in new[] { 14, 15 })
			foreach (var mode in new[] { EGate0Mode.EventStudy, EGate0Mode.ControlFL, EGate0Mode.ControlRT })
			{
				var jl = new List<string>(); var il = new List<string>(); var e = FibEngine(v, mode, jl, il);
				Check(e.Configure() == null && jl.Count == 2 && jl[0] == Gate0Engine.PreRegistration() && jl[1].StartsWith("G0F PRE-REGISTERED (spec g0-fib-mtf rev 1.5, prereg gate0-prereg-fib-mtf rev 1.5): ")
					&& jl[1].Contains("Holm G0-F m = 10 over FIB_236,FIB_382,FIB_500,FIB_618,FIB_786,FIB_X1272,FIB_X1618,CONF_MTF,CONF_FIBFAM,CONF_MTF_FAM (replaces the shared line's m = 36")
					&& e.Fib != null && (e.FibAux != null) == (mode == EGate0Mode.EventStudy),
					"G0-F Variant " + v + " " + mode + ": shared line, then the G0F PRE-REGISTERED line; core allocated; fibAux only in EventStudy");
				Check(il.Count == 1 && il[0].StartsWith("FIB CONFIG class=Future root=ES tick=0.25 tie=LeftInclusive tfs=15m,30m,60m,D pivot=20 ranges=3 strengths=20/40/80 look=8 minLegAtr=1.5 legPctl=0 legCalibN=50 ratios=R236|R382|R500|R618|R786|X1272|X1618 mode=Any tolAtr=0.3"),
					"G0-F Variant " + v + " " + mode + ": one FIB CONFIG Info line with the pre-registered constants");
			}
		{
			var jl = new List<string>(); var e = FibEngine(14, EGate0Mode.EventStudy, jl); e.Configure();
			Check(jl[1].Contains("report-only FIB_<ratio>@15m/@30m/@60m/@D (per tau) and FIB_<ratio>@S20/@S40/@S80"), "G0-F Variant 14 line names the per-tau and per-range report-only splits");
			var j15 = new List<string>(); var e15 = FibEngine(15, EGate0Mode.EventStudy, j15); e15.Configure();
			Check(j15[1].Contains("report-only CONF_NOFIB outside Holm") && j15[1].Contains("tol 0.3 x m_atr5"), "G0-F Variant 15 line names CONF_NOFIB and the 0.30 x m_atr5 tolerance");
		}
		for (int v = 0; v <= 13; v++)
		{
			var jl = new List<string>(); var il = new List<string>(); var e = new Gate0Engine { tick = 0.25, mode = EGate0Mode.EventStudy, variant = v, journal = jl.Add, info = il.Add, fibTie = EPivotTieRule.LeftInclusive };
			if (e.Configure() != null || jl.Count != 1 || il.Count != 0 || e.Fib != null || e.FibAux != null) { Check(false, "G0-F Variant " + v + ": no G0F line, nothing allocated"); goto next; }
		}
		Check(true, "G0-F Variants 0..13: one shared line, no G0F / FIB CONFIG line, no core or fibAux even with fibTie set");
		next:
		Check(Gate0Engine.G0fTypes.Length == 10 && Gate0Engine.AllTypes.Length == 36 && Gate0Engine.G0fTypes.Take(7).SequenceEqual(FibTypes7) && Gate0Engine.G0fTypes.Skip(7).SequenceEqual(ConfTypes3),
			"G0-F G0fTypes = 7 FIB + 3 CONF (m = 10); AllTypes unchanged (36)");
	}

	// ---- T-F07 (Gate-0 side): τ-bar counts per session, daily stamp, roll flush ----
	static void FibG0FeedTests()
	{
		var fx = new FibFixture { sessions = 8, halfDays = new HashSet<int> { 3 }, cutDays = new HashSet<int> { 5 } };
		var bars = fx.Bars();
		var e = FibEngine(14); e.Configure();
		var perDay = new Dictionary<DateTime, int[]>(); var stamps = new Dictionary<DateTime, DateTime>();
		DateTime prevDay = DateTime.MinValue; int[] prev = new int[4];
		foreach (var b in bars)
		{
			e.Bar(b);
			// the first bar of a new trading day closes the prior session: its daily τ-bar is fed on this bar
			if (b.day != prevDay && prevDay != DateTime.MinValue) stamps[prevDay] = e.FibLastDailyStamp;
			if (b.day != prevDay) prevDay = b.day;
			var now = new int[4]; for (int s = 0; s < 4; s++) now[s] = e.FibBars(s);
			int[] acc; if (!perDay.TryGetValue(b.day, out acc)) perDay[b.day] = acc = new int[4];
			for (int s = 0; s < 3; s++) acc[s] += now[s] - prev[s];
			prev = now;
		}
		// the 60m / 15m / 30m bars of session i are all fed by the end of session i, except a bucket still open at a cut (closed on the next day's first bar)
		var d = fx.days;
		Check(perDay[d[1]][0] == 26 && perDay[d[1]][1] == 13 && perDay[d[1]][2] == 7, "T-F07 normal day: 26 x 15m, 13 x 30m, 7 x 60m RTH-anchored τ-bars (" + string.Join("/", perDay[d[1]]) + ")");
		Check(perDay[d[3]][2] == 3 && perDay[d[4]][2] == 8 && perDay[d[3]][0] == 14 && perDay[d[3]][1] == 7,
			"T-F07 half-day (13:00): 4 x 60m (the open 12:30-13:00 bucket closes at the session close, on the next bar), 14 x 15m, 7 x 30m (" + string.Join("/", perDay[d[3]]) + " next " + string.Join("/", perDay[d[4]]) + ")");
		Check(perDay[d[5]][2] + perDay[d[6]][2] == 5 + 7, "T-F07 data ending at 14:07: 5 x 60m for that session (the 13:30-14:30 bucket closes at the session close)");
		Check(stamps[d[1]] == d[1].AddHours(16) && stamps[d[3]] == d[3].AddHours(13) && stamps[d[5]] == d[5].AddHours(14).AddMinutes(7),
			"T-F07 daily τ-bar stamped with the last RTH bar's close time: 16:00, half-day 13:00, early end 14:07 (never the trading-day date)");
		Check(e.FibBars(3) == fx.sessions - 1, "T-F07 one daily τ-bar per closed session (the last session is still open)");
		Check(new Gate0Engine { tick = 0.25, mode = EGate0Mode.EventStudy, variant = 1 }.FibBars(2) == 0, "T-F07 no 60m bucket outside Variant 14/15");

		// roll on the 11:00 RTH bar: the open 10:30-11:30 bucket closes before the roll, then every range is cleared
		var fr = new FibFixture { sessions = 75, rollMidRth = new HashSet<int> { 60 }, gap = 30 };
		var rb = fr.Bars(); var er = FibEngine(14); er.Configure();
		bool flushed = false, cleared = false, spans = false, historyRestarted = false; int warm = 0; DateTime rollT = DateTime.MinValue;
		foreach (var b in rb)
		{
			int before = er.FibBars(2);
			er.Bar(b);
			if (b.roll)
			{
				rollT = b.et; flushed = er.FibBars(2) == before + 1;
				cleared = true; historyRestarted = true;
				for (int s = 0; s < 4; s++) for (int j = 1; j <= 3; j++) { FibSwingInfo si; if (er.Fib.Range(s, j, out si)) cleared = false; if (er.Fib.RangeHistoryCount(s, j) != 0) historyRestarted = false; }
			}
			else if (rollT != DateTime.MinValue)
				for (int s = 0; s < 4; s++) for (int j = 1; j <= 3; j++) { FibSwingInfo si; if (er.Fib.Range(s, j, out si)) { warm++; if (si.aTime < rollT) spans = true; } }
		}
		Check(flushed, "T-F07 roll flush: the open 60m bucket closes on the roll bar before the engines reset");
		Check(cleared && historyRestarted, "T-F09 roll reset: every range empty and leg histories restarted on the roll bar");
		Check(warm > 0 && !spans, "T-F09 after the roll new swings form again and none spans the splice (A after the roll bar) (warm " + warm + ", spans " + spans + ")");

		// ---- reading #4 (Analyst N-F check on #222): a mid-session roll skips that session's daily τ-bar ----
		{
			var fm = new FibFixture { sessions = 66, rollMidRth = new HashSet<int> { 60 }, rollFirstRth = new HashSet<int> { 63 }, gap = 30 };
			var bm = fm.Bars(); var il = new List<string>(); var em = FibEngine(14, EGate0Mode.EventStudy, null, il); em.Configure();
			var dailyAt = new Dictionary<DateTime, int>();   // daily bars fed, counted at the first bar of the following session
			DateTime pd = DateTime.MinValue; int last = 0;
			foreach (var b in bm)
			{
				em.Bar(b);
				if (b.day != pd) { if (pd != DateTime.MinValue) dailyAt[pd] = em.FibBars(3) - last; last = em.FibBars(3); pd = b.day; }
			}
			var dm = fm.days;
			Check(dailyAt[dm[59]] == 1 && dailyAt[dm[60]] == 0 && dailyAt[dm[61]] == 1 && dailyAt[dm[62]] == 1,
				"reading #4 mid-session roll (11:00): the roll session's daily τ-bar is not fed, the sessions before and after feed normally (" + dailyAt[dm[59]] + "/" + dailyAt[dm[60]] + "/" + dailyAt[dm[61]] + "/" + dailyAt[dm[62]] + ")");
			Check(dailyAt[dm[63]] == 1, "reading #4 roll on the first RTH bar (09:31): the session's daily τ-bar is fed normally");
			var skips = il.Where(x => x.StartsWith("FIB DAILY skip ")).ToList();
			Check(skips.Count == 1 && skips[0] == "FIB DAILY skip day=" + dm[60].ToString("yyyy-MM-dd") + " reason=mid-session roll (daily bar not fed)",
				"reading #4 one FIB DAILY skip Info line for the mid-session roll session only (" + string.Join(" | ", skips) + ")");
			var fe = new FibFixture { sessions = 66, rollAt = new HashSet<int> { 60 }, gap = 30 };
			var be = fe.Bars(); var ie = new List<string>(); var ee = FibEngine(15, EGate0Mode.EventStudy, null, ie); ee.Configure();
			DateTime pe = DateTime.MinValue; int le = 0; var dAt = new Dictionary<DateTime, int>();
			foreach (var b in be)
			{
				ee.Bar(b);
				if (b.day != pe) { if (pe != DateTime.MinValue) dAt[pe] = ee.FibBars(3) - le; le = ee.FibBars(3); pe = b.day; }
			}
			Check(dAt[fe.days[59]] == 1 && dAt[fe.days[60]] == 1 && !ie.Any(x => x.StartsWith("FIB DAILY skip")),
				"reading #4 roll at the session start (before the first RTH bar): the roll session's daily τ-bar is fed normally, no skip line");
		}
	}

	// ---- T-F08: as-of rule, daily D -> D+1 (across a weekend and a half-day), age, MaxAge, keys ----
	static void FibG0RegistrationTests()
	{
		// find the session whose close confirms the first daily set, then place it on a Friday half-day
		int k = -1;
		{
			var fx = new FibFixture { sessions = 90 }; var bars = fx.Bars(); var e = FibEngine(14); e.Configure();
			foreach (var b in bars) { e.Bar(b); FibSwingInfo s; if (k < 0 && e.Fib.Range(Gate0Engine.FibSlotD, 1, out s)) k = fx.days.IndexOf(s.createdTime.Date); }
		}
		Check(k > 40, "T-F08 fixture: a daily swing set forms (confirming session " + k + ")");
		if (k <= 40) return;
		var st = new DateTime(2023, 1, 2); while (true) { var f0 = new FibFixture { start = st, sessions = k + 1 }; f0.Bars(); if (f0.days[k].DayOfWeek == DayOfWeek.Friday) break; st = st.AddDays(1); }
		var fxd = new FibFixture { start = st, sessions = k + 32, halfDays = new HashSet<int> { k } };
		var bd = fxd.Bars(); var jl = new List<string>(); var ed = FibEngine(14, EGate0Mode.EventStudy, jl); ed.Configure();
		DateTime lastOpen = DateTime.MinValue; long dailyId = -1; DateTime dailyCreated = DateTime.MinValue;
		var firstSeen = new Dictionary<long, DateTime>(); bool asOf = true, ageOk = true, dailyEarly = false; int opens = 0, over15 = 0;
		var regByDay = new Dictionary<DateTime, List<Gate0Engine.FibCand>>();
		foreach (var b in bd)
		{
			ed.Bar(b);
			FibSwingInfo s; if (dailyId < 0 && ed.Fib.Range(Gate0Engine.FibSlotD, 1, out s)) { dailyId = s.rangeId; dailyCreated = s.createdTime; }
			if (!IsRthOpenBar(b, ref lastOpen)) continue;
			opens++;
			var lv = ed.FibLastLevels; regByDay[b.day] = lv;
			int openIdx = fxd.days.IndexOf(b.day);
			foreach (var c in lv)
			{
				FibSwingInfo si; ed.Fib.Range(c.slot, 1, out si);
				if (!firstSeen.ContainsKey(c.rangeId)) firstSeen[c.rangeId] = b.day;
				if (c.age < 1) ageOk = false;
				if (c.age > Gate0Engine.MaxAge) over15++;
			}
			foreach (var c in lv.Where(x => x.slot == Gate0Engine.FibSlotD && x.rangeId == dailyId))
			{
				if (b.day <= dailyCreated.Date) dailyEarly = true;
				if (c.age != openIdx - k) ageOk = false;
			}
		}
		Check(dailyId > 0 && dailyCreated == fxd.days[k].AddHours(13) && fxd.days[k].DayOfWeek == DayOfWeek.Friday, "T-F08 daily set confirmed at the Friday half-day close (createdTime 13:00 = the daily stamp)");
		DateTime fs; firstSeen.TryGetValue(dailyId, out fs);
		Check(fs == fxd.days[k + 1] && fs.DayOfWeek == DayOfWeek.Monday, "T-F08 the daily set is first registered at the open of D+1 (Monday, across the weekend), not at the open of D");
		Check(!dailyEarly, "T-F08 no daily level is registered at an open on or before its confirming session's close");
		var ev = ed.study.Events.Where(x => !x.control).ToList();
		var dl = regByDay[fxd.days[k + 1]].Where(x => x.slot == Gate0Engine.FibSlotD && x.rangeId == dailyId).ToList();
		Check(dl.Count == 7 && dl.All(x => x.age == 1), "T-F08 D+1: the 7 StandardExt levels of the daily set with age 1");
		Check(ageOk, "T-F08 age = sessions from the confirming session to the registering session (>= 1)");
		Check(over15 > 0 && ev.All(x => x.age >= 1 && x.age <= Gate0Engine.MaxAge) && !ev.Any(x => x.day == fxd.days[k + 16] && regByDay[x.day].Any(c => c.age > 15 && c.type == x.type && Near(c.price, x.price) && !regByDay[x.day].Any(c2 => c2.age <= 15 && c2.type == x.type && Near(c2.price, x.price)))),
			"T-F08 MaxAge: sets older than 15 sessions are seen (" + over15 + ") but never registered");
		Check(ev.Count > 0 && ev.All(x => x.key == x.type + "@" + x.price.ToString("R", CultureInfo.InvariantCulture) + "#" + x.key.Substring(x.key.IndexOf('#') + 1) && x.key.IndexOf('#') > 0),
			"T-F08 keys stay type@price#no");
		// as-of: every registered set was created strictly before its open bar (checked on all slots over a long run)
		var fa = new FibFixture { sessions = 70, seed = 9 }; var ba = fa.Bars(); var ea = FibEngine(14); ea.Configure(); lastOpen = DateTime.MinValue; int seen = 0;
		var created = new Dictionary<long, DateTime>();
		foreach (var b in ba)
		{
			ea.Bar(b);
			for (int s2 = 0; s2 < 4; s2++) for (int j = 1; j <= 3; j++) { FibSwingInfo si; if (ea.Fib.Range(s2, j, out si) && !created.ContainsKey(si.rangeId)) created[si.rangeId] = b.et; }
			if (!IsRthOpenBar(b, ref lastOpen)) continue;
			foreach (var c in ea.FibLastLevels) { seen++; DateTime ct; if (!created.TryGetValue(c.rangeId, out ct) || !(ct < b.et)) asOf = false; }
		}
		Check(asOf && seen > 0, "T-F08 registration uses only sets that existed before the RTH open bar (" + seen + " level-sessions over 4 timeframes)");
	}

	// ---- T-F14: witness list ----
	static void FibG0WitnessTests()
	{
		var fx = new FibFixture { sessions = 30, seed = 3 }; var bars = fx.Bars();
		var dbg = new List<string>();
		var e15 = FibEngine(15, EGate0Mode.EventStudy, null, null, dbg); e15.Configure();
		var e0 = new Gate0Engine { tick = 0.25, mode = EGate0Mode.EventStudy, variant = 0 }; e0.Configure();
		var allowed = new HashSet<string> { "POC", "VAH", "VAL", "NPOC", "WPOC", "WVAH", "WVAL", "CVAH", "CVAL", "HVN", "LVN", "VWAP", "VWAP+1", "VWAP-1", "AV_PH", "AV_PL", "AV_WK", "AV_MO", "AV_PC", "IBH", "IBL", "ONH", "ONL", "PDH", "PDL", "PDC" };
		DateTime lastOpen = DateTime.MinValue; int opens = 0; bool typesOk = true, matchV0 = true, pd = true; int nWit = 0;
		foreach (var b in bars)
		{
			// Variant 0's candidates as of the RTH open: read before the open bar is added (rthOpen runs before its VWAP / AVWAP adds)
			bool open = IsRthOpenBar(b, ref lastOpen);
			var c0raw = open ? e0.Candidates() : null;
			e15.Bar(b); e0.Bar(b);
			if (!open || fx.days.IndexOf(b.day) < 8) continue;
			opens++;
			var w = e15.FibWitnesses; nWit += w.Count;
			if (w.Any(x => !allowed.Contains(x.Key))) typesOk = false;
			if (!(w.Count(x => x.Key == "PDH") == 1 && w.Count(x => x.Key == "PDL") == 1 && w.Count(x => x.Key == "PDC") == 1)) pd = false;
			var h = e0.History[e0.History.Count - 1];
			if (!(w.Any(x => x.Key == "PDH" && Near(x.Value[0], h.rthH)) && w.Any(x => x.Key == "PDC" && Near(x.Value[0], h.rthC)))) pd = false;
			var a = w.Where(x => !x.Key.StartsWith("PD")).Select(x => x.Key + "@" + x.Value[0].ToString("R", CultureInfo.InvariantCulture)).ToList();
			var c0 = c0raw.Where(x => allowed.Contains(x.Key)).Select(x => x.Key + "@" + (Math.Round(x.Value[0] / 0.25) * 0.25).ToString("R", CultureInfo.InvariantCulture)).ToList();
			if (!a.SequenceEqual(c0)) matchV0 = false;
		}
		Check(opens > 10 && nWit > opens * 10, "T-F14 witness list built at every RTH open (" + nWit + " witnesses over " + opens + " opens)");
		Check(typesOk, "T-F14 only the listed witness types (no HCV arms, SP*, DV*, GMM*, SIG*)");
		Check(matchV0, "T-F14 witness list = the families 1..13 candidates of a Variant 0 run filtered to the witness types (built regardless of Variant)");
		Check(pd, "T-F14 PriorDay adds PDH / PDL / PDC from the prior RTH session");
		e15.Finish();
		Check(e15.study.Events.All(x => ConfTypes3.Contains(x.type)) && e15.study.Events.Any(), "T-F14 witnesses are never registered: Variant 15 registers only CONF types (" + string.Join(",", e15.study.Events.Select(x => x.type).Distinct()) + ")");
		Check(e15.FibAux.Events.All(x => x.type == "CONF_NOFIB"), "T-F14 the aux study of Variant 15 holds only CONF_NOFIB");
		Check(dbg.Any(x => x.StartsWith("FIB CONF n=") && x.Contains(" top: score=")), "G0-F FIB CONF n=... top: score=... tf=... fam=... Debug line after each clustering");
		Check(dbg.Count(x => x.StartsWith("FIB CONF skip reason=")) == 0, "G0-F no FIB CONF skip line while m_atr5 is usable at every registration");
		var cl = e15.FibClusters;
		Check(cl != null && cl.ClusterCount > 0, "G0-F Variant 15 clusters at the last open");
	}

	// ---- T-F18 / T-F19: per-variant table, duplicate rule, splits, Holm ----
	static void FibG0VariantTableTests()
	{
		var fx = new FibFixture { sessions = 90, seed = 11 }; var bars = fx.Bars();
		var runs = new Dictionary<string, Gate0Engine>(); var jls = new Dictionary<string, List<string>>(); var res = new Dictionary<string, List<Gate0Result>>();
		var dupOk = true; int dupGroups = 0;
		foreach (var cfg in new[] { "14E", "15E", "14F", "15F", "14R", "15R", "0E" })
		{
			int v = int.Parse(cfg.Substring(0, cfg.Length - 1)); var mode = cfg.EndsWith("E") ? EGate0Mode.EventStudy : cfg.EndsWith("F") ? EGate0Mode.ControlFL : EGate0Mode.ControlRT;
			var jl = new List<string>(); var e = FibEngine(v, mode, jl); e.Configure(); DateTime lastOpen = DateTime.MinValue;
			foreach (var b in bars)
			{
				e.Bar(b);
				if (cfg == "14E" && IsRthOpenBar(b, ref lastOpen) && b.day < Gate0Engine.DevEnd)
				{
					// §4.2 duplicates: one registration per (type, tick price), from the highest τ, then the largest strength
					var lv = e.FibLastLevels.Where(x => x.age >= 1 && x.age <= Gate0Engine.MaxAge).ToList();
					var reg = e.study.Events.Where(x => !x.control && x.day == b.day).ToList();
					foreach (var g in lv.GroupBy(x => x.type + "@" + x.price.ToString("R", CultureInfo.InvariantCulture)))
					{
						var best = g.OrderByDescending(x => x.slot).ThenByDescending(x => x.strength).First();
						var r = reg.Where(x => x.type + "@" + x.price.ToString("R", CultureInfo.InvariantCulture) == g.Key).ToList();
						if (g.Count() > 1) dupGroups++;
						if (r.Count != 1 || r[0].age != best.age || !Near(r[0].quality, best.quality)) dupOk = false;
					}
					if (reg.Count != lv.Select(x => x.type + "@" + x.price.ToString("R", CultureInfo.InvariantCulture)).Distinct().Count()) dupOk = false;
				}
			}
			res[cfg] = e.Finish(); runs[cfg] = e; jls[cfg] = jl;
		}
		Func<string, IEnumerable<string>> mainTypes = c => runs[c].study.Events.Select(x => x.type).Distinct();
		Check(mainTypes("14E").Any() && mainTypes("14E").All(t => FibTypes7.Contains(t)), "T-F18 Variant 14 EventStudy registers only the 7 FIB types (" + string.Join(",", mainTypes("14E")) + ")");
		Check(mainTypes("15E").Any() && mainTypes("15E").All(t => ConfTypes3.Contains(t)), "T-F18 Variant 15 EventStudy registers only CONF types (" + string.Join(",", mainTypes("15E")) + ")");
		Check(mainTypes("14F").Any() && mainTypes("14F").All(t => t.StartsWith("FL:") && FibTypes7.Contains(t.Substring(3))) && runs["14F"].FibAux == null, "T-F18 Variant 14 ControlFL: FL:FIB_* types, no aux");
		Check(mainTypes("15F").All(t => t.StartsWith("FL:CONF_")) && runs["15F"].FibAux == null, "T-F18 Variant 15 ControlFL: FL:CONF_* types, no aux");
		Check(mainTypes("14R").Any() && mainTypes("14R").All(t => t.StartsWith("RT:FIB_")) && mainTypes("15R").All(t => t.StartsWith("RT:CONF_")) && runs["14R"].FibAux == null, "T-F18 ControlRT: RT:FIB_* / RT:CONF_* types, no aux");
		Check(!mainTypes("0E").Any(t => t.Contains("FIB") || t.Contains("CONF")) && runs["0E"].Fib == null, "T-F18 Variant 0 keeps families 1..13 only (no FIB / CONF, no core)");
		Check(dupOk && dupGroups > 0, "T-F18 duplicate rule: one registration per type and tick price, the higher τ then the larger strength (" + dupGroups + " duplicate groups)");
		var aux14 = runs["14E"].FibAux.Events.Select(x => x.type).Distinct().ToList();
		bool splitTf = aux14.Any(t => t.EndsWith("@15m")) && aux14.Any(t => t.EndsWith("@30m")) && aux14.Any(t => t.EndsWith("@60m"));
		bool splitS = aux14.Any(t => t.EndsWith("@S20")) && aux14.Any(t => t.EndsWith("@S40"));
		Check(splitTf && splitS && aux14.All(t => FibTypes7.Any(f => t.StartsWith(f + "@")) && (t.EndsWith("@15m") || t.EndsWith("@30m") || t.EndsWith("@60m") || t.EndsWith("@D") || t.EndsWith("@S20") || t.EndsWith("@S40") || t.EndsWith("@S80"))),
			"T-F18 Variant 14 aux: per-τ FIB_<ratio>@15m/@30m/@60m/@D and per-range FIB_<ratio>@S20/@S40/@S80 splits only (" + string.Join(",", aux14.Select(t => t.Substring(t.IndexOf('@'))).Distinct()) + ")");
		{
			// per-τ split is not merged: on some session the aux holds more FIB@τ levels than the main study holds FIB levels
			var e = runs["14E"]; bool more = e.FibAux.Events.Where(x => !x.control && x.type.Contains("@") && !x.type.Contains("@S")).GroupBy(x => x.day)
				.Any(g => g.Count() > e.study.Events.Count(x => !x.control && x.day == g.Key));
			Check(more, "T-F18 per-τ split keeps the duplicates the main registration merged");
			var auxKeys = e.FibAux.Events.Where(x => !x.control).Select(x => int.Parse(x.key.Substring(x.key.IndexOf('#') + 1))).ToList();
			bool after = e.FibAux.Events.Where(x => !x.control).GroupBy(x => x.day).All(g => { var mx = e.study.Events.Where(y => !y.control && y.day == g.Key).Select(y => int.Parse(y.key.Substring(y.key.IndexOf('#') + 1))).DefaultIfEmpty(0).Max(); return g.All(x => int.Parse(x.key.Substring(x.key.IndexOf('#') + 1)) > mx); });
			Check(after, "T-F18 aux keys are numbered after the main candidates");
		}
		Check(runs["15E"].FibAux.Events.Any() && runs["15E"].FibAux.Events.All(x => x.type == "CONF_NOFIB"), "T-F18 Variant 15 aux: CONF_NOFIB only");
		// T-F19
		foreach (var c in new[] { "14E", "15E" })
		{
			var r = res[c]; var fin = r.Where(x => !double.IsNaN(x.p)).OrderBy(x => x.p).ToList();
			bool ok = fin.Count > 0 && Near(fin[0].pHolm, Math.Min(1, Math.Max(10, fin.Count) * fin[0].p), 1e-12);
			Check(ok && r.All(x => Gate0Engine.G0fTypes.Contains(x.type)), "T-F19 Variant " + c.Substring(0, 2) + ": Holm m = 10 over the G0-F types (" + fin.Count + " types with p)");
			var rep = runs[c].FibReport;
			Check(rep.Count > 0 && rep.All(x => double.IsNaN(x.pHolm) && x.verdict == "" && x.a2Verdict == "") && !r.Any(x => rep.Any(y => y.type == x.type)),
				"T-F19 Variant " + c.Substring(0, 2) + ": aux rows have pHolm NaN and no verdict, and are not in the result list");
			var jl = jls[c]; var repLines = jl.Where(x => x.StartsWith("G0F REPORT ")).ToList();
			Check(repLines.Count == rep.Count && repLines.All(x => !x.Contains("holm(") && !x.Contains("=>")) && !jl.Any(x => x.StartsWith("A2-33") && (x.Contains("@") || x.Contains("CONF_NOFIB"))) && !jl.Any(x => x.StartsWith("G0 type(") && (x.Contains("@") || x.Contains("CONF_NOFIB"))),
				"T-F19 Variant " + c.Substring(0, 2) + ": aux rows appear only as G0F REPORT lines (no Holm, no verdict), never as G0 / A2-33 lines");
			int lastG0 = jl.FindLastIndex(x => x.StartsWith("G0 type(")), firstRep = jl.FindIndex(x => x.StartsWith("G0F REPORT "));
			Check(firstRep > lastG0, "T-F19 Variant " + c.Substring(0, 2) + ": G0F REPORT lines follow the main rows");
		}
		{
			var e1 = new Gate0Engine { tick = 0.25, mode = EGate0Mode.EventStudy, variant = 1 }; e1.Configure();
			foreach (var b in bars) e1.Bar(b);
			var r = e1.Finish(); var fin = r.Where(x => !double.IsNaN(x.p)).OrderBy(x => x.p).ToList();
			Check(fin.Count > 0 && Near(fin[0].pHolm, Math.Min(1, 36 * fin[0].p), 1e-12) && e1.FibReport.Count == 0, "T-F19 Variant 1: Holm m = 36 (unchanged), no G0F REPORT");
		}
	}

	// ---- T-F17: DevEnd ----
	static void FibG0DevEndTests()
	{
		var fx = new FibFixture { start = new DateTime(2024, 10, 1), sessions = 80, seed = 13 }; var bars = fx.Bars();
		foreach (int v in new[] { 14, 15 })
		{
			var e = FibEngine(v); e.Configure(); foreach (var b in bars) e.Bar(b); e.Finish();
			Check(fx.days.Last() >= Gate0Engine.DevEnd && e.study.Events.Any() && e.study.Events.All(x => x.day < Gate0Engine.DevEnd) && e.FibAux.Events.Any() && e.FibAux.Events.All(x => x.day < Gate0Engine.DevEnd),
				"T-F17 Variant " + v + ": nothing registered on or after 2025-01-01 (main and aux) (last day " + fx.days.Last().ToString("yyyy-MM-dd") + ", main " + e.study.Events.Count + " aux " + e.FibAux.Events.Count + ", late " + e.study.Events.Count(x => x.day >= Gate0Engine.DevEnd) + ")");
		}
	}

	// ---- T-F20: byte-identity of Variants 0..13 (incl. BackAdjusted / Control runs) and every canary vs the pre-G0-F engine ----
	static string FibRunTranscript(Gate0Engine e, List<Gate0Bar> bars)
	{
		var sb = new StringBuilder();
		e.journal = x => sb.Append("J|").Append(x).Append('\n'); e.warn = x => sb.Append("W|").Append(x).Append('\n'); e.debug = x => sb.Append("D|").Append(x).Append('\n');
		e.error = x => sb.Append("E|").Append(x).Append('\n'); e.info = x => sb.Append("I|").Append(x).Append('\n');
		sb.Append("C|").Append(e.Configure()).Append('\n');
		foreach (var b in bars)
		{
			e.Bar(b);
			if (e.mode == EGate0Mode.Canary) { var i = e.intent; sb.Append("B|").Append(i.side).Append(i.entry).Append(i.entryPrice.ToString("R")).Append(i.stop.ToString("R")).Append(i.target.ToString("R")).Append(i.reverseStop.ToString("R")).Append(i.flatten).Append(i.tag).Append('\n'); }
		}
		foreach (var r in e.Finish()) sb.Append("R|").Append(r.Line()).Append('\n');
		foreach (var g in e.BaResults) sb.Append("G|").Append(g.Line()).Append('\n');
		if (e.mode != EGate0Mode.Canary) sb.Append(StudyCsv(e));
		return sb.ToString();
	}
#if G0BASE
	static string FibRunTranscriptBase(G0Base.Gate0Engine e, List<Gate0Bar> bars)
	{
		var sb = new StringBuilder();
		e.journal = x => sb.Append("J|").Append(x).Append('\n'); e.warn = x => sb.Append("W|").Append(x).Append('\n'); e.debug = x => sb.Append("D|").Append(x).Append('\n');
		e.error = x => sb.Append("E|").Append(x).Append('\n');
		sb.Append("C|").Append(e.Configure()).Append('\n');
		foreach (var b0 in bars)
		{
			var b = new G0Base.Gate0Bar(b0.et, b0.day, b0.o, b0.h, b0.l, b0.c, b0.v, b0.roll) { splice = b0.splice, spliceOffset = b0.spliceOffset };
			e.Bar(b);
			if (e.mode == G0Base.EGate0Mode.Canary) { var i = e.intent; sb.Append("B|").Append(i.side).Append(i.entry).Append(i.entryPrice.ToString("R")).Append(i.stop.ToString("R")).Append(i.target.ToString("R")).Append(i.reverseStop.ToString("R")).Append(i.flatten).Append(i.tag).Append('\n'); }
		}
		foreach (var r in e.Finish()) sb.Append("R|").Append(r.Line()).Append('\n');
		foreach (var g in e.BaResults) sb.Append("G|").Append(g.Line()).Append('\n');
		if (e.mode != G0Base.EGate0Mode.Canary) { var w = new System.IO.StringWriter(); e.study.WriteCsv(w); sb.Append(w.ToString()); }
		return sb.ToString();
	}
	static string FirstDiff(string a, string b)
	{
		var la = a.Split('\n'); var lb = b.Split('\n');
		for (int i = 0; i < Math.Max(la.Length, lb.Length); i++)
		{
			string x = i < la.Length ? la[i] : "<none>", y = i < lb.Length ? lb[i] : "<none>";
			if (x != y) return "line " + i + ": base [" + (x.Length > 160 ? x.Substring(0, 160) : x) + "] new [" + (y.Length > 160 ? y.Substring(0, 160) : y) + "]";
		}
		return "";
	}
#endif
	static void FibG0ByteIdentityTests()
	{
#if G0BASE
		var bars = G0cBars(21, new DateTime(2024, 11, 1), 64, new[] { 22 }, 31.5);
		Func<EGate0Mode, G0Base.EGate0Mode> bm = m => (G0Base.EGate0Mode)(int)m;
		var specs = new List<Tuple<EGate0Mode, int, bool>>();
		for (int v = 0; v <= 13; v++)
		{
			specs.Add(Tuple.Create(EGate0Mode.EventStudy, v, false)); specs.Add(Tuple.Create(EGate0Mode.EventStudy, v, true));
			specs.Add(Tuple.Create(EGate0Mode.ControlFL, v, false)); specs.Add(Tuple.Create(EGate0Mode.ControlRT, v, false));
		}
		for (int v = 0; v <= 8; v++) specs.Add(Tuple.Create(EGate0Mode.Canary, v, false));
		for (int v = 100; v <= 123; v++) specs.Add(Tuple.Create(EGate0Mode.Canary, v, false));
		for (int v = 130; v <= 133; v++) specs.Add(Tuple.Create(EGate0Mode.Canary, v, false));
		int same = 0; var bad = new List<string>(); bool anyG0f = false; long chars = 0;
		foreach (var sp in specs)
		{
			var en = new Gate0Engine { tick = 0.25, mode = sp.Item1, variant = sp.Item2, root = "ES", rollArm = sp.Item3 ? EGate0RollArm.BackAdjusted : EGate0RollArm.Reset, fibTie = EPivotTieRule.LeftInclusive };
			var eb = new G0Base.Gate0Engine { tick = 0.25, mode = bm(sp.Item1), variant = sp.Item2, root = "ES", rollArm = sp.Item3 ? G0Base.EGate0RollArm.BackAdjusted : G0Base.EGate0RollArm.Reset };
			string tb = FibRunTranscriptBase(eb, bars), tn = FibRunTranscript(en, bars);
			chars += tn.Length;
			if (tn.Contains("G0F") || tn.Contains("FIB ")) anyG0f = true;
			if (tb == tn) same++; else bad.Add(sp.Item1 + " " + sp.Item2 + (sp.Item3 ? " BA" : "") + " " + FirstDiff(tb, tn));
		}
		foreach (var x in bad.Take(5)) Console.WriteLine("  T-F20 diff: " + x);
		Check(bad.Count == 0 && same == specs.Count, "T-F20 byte-identity vs the pre-G0-F engine (" + G0Base.Gate0BaseInfo.Sha.Substring(0, 7) + "): " + same + "/" + specs.Count +
			" runs (Variants 0..13 EventStudy, BackAdjusted, ControlFL, ControlRT; canaries 0..8, 100..123, 130..133) give identical journals, results, G0C rows, study CSVs and canary intents (" + chars + " chars)");
		Check(!anyG0f, "T-F20 no G0F / FIB line on Variants 0..13 and the canaries");
#else
		Check(false, "T-F20 baseline unavailable: gen.sh could not extract the pre-G0-F _Gate0.Function.CS from git (needs the repo history)");
#endif
	}

}
