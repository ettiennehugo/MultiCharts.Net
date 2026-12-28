using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Vw06Day and _Vw06RthVwap with the host's setup and pending steps (offerPivot / armStop / pendingBar in the strategy) reduced to the rules (spec 31
// sections 3, 4, 5, 5a, 9): the snapshot alignment, the window, the RTH extreme, warmup / no-profile, the skew and pullback at the confirmation bar, the
// confirming bar, trigger-passed, side-off, the gates, no-target, stop-beyond-entry, size-0, the pending lifecycle (hl-broken, expiry, resend), the fill-bar
// stop-out, the one attempt per day and the day reset. Long and short are checked separately.
static partial class Program
{
	sealed class Sim
	{
		public readonly _Vw06Day D = new _Vw06Day();
		public readonly _Vw06RthVwap V = new _Vw06RthVwap();
		public readonly List<string> Log = new List<string>();
		public int SkewStart = 1100, ValidL = 2, ValidS = 2, Q = 1;
		public double SkewL = 0.5, SkewS = 0.5, PullL = 0.25, PullS = 0.25, StopL = 1.5, StopS = 1.5, FloorTicks = 14;
		public bool LongAllowed = true, ShortAllowed = true, Armed, GxArmed;
		public string Gate;
		public int Sends;
		public double Widened = double.NaN;
		public TimeSpan RthEnd = new TimeSpan(16, 0, 0);
		public DateTime Day = new DateTime(2024, 6, 4);

		public DateTime T(int hh, int mm) { return Day.Add(new TimeSpan(hh, mm, 0)); }
		string skip(string k) { Log.Add(k); return k; }

		/// <summary>The day reset (section 4 step 1): a pending stop is disarmed (exitDisarm while flat), the snapshots, attempt and accumulator are cleared.</summary>
		public void NewDay(DateTime day)
		{
			if (Armed && GxArmed) GxArmed = false;   // exitDisarm
			Armed = false;
			D.Roll(day); V.Reset(); Day = day;
		}

		/// <summary>A snapshot stored directly under bar time hh:mm (section 3 sample alignment).</summary>
		public void Snap(int hh, int mm, double vwap, double sigma, double devPoc) { D.Snap(T(hh, mm), new _Vw06Snap(vwap, sigma, devPoc)); }

		/// <summary>A closed Data1 bar through the accumulator; RTH bars after SkewStartHHMM store their snapshot (as accumulate()).</summary>
		public void Bar(int hh, int mm, double h, double l, double c, double v, double devPoc)
		{
			TimeSpan et = new TimeSpan(hh, mm, 0);
			if (!_Vw06Rules.RthValueBar(et, RthEnd)) return;
			V.Add(h, l, c, v);
			if (et <= _Vw06Rules.Hhmm(SkewStart)) return;
			D.Snap(T(hh, mm), new _Vw06Snap(V.Vwap, V.Sigma, devPoc));
		}

