using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps10Day (spec 27 section 4 steps 1, 2, 7; section 5 pending lifecycle) and a composition of the real rules in the strategy's order: the IB POC on the
// 10:30 bar, the first qualifying HL only, HLs that fail a test do not use the attempt, side-off and the arm skips use it, one attempt per day, the day reset
// before the pending resend, hl-broken, expiry, the same-bar fill-and-stop.
static partial class Program
{
	/// <summary>A test double of the strategy's flat-path decisions, built only from _Ps10Rules and _Ps10Day (the MC wiring is checked in SourceTests).</summary>
	sealed class Sim
	{
		public readonly _Ps10Day DayState = new _Ps10Day();
		public bool LongAllowed = true, ShortAllowed = true, GateBlocked, Armed, GxArmed;
		public int Q = 2, StartHhmm = 1100;
		public double MigLong = 3.0, MigShort = 3.0, FloorTicks = 14;
		public bool UsePoc;
		public readonly List<string> Log = new List<string>();

		public void NewBar(DateTime day) { if (DayState.Roll(day)) { if (Armed && GxArmed) GxArmed = false; Armed = false; } }
		public void Ib(double poc) { DayState.SetIb(_Ps10Rules.ProfileUsable(poc, poc + 5, poc - 5) ? poc : double.NaN); }

		/// <summary>Mirrors offerPivot + armStop. Returns the skip key or "armed"; null = not evaluated (wrong label, outside the window, no IB).</summary>
		public string Offer(int side, bool isHigh, EPs10PivotLabel label, TimeSpan confirmEt, bool rth, double price, double devPoc, double devVah, double devVal, double atr,
			double confHigh, double confLow, bool confFound, double d1Close, double rthHigh, double rthLow, double ib)
		{
			if (!_Ps10Rules.PivotMatches(side, isHigh, label)) return null;
			if (!_Ps10Rules.InWindow(rth, confirmEt, StartHhmm)) return null;
			if (!DayState.HasIb) return null;
			if (DayState.Used) return L("attempt-used");
			if (!_Ps10Rules.ProfileUsable(devPoc, devVah, devVal)) return L("no-profile");
			if (double.IsNaN(atr) || !(atr > 0)) return L("warmup");
			if (!_Ps10Rules.Migrated(side, devPoc, DayState.IbPoc, side > 0 ? MigLong : MigShort, atr)) return L("no-migration");
			double delta = _Ps10Rules.Delta(2, 0.10, atr, Tick);
			if (!_Ps10Rules.AtLevel(price, _Ps10Rules.Level(side, UsePoc, devPoc, devVah, devVal), delta)) return L("not-at-level");
			if (!confFound) return L("no-confirm-bar");
			double trig = _Ps10Rules.Trigger(side, confHigh, confLow, Tick);
			double stop = _Ps10Rules.StructuralStop(side, devVal, devVah, price, 1, Tick);
			double target = _Ps10Rules.Target(side, rthHigh, rthLow, ib, 0.5);
			if (_Ps10Rules.SideOff(side, LongAllowed, ShortAllowed)) { DayState.Spend(side); return L("side-off"); }
			if (GateBlocked) { DayState.Spend(side); return L("gate"); }
			if (_Ps10Rules.TriggerPassed(side, d1Close, trig)) { DayState.Spend(side); return L("trigger-passed"); }
			if (!_Ps10Rules.TargetOk(side, target, trig, Tick)) { DayState.Spend(side); return L("no-target"); }
			if (!_Ps10Rules.StopValid(side, trig, stop, Tick)) { DayState.Spend(side); return L("stop-beyond-entry"); }
			DayState.Arm(side, price, trig, stop, target, 2);
			if (Q < 1) { DayState.Cancel(); return L("size-0"); }
			Armed = true; GxArmed = true;
			return L("armed");
		}

		/// <summary>Mirrors CalcBar's fill check and pendingBar: returns the cancel key, "fill-stop", "resend" or null when nothing is pending.</summary>
		public string Pending(bool new5, double c5)
		{
			if (Armed && !GxArmed) { Armed = false; DayState.Cancel(); return L("fill-stop"); }
			if (!DayState.Pending) return null;
			if (new5)
			{
				DayState.FiveMinuteClose();
				if (_Ps10Rules.HlBroken(DayState.Side, c5, DayState.Pivot)) return Cancel("hl-broken");
				if (_Ps10Rules.Expired(DayState.BarsSinceSend, DayState.ValidBars)) return Cancel("expired");
			}
			if (GateBlocked) return Cancel("gate");
			return L("resend");
		}

		string Cancel(string key) { DayState.Cancel(); Armed = false; GxArmed = false; return L(key); }
		string L(string key) { Log.Add(key); return key; }
	}

	static readonly DateTime D1 = new DateTime(2024, 6, 4), D2 = new DateTime(2024, 6, 5);