		/// <summary>offerPivot + armStop: returns the outcome key ("armed" when the stop is sent; "ignored" for no label / outside the window).</summary>
		public string Offer(bool isHigh, EVw06PivotLabel label, double price, DateTime extreme, DateTime confirm, double ch, double cl, double close1, int barK = 0)
		{
			int side = _Vw06Rules.PivotSide(isHigh, label);
			if (side == 0) return "ignored";
			if (confirm.Date != Day || !_Vw06Rules.InWindow(confirm.TimeOfDay, SkewStart, RthEnd)) return "ignored";
			if (D.Used) return skip("attempt-used");
			if (!_Vw06Rules.ExtremeInRth(extreme.Date == Day, extreme.TimeOfDay, RthEnd)) return skip("hl-outside-rth");
			_Vw06Snap s;
			if (!D.TryGetSnap(confirm, out s) || double.IsNaN(s.Vwap) || !(s.Sigma > 0)) return skip("warmup");
			if (!(s.DevPoc > 0)) return skip("no-profile");
			if (!_Vw06Rules.SkewOk(side, s.DevPoc, s.Vwap, s.Sigma, side > 0 ? SkewL : SkewS)) return skip("no-skew");
			if (!_Vw06Rules.PullbackOk(side, price, s.Vwap, s.Sigma, side > 0 ? PullL : PullS)) return skip("no-pullback");
			if (barK < 0 || barK > _Vw06Rules.ConfirmSearchBars) return skip("no-confirm-bar");
			double trigger = _Vw06Rules.Trigger(side, ch, cl, Tick), structural = _Vw06Rules.SigmaStop(side, s.Vwap, s.Sigma, side > 0 ? StopL : StopS), target = s.DevPoc;
			D.Plan(side, price, confirm, trigger, structural, target, _Vw06Rules.SkewSigmas(side, s.DevPoc, s.Vwap, s.Sigma));
			if (_Vw06Rules.TriggerPassed(side, close1, trigger)) { D.Spend(); return skip("trigger-passed"); }
			if (_Vw06Rules.SideOff(side, LongAllowed, ShortAllowed)) { D.Spend(); return skip("side-off"); }
			if (Gate != null) { D.Spend(); return skip(Gate); }
			if (!_Vw06Rules.TargetOk(side, target, trigger, Tick)) { D.Spend(); return skip("no-target"); }
			if (!_Vw06Rules.StopOk(side, trigger, structural, Tick)) { D.Spend(); return skip("stop-beyond-entry"); }
			Widened = _Vw06Rules.Widen(side, trigger, structural, FloorTicks * Tick);
			D.Arm();
			if (Q < 1) { D.Cancel(); return skip("size-0"); }
			Armed = true; GxArmed = true; Sends++;
			return "armed";
		}

		/// <summary>pendingBar: a closed Data1 bar while pending, with an optional new 5-minute close; returns the cancel key, "resend" or null when not pending.</summary>
		public string Pending(bool new5, double close5)
		{
			if (!D.Pending) return null;
			int side = D.Side, valid = side > 0 ? ValidL : ValidS;
			if (new5)
			{
				D.FiveMinuteClose();
				if (_Vw06Rules.HlBroken(side, close5, D.Pivot)) return cancel("hl-broken");
			}
			if (_Vw06Rules.Expired(D.BarsSinceSend, valid)) return cancel("expired");
			if (_Vw06Rules.SideOff(side, LongAllowed, ShortAllowed)) return cancel("side-off");
			if (Gate != null) return cancel(Gate);
			if (Q < 1) return cancel("size-0");
			Sends++;
			return "resend";
		}

		string cancel(string k) { D.Cancel(); Armed = false; if (GxArmed) GxArmed = false; return skip(k); }

		/// <summary>The fill check while flat: armed && !GxArmed = filled and stopped on the fill bar; the attempt is used.</summary>
		public bool FillCheck() { if (Armed && !GxArmed) { Armed = false; D.Cancel(); return true; } return false; }
	}

	// Long base: VWAP 5000, sigma 4, dev POC 5004 (skew 1 sigma), HL 4998 (<= 4999), confirming bar 4998-4999.5 -> trigger 4999.75, stop 4994, target 5004.
	// Short mirror: dev POC 4996, LH 5002 (>= 5001), confirming bar 5000.5-5002 -> trigger 5000.25, stop 5006, target 4996.
	static double Poc(int side) { return side > 0 ? 5004 : 4996; }
	static double Piv(int side) { return side > 0 ? 4998 : 5002; }
	static double Ch(int side) { return side > 0 ? 4999.5 : 5002; }
	static double Cl(int side) { return side > 0 ? 4998 : 5000.5; }
	static double Close1(int side) { return side > 0 ? 4999.25 : 5000.75; }

	static Sim Base(int side, int hh = 11, int mm = 5)
	{
		var s = new Sim();
		s.NewDay(s.Day);
		s.Snap(hh, mm, 5000, 4, Poc(side));
		return s;
	}

	static string OfferBase(Sim s, int side, int hh = 11, int mm = 5, double close1 = double.NaN, int barK = 0)
	{
		return s.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, Piv(side), s.T(hh, mm).AddMinutes(-5), s.T(hh, mm), Ch(side), Cl(side), double.IsNaN(close1) ? Close1(side) : close1, barK);
	}

	static void Day()
	{
		// Sample alignment (section 3, VW-03 I3): the accumulator excludes the 09:30 bar; the snapshot read is the one stored under the confirmation bar's time.
		var al = new Sim();
		al.NewDay(al.Day);
		al.Bar(9, 30, 5100, 5090, 5095, 100000, 5000);   // excluded (ET close 09:30)
		al.Bar(9, 31, 5002, 4998, 5000, 100, 5000);
		Check(al.V.Count == 1 && Near(al.V.Vwap, 5000), "accumulator excludes the 09:30 bar (VWAP " + al.V.Vwap + ")");
		al.Bar(11, 0, 5006, 5002, 5004, 100, 5003);      // at SkewStart: accumulated, no snapshot (window is strictly after)
		al.Bar(11, 5, 5010, 5006, 5008, 200, 5006);
		al.Bar(11, 6, 5030, 5026, 5028, 1000, 5020);
		_Vw06Snap s1105, s1106, s1100;
		bool g1105 = al.D.TryGetSnap(al.T(11, 5), out s1105), g1106 = al.D.TryGetSnap(al.T(11, 6), out s1106), g1100 = al.D.TryGetSnap(al.T(11, 0), out s1100);
		Check(g1105 && g1106 && !g1100, "snapshots after SkewStartHHMM only, keyed by Data1 bar time");
		Check(Near(s1105.Vwap, (5000.0 * 100 + 5004 * 100 + 5008 * 200) / 400) && Near(s1105.DevPoc, 5006) && !Near(s1105.Vwap, s1106.Vwap), "the 11:05 confirmation bar reads its own snapshot, not the later 11:06 bar's (VWAP " + s1105.Vwap + ")");
		al.Bar(16, 1, 5000, 4990, 4995, 100, 5000);
		Check(al.V.Count == 4, "bars after the RTH value end are not accumulated");

		foreach (int side in new[] { +1, -1 })
		{
			string kind = side > 0 ? "HL" : "LH";
			// The base arm.
			var a = Base(side);
			Check(OfferBase(a, side) == "armed" && a.D.Used && a.D.Pending && a.Sends == 1, S(side) + " base " + kind + " arms the stop and uses the attempt");
			Check(Near(a.D.Trigger, side > 0 ? 4999.75 : 5000.25) && Near(a.D.Stop, side > 0 ? 4994 : 5006) && Near(a.D.Target, Poc(side)) && Near(a.D.Skew, 1.0), S(side) + " trigger / stop / target / skew frozen at the arm");
			Check(Near(a.Widened, a.D.Stop), S(side) + " the 1.5 sigma stop is already beyond the 14-tick floor (unchanged)");

			// Window: confirmed at 11:00 rejected (not an attempt), at 11:05 accepted.
			var w = Base(side, 11, 0);
			Check(OfferBase(w, side, 11, 0) == "ignored" && !w.D.Used, S(side) + " a pivot confirmed at 11:00 is ignored, attempt kept");
			w.Snap(11, 5, 5000, 4, Poc(side));
			Check(OfferBase(w, side) == "armed", S(side) + " the next pivot confirmed at 11:05 arms");
			// A pivot confirmed on another day is ignored.
			var od = Base(side);
			Check(od.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, Piv(side), od.T(11, 0).AddDays(-1), od.T(11, 5).AddDays(-1), Ch(side), Cl(side), Close1(side)) == "ignored", S(side) + " a pivot confirmed on a prior day is ignored");

			// The label is required.
			var lb = Base(side);
			Check(lb.Offer(side < 0, EVw06PivotLabel.Other, Piv(side), lb.T(11, 0), lb.T(11, 5), Ch(side), Cl(side), Close1(side)) == "ignored" && !lb.D.Used, S(side) + " an " + (side > 0 ? "LL" : "HH") + " (no " + kind + " label) is ignored");

			// HL extreme outside the current RTH session: before 09:30, or a prior day -> hl-outside-rth, attempt kept; a later qualifying pivot arms.
			var ex = Base(side);
			Check(ex.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, Piv(side), ex.T(9, 30), ex.T(11, 5), Ch(side), Cl(side), Close1(side)) == "hl-outside-rth" && !ex.D.Used, S(side) + " extreme at 09:30 (not after the RTH open): hl-outside-rth, attempt kept");
			Check(ex.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, Piv(side), ex.T(15, 0).AddDays(-1), ex.T(11, 5), Ch(side), Cl(side), Close1(side)) == "hl-outside-rth" && !ex.D.Used, S(side) + " extreme on the prior day: hl-outside-rth, attempt kept");
			ex.Snap(11, 10, 5000, 4, Poc(side));
			Check(ex.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, Piv(side), ex.T(9, 35), ex.T(11, 10), Ch(side), Cl(side), Close1(side)) == "armed", S(side) + " a later " + kind + " whose extreme is in RTH (09:35) arms; its label may be relative to an overnight pivot (G8)");

			// warmup / no-profile do not use the attempt.
			var wu = new Sim(); wu.NewDay(wu.Day);
			Check(OfferBase(wu, side) == "warmup" && !wu.D.Used, S(side) + " no snapshot at the confirmation bar: warmup, attempt kept");
			wu.Snap(11, 5, 5000, 0, Poc(side));
			Check(OfferBase(wu, side) == "warmup", S(side) + " sigma 0 at the confirmation bar: warmup");
			wu.Snap(11, 5, 5000, 4, double.NaN);
			Check(OfferBase(wu, side) == "no-profile" && !wu.D.Used, S(side) + " no developing POC: no-profile, attempt kept");

			// Skew at the confirmation bar, exactly 0.5 sigma accepted, not latched.
			var sk = new Sim(); sk.NewDay(sk.Day);
			sk.Snap(11, 5, 5000, 4, 5000 + side * 2.0);
			Check(OfferBase(sk, side) == "armed", S(side) + " skew exactly 0.5 sigma at the confirmation bar arms");
			var nl = new Sim(); nl.NewDay(nl.Day);
			nl.Snap(11, 5, 5000, 4, 5000 + side * 1.75);
			Check(OfferBase(nl, side) == "no-skew" && !nl.D.Used, S(side) + " skew 0.4375 sigma: no-skew, attempt kept");
			nl.Snap(11, 10, 5000, 4, 5000 + side * 3.0);
			Check(OfferBase(nl, side, 11, 10) == "armed", S(side) + " a later pivot with the skew grown to 0.75 sigma arms (tested per pivot)");
			var lt = new Sim(); lt.NewDay(lt.Day);
			lt.Snap(11, 5, 5000, 4, 5000 + side * 4.0);
			lt.Snap(11, 10, 5000, 4, 5000 + side * 1.0);
			Check(lt.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, Piv(side), lt.T(11, 5), lt.T(11, 10), Ch(side), Cl(side), Close1(side)) == "no-skew", S(side) + " skew is not latched: a skew that held at 11:05 but not at the 11:10 confirmation is no-skew");

			// Pullback with the confirmation bar's VWAP / sigma, not the extreme bar's; exactly VWAP - 0.25 sigma accepted.
			var pb = new Sim(); pb.NewDay(pb.Day);
			pb.Snap(11, 5, 5010, 4, 5010 + side * 4.0);   // extreme bar: VWAP 5010 (the HL 4998 would pass by far)
			pb.Snap(11, 15, 4996, 4, 4996 + side * 4.0);   // confirmation bar: VWAP 4996
			double pivFail = 4996;   // long: 4996 > 4995 fails; short: 4996 < 4997 fails
			Check(pb.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, pivFail, pb.T(11, 5), pb.T(11, 15), pivFail + 1, pivFail - 1, pivFail) == "no-pullback" && !pb.D.Used,
				S(side) + " the pullback uses the confirmation bar's VWAP / sigma (11:15), not the extreme bar's (11:05): no-pullback, attempt kept");
			var px = new Sim(); px.NewDay(px.Day);
			px.Snap(11, 5, 5000, 4, Poc(side));
			Check(px.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, 5000 - side * 1.0, px.T(11, 0), px.T(11, 5), side > 0 ? 4999.5 : 5002, side > 0 ? 4998 : 5000.5, Close1(side)) == "armed", S(side) + " pullback exactly VWAP -/+ 0.25 sigma arms");

			// The confirming bar by p.confirmTime: k >= 1 still arms; not found -> no-confirm-bar, attempt kept.
			var ck = Base(side);
			Check(OfferBase(ck, side, 11, 5, double.NaN, 13) == "no-confirm-bar" && !ck.D.Used, S(side) + " no confirming bar within 12: no-confirm-bar, attempt kept");
			Check(OfferBase(ck, side, 11, 5, double.NaN, 3) == "armed", S(side) + " the confirming bar found at k = 3 arms");

			// trigger-passed on the current Data1 close (also with k >= 1): uses the attempt.
			var tp = Base(side);
			Check(OfferBase(tp, side, 11, 5, side > 0 ? 4999.75 : 5000.25, 2) == "trigger-passed" && tp.D.Used && !tp.D.Pending && tp.Sends == 0, S(side) + " Data1 close at the trigger (k = 2): trigger-passed, attempt used, nothing sent");
			tp.Snap(11, 10, 5000, 4, Poc(side));
			Check(OfferBase(tp, side, 11, 10) == "attempt-used", S(side) + " a later qualifying " + kind + " after trigger-passed: attempt-used");

			// side-off consumes the attempt.
			var so = Base(side);
			if (side > 0) so.LongAllowed = false; else so.ShortAllowed = false;
			Check(OfferBase(so, side) == "side-off" && so.D.Used && so.Sends == 0, S(side) + " side-off at the arm uses the day's attempt");
			// The other side shares the attempt.
			so.Snap(11, 10, 5000, 4, Poc(-side));
			Check(so.Offer(side > 0, side > 0 ? EVw06PivotLabel.LH : EVw06PivotLabel.HL, Piv(-side), so.T(11, 5), so.T(11, 10), Ch(-side), Cl(-side), Close1(-side)) == "attempt-used", S(side) + " the other side's pivot after a side-off: attempt-used (one attempt per day, both sides)");

			// Gates at the arm use the attempt.
			foreach (string gk in new[] { "roll-window", "event-blackout", "news", "entry-cutoff" })
			{
				var gt = Base(side); gt.Gate = gk;
				Check(OfferBase(gt, side) == gk && gt.D.Used && gt.Sends == 0, S(side) + " gate " + gk + " at the arm: no stop, attempt used");
			}

			// no-target: dev POC not 1 tick beyond the planned entry.
			var nt = new Sim(); nt.NewDay(nt.Day);
			nt.Snap(11, 5, 4990, 4, side > 0 ? 4999.75 : 5000.25);         // long: VWAP 4990, POC 4999.75 (skew 2.4 sigma); pullback needs HL <= 4989
			Check(nt.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, side > 0 ? 4988 : 4992, nt.T(11, 0), nt.T(11, 5), side > 0 ? 4999.5 : 5000.5, side > 0 ? 4988 : 4992, Close1(side) - side * 1) == (side > 0 ? "no-target" : "no-skew"),
				S(side) + (side > 0 ? " dev POC at the planned entry: no-target" : " (short side covered below)"));
			if (side < 0)
			{
				var ns = new Sim(); ns.NewDay(ns.Day);
				ns.Snap(11, 5, 5010, 4, 5000.25);   // short: VWAP 5010, POC 5000.25 (skew 2.44 sigma), LH >= 5011; confirming low 5000.5 -> trigger 5000.25 = POC
				Check(ns.Offer(true, EVw06PivotLabel.LH, 5012, ns.T(11, 0), ns.T(11, 5), 5012, 5000.5, 5001) == "no-target" && ns.D.Used, "S dev POC at the planned entry: no-target, attempt used");
			}

			// stop-beyond-entry: the sigma stop not on the protective side (a confirming bar beyond the stop).
			var sb = new Sim(); sb.NewDay(sb.Day);
			sb.Snap(11, 5, 5000, 4, Poc(side) + side * 20);
			Check(sb.Offer(side < 0, side > 0 ? EVw06PivotLabel.HL : EVw06PivotLabel.LH, side > 0 ? 4990 : 5010, sb.T(11, 0), sb.T(11, 5), side > 0 ? 4993.5 : 5006.5, side > 0 ? 4990 : 5006.5, side > 0 ? 4990 : 5010) == "stop-beyond-entry" && sb.D.Used,
				S(side) + " trigger " + (side > 0 ? "4993.75 below the 4994 stop" : "5006.25 above the 5006 stop") + ": stop-beyond-entry, attempt used");

			// size-0 uses the attempt.
			var sz = Base(side); sz.Q = 0;
			Check(OfferBase(sz, side) == "size-0" && sz.D.Used && !sz.D.Pending && sz.Sends == 0, S(side) + " sizer q 0 at the arm: size-0, attempt used, nothing sent");

			// Pending lifecycle: resend each bar, expiry after 2 new 5-minute closes from the first send.
			var pd = Base(side);
			OfferBase(pd, side);
			Check(pd.Pending(false, double.NaN) == "resend" && pd.Sends == 2, S(side) + " pending: re-sent on the next Data1 bar");
			Check(pd.Pending(true, Piv(side) + side * 1) == "resend" && pd.D.BarsSinceSend == 1, S(side) + " first new 5-minute close (not beyond the pivot): still pending");
			Check(pd.Pending(true, Piv(side) + side * 1) == "expired" && !pd.D.Pending && !pd.GxArmed && pd.D.Used, S(side) + " the second new 5-minute close: expired, exitDisarm, the attempt stays used");
			pd.Snap(11, 20, 5000, 4, Poc(side));
			Check(OfferBase(pd, side, 11, 20) == "attempt-used", S(side) + " a cancelled or expired stop does not give the attempt back");
			// hl-broken.
			var hb = Base(side);
			OfferBase(hb, side);
			Check(hb.Pending(true, Piv(side)) == "resend", S(side) + " a 5-minute close at the pivot keeps the stop");
			Check(hb.Pending(true, Piv(side) - side * Tick) == "hl-broken" && !hb.GxArmed && !hb.D.Pending, S(side) + " a 5-minute close beyond the pivot: hl-broken, exitDisarm");
			// A gate or size-0 at a resend bar cancels.
			var gr = Base(side);
			OfferBase(gr, side);
			gr.Gate = "event-blackout";
			Check(gr.Pending(false, double.NaN) == "event-blackout" && !gr.GxArmed && gr.D.Used, S(side) + " a blocking gate at a resend bar cancels and disarms");
			var cr = Base(side);
			OfferBase(cr, side);
			cr.Gate = "entry-cutoff";
			Check(cr.Pending(false, double.NaN) == "entry-cutoff" && !cr.D.Pending, S(side) + " the entry cut-off at a resend bar cancels the stop");
			var zr = Base(side);
			OfferBase(zr, side);
			zr.Q = 0;
			Check(zr.Pending(false, double.NaN) == "size-0" && !zr.GxArmed, S(side) + " size-0 at a resend bar cancels and disarms");
			// The fill-bar stop-out: armed && !GxArmed while flat -> the attempt is used, nothing re-arms.
			var fb = Base(side);
			OfferBase(fb, side);
			fb.GxArmed = false;   // GX closed the fill on its fill bar
			Check(fb.FillCheck() && !fb.D.Pending && fb.D.Used && !fb.Armed, S(side) + " armed && !GxArmed while flat: fill-bar stop-out, attempt used");
			Check(!fb.FillCheck(), S(side) + " the fill check fires once");

			// The day reset before the resend: a pending stop is disarmed, the attempt and snapshots are cleared.
			var dr = Base(side);
			OfferBase(dr, side);
			Check(dr.D.Pending && dr.D.SnapCount == 1, S(side) + " pending at the end of the day");
			dr.NewDay(dr.Day.AddDays(1));
			Check(!dr.D.Pending && !dr.D.Used && !dr.GxArmed && !dr.Armed && dr.D.SnapCount == 0 && dr.Pending(false, double.NaN) == null, S(side) + " day reset: the stop is disarmed, nothing re-sent, the attempt and snapshots are fresh");
			dr.Snap(11, 5, 5000, 4, Poc(side));
			Check(OfferBase(dr, side) == "armed", S(side) + " the next day arms again (one attempt per trading day)");
		}
	}
}