	/// <summary>A base long day: IB POC 5000, ATR5 5 (need 15), dev POC 5015 / VAH 5020 / VAL 5005, HL 5020 at the VAH, confirming bar 5020-5024, rthHigh 5030, IB 20.</summary>
	static string OfferL(Sim s, double devPoc = 5015, double price = 5020, int hh = 11, int mm = 5, double d1Close = 5023, bool found = true)
	{
		return s.Offer(+1, false, EPs10PivotLabel.HL, Et(hh, mm), true, price, devPoc, devPoc + 5, devPoc - 10, 5, 5024, 5020, found, d1Close, 5030, 4990, 20);
	}

	static string OfferS(Sim s, double devPoc = 4985, double price = 4980, double d1Close = 4977)
	{
		return s.Offer(-1, true, EPs10PivotLabel.LH, Et(11, 5), true, price, devPoc, devPoc + 10, devPoc - 5, 5, 4980, 4976, true, d1Close, 5010, 4970, 20);
	}

	static void Day()
	{
		var d = new _Ps10Day();
		Check(d.Roll(D1) && !d.Roll(D1), "day: Roll is true once per trading day");
		Check(!d.HasIb && !d.Used && !d.Pending, "day: fresh state, no IB POC yet");
		d.SetIb(double.NaN);
		Check(d.IbRead && !d.HasIb, "day: an unusable IB-end profile means no setup today (no-ib-poc)");
		d.Roll(D2); d.SetIb(5000);
		Check(d.HasIb && Near(d.IbPoc, 5000), "day: the IB-end POC is stored");
		d.FiveMinuteClose();
		Check(d.BarsSinceSend == 0, "day: 5-minute closes count only while a stop is pending");
		d.Arm(+1, 5020, 5024.25, 5019.75, 5040, 2);
		Check(d.Used && d.Pending && d.Side == 1 && Near(d.Trigger, 5024.25) && d.BarsSinceSend == 0, "day: Arm uses the attempt and starts the entry life");
		d.FiveMinuteClose(); d.FiveMinuteClose();
		Check(d.BarsSinceSend == 2 && _Ps10Rules.Expired(d.BarsSinceSend, d.ValidBars), "day: the stop expires after EntryValidBars (2) new 5-minute closes");
		d.Cancel();
		Check(d.Used && !d.Pending, "day: a cancelled stop does not give the attempt back");
		d.Roll(D1.AddDays(2));
		Check(!d.Used && !d.Pending && !d.HasIb && double.IsNaN(d.Trigger), "day reset: the IB POC, the attempt and the pending stop are cleared at the new trading day");
		d.Spend(-1);
		Check(d.Used && !d.Pending && d.Side == -1, "day: Spend uses the attempt without a resting stop");

		// Composition: the first qualifying HL only; failures do not use the attempt.
		var s = new Sim(); s.NewBar(D1);
		Check(OfferL(s) == null, "setup: no evaluation before the IB-end POC is read (10:30 bar)");
		s.Ib(5000);
		Check(OfferL(s, hh: 11, mm: 0) == null, "setup: a HL confirmed at 11:00 is outside the window");
		Check(OfferL(s, devPoc: 5012) == "no-migration" && !s.DayState.Used, "setup: no-migration does not use the attempt");
		Check(OfferL(s, price: 5023) == "not-at-level" && !s.DayState.Used, "setup: not-at-level does not use the attempt (a later HL may qualify)");
		Check(OfferL(s, found: false) == "no-confirm-bar" && !s.DayState.Used, "setup: no-confirm-bar does not use the attempt");
		Check(OfferL(s) == "armed" && s.DayState.Pending && Near(s.DayState.Trigger, 5024.25), "setup: the first qualifying HL arms the buy-stop 1 tick above the confirming bar");
		Check(Near(s.DayState.Stop, 5019.75), "setup: the stop is the nearer of dev VAL - 1 tick (5004.75) and HL - 1 tick (5019.75)");
		Check(Near(s.DayState.Target, 5040), "setup: the target is rthHigh 5030 + 0.5 x IB 20, frozen at the arm");
		Check(OfferL(s) == "attempt-used", "setup: a later qualifying HL logs attempt-used (one attempt per day)");
		Check(OfferS(s) == "attempt-used", "setup: the attempt is shared by both sides");
		s.NewBar(D2);
		Check(!s.DayState.Pending && !s.Armed && !s.GxArmed && s.Pending(true, 5000) == null, "day reset before the resend: a stop pending from the previous day is disarmed and never resent on the new day");
		s.Ib(5000);
		Check(OfferL(s) == "armed", "setup: the next trading day has a fresh attempt");

		// Migration not latched across pivots of one day.
		var nl = new Sim(); nl.NewBar(D1); nl.Ib(5000);
		Check(OfferL(nl, devPoc: 5016, price: 5010) == "not-at-level" && OfferL(nl, devPoc: 5012, price: 5017) == "no-migration", "migration not latched: migrated at the first HL, fell back by the second -> no-migration");

		// EntryLevel Poc.
		var pc = new Sim { UsePoc = true }; pc.NewBar(D1); pc.Ib(5000);
		Check(OfferL(pc, price: 5020) == "not-at-level" && OfferL(pc, price: 5015.5) == "armed", "EntryLevel Poc: the HL is tested against the developing POC");

		// side-off consumes the attempt, so LongOnly is the long subset of Both.
		var so = new Sim { LongAllowed = false }; so.NewBar(D1); so.Ib(5000);
		Check(OfferL(so) == "side-off" && so.DayState.Used && OfferS(so) == "attempt-used", "side-off (ShortOnly) uses the day's attempt: a later short is attempt-used (I6)");
		var lo = new Sim { ShortAllowed = false }; lo.NewBar(D1); lo.Ib(5000);
		Check(OfferS(lo) == "side-off" && OfferL(lo) == "attempt-used", "LongOnly: a blocked short first still ends the day, exactly as Both would have traded the short");

		// Arm skips use the attempt.
		var tp = new Sim(); tp.NewBar(D1); tp.Ib(5000);
		Check(OfferL(tp, d1Close: 5024.25) == "trigger-passed" && tp.DayState.Used && !tp.DayState.Pending, "trigger-passed: a Data1 close at the trigger (confirmTime one bar late) uses the attempt, no stop");
		var tp2 = new Sim(); tp2.NewBar(D1); tp2.Ib(5000);
		Check(OfferL(tp2, d1Close: 5024) == "armed", "trigger-passed: a close one tick below the trigger arms");
		var g = new Sim { GateBlocked = true }; g.NewBar(D1); g.Ib(5000);
		Check(OfferL(g) == "gate" && g.DayState.Used, "a gate at the arm (roll / blackout / news / cut-off) uses the attempt");
		var nt = new Sim(); nt.NewBar(D1); nt.Ib(5000);
		Check(nt.Offer(+1, false, EPs10PivotLabel.HL, Et(11, 5), true, 5020, 5015, 5020, 5005, 5, 5024, 5020, true, 5023, 5014, 4990, 20) == "no-target" && nt.DayState.Used,
			"no-target: rthHigh 5014 + 0.5 x 20 = 5024 is not 1 tick above the trigger 5024.25 (attempt used)");
		var sb = new Sim(); sb.NewBar(D1); sb.Ib(5000);
		Check(sb.Offer(+1, false, EPs10PivotLabel.HL, Et(11, 5), true, 5024.5, 5015, 5024.5, 5005, 5, 5024, 5020, true, 5023, 5030, 4990, 20) == "stop-beyond-entry" && sb.DayState.Used,
			"stop-beyond-entry: a HL above the confirming bar puts the stop at the trigger (attempt used)");
		var z = new Sim { Q = 0 }; z.NewBar(D1); z.Ib(5000);
		Check(OfferL(z) == "size-0" && z.DayState.Used && !z.DayState.Pending && !z.Armed, "size-0 at the arm uses the attempt; no stop is sent");

		// Pending lifecycle: expiry after 2 new 5-minute closes, hl-broken, fill-and-stop on the same bar, a gate on a resend bar.
		var ex = new Sim(); ex.NewBar(D1); ex.Ib(5000); OfferL(ex);
		Check(ex.Pending(false, 0) == "resend" && ex.Pending(true, 5022) == "resend" && ex.Pending(false, 0) == "resend" && ex.Pending(true, 5022) == "expired" && !ex.GxArmed,
			"pending: re-sent on every Data1 bar, expired on the second new 5-minute close, GX disarmed");
		var hb = new Sim(); hb.NewBar(D1); hb.Ib(5000); OfferL(hb);
		Check(hb.Pending(true, 5019.75) == "hl-broken" && !hb.DayState.Pending && !hb.GxArmed && hb.DayState.Used, "pending: a 5-minute close below the HL cancels (hl-broken), GX disarmed, attempt used");
		var fs = new Sim(); fs.NewBar(D1); fs.Ib(5000); OfferL(fs);
		fs.GxArmed = false;   // the stop filled and GX stopped it out on the same bar
		Check(fs.Pending(false, 0) == "fill-stop" && !fs.Armed && fs.DayState.Used && OfferL(fs) == "attempt-used", "same-bar fill and stop (armed && !GxArmed while flat): the attempt is used, nothing re-arms");
		var gb = new Sim(); gb.NewBar(D1); gb.Ib(5000); OfferL(gb); gb.GateBlocked = true;
		Check(gb.Pending(false, 0) == "gate" && !gb.GxArmed, "pending: a blocking gate on a resend bar cancels and disarms GX");

		// Short mirror.
		var sh = new Sim(); sh.NewBar(D1); sh.Ib(5000);
		Check(OfferS(sh) == "armed" && Near(sh.DayState.Trigger, 4975.75) && Near(sh.DayState.Stop, 4980.25) && Near(sh.DayState.Target, 4960), "S mirror: sell-stop 1 tick below the confirming bar, stop LH + 1 tick, target rthLow - 0.5 x IB");
		Check(sh.Pending(true, 4980.25) == "hl-broken", "S mirror: a 5-minute close above the LH cancels");
		var sm = new Sim(); sm.NewBar(D1); sm.Ib(5000);
		Check(OfferS(sm, devPoc: 4986) == "no-migration" && OfferS(sm, d1Close: 4975.75) == "trigger-passed", "S mirror: no-migration (14 < 15) and trigger-passed at or below the trigger");
	}
}
