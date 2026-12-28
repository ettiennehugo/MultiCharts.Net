using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Vw03Day (spec 21 section 4 steps 1, 2, 8; I3): the day reset, the RTH accumulator from the 09:31 bar (never the 09:30 bar), the Data1 snapshot ring and the
// sample alignment at the Data2 close time, the 7-sample warm-up (first evaluable sample 10:05 ET), stop / target frozen at the signal, one attempt per day,
// and a full simulated long and short day driven the way the strategy drives the state.
static partial class Program
{
	static readonly DateTime D0 = new DateTime(2024, 6, 4);

	/// <summary>Feeds one closed Data1 bar the way CalcBar step (1) does: an RTH value bar (ET close in (09:30, 16:00]) is added and snapshotted.</summary>
	static void Bar(_Vw03Day d, DateTime t, double h, double l, double c, double v)
	{
		if (!_Vw03Rules.RthValueBar(t.TimeOfDay, _Vw03Rules.RthOpenEt, _Vw03Rules.RthEndEt)) return;
		d.Vwap.Add(h, l, c, v);
		d.Snapshot(t, d.Vwap.Vwap, d.Vwap.Sigma);
	}

	static void Day()
	{
		// Section 4 step 1: the day reset clears the accumulator, the snapshots, the samples and the attempt; the same day does not.
		var d = new _Vw03Day();
		Check(d.Roll(D0) && d.Day == D0, "Roll: the first bar of a trading day starts it");
		Bar(d, D0.AddHours(9).AddMinutes(31), 5001, 4999, 5000, 100);
		d.AddSample(D0.AddHours(9).AddMinutes(35), Et(9, 35), 5000.5);
		d.Spend();
		Check(!d.Roll(D0) && d.Used && d.Samples.Count == 1 && d.Vwap.Count == 1 && d.SnapCount == 1, "Roll: the same trading day keeps the state");
		Check(d.Roll(D0.AddDays(1)) && !d.Used && d.Samples.Count == 0 && d.Vwap.Count == 0 && d.SnapCount == 0, "Roll: a new trading day clears the accumulator, snapshots, samples and the attempt (one attempt per day)");
		d.Spend(); d.Reset();
		Check(d.Day == DateTime.MinValue && !d.Used && d.Samples.Count == 0, "Reset (StartCalc): the run state is cleared");

		// Section 2 / 3 (B1 lesson): the accumulator starts on the 09:31 bar, not the 09:30 bar (IsRth() is already true on 09:30).
		var r = new _Vw03Day(); r.Roll(D0);
		Bar(r, D0.AddHours(9).AddMinutes(29), 6000, 6000, 6000, 1e6);   // overnight
		Bar(r, D0.AddHours(9).AddMinutes(30), 6000, 6000, 6000, 1e6);   // 09:29-09:30: excluded
		for (int m = 31; m <= 40; m++) Bar(r, D0.AddHours(9).AddMinutes(m), 5001, 4999, 5000, 100);
		Check(r.Vwap.Count == 10 && Near(r.Vwap.Vwap, 5000) && Near(r.Vwap.Sigma, 0), "RTH accumulator: starts on the 09:31 bar; the 09:30 and overnight bars (price 6000) are not inside (VWAP " + r.Vwap.Vwap + ")");
		Bar(r, D0.AddHours(16).AddMinutes(1), 6000, 6000, 6000, 1e6);
		Check(r.Vwap.Count == 10, "RTH accumulator: a bar after 16:00 is not added");

		// Section 4 step 2 (I3): the sample takes the snapshot of the Data1 bar whose time equals the Data2 close time, not the later detecting bar.
		var s = new _Vw03Day(); s.Roll(D0);
		for (int m = 31; m <= 36; m++) Bar(s, D0.AddHours(9).AddMinutes(m), 5000 + m, 5000 + m - 2, 5000 + m - 1, 100);
		double vw35, sg35, vw36, sg36;
		var s35 = new _Vw03Day(); s35.Roll(D0);
		for (int m = 31; m <= 35; m++) Bar(s35, D0.AddHours(9).AddMinutes(m), 5000 + m, 5000 + m - 2, 5000 + m - 1, 100);
		vw35 = s35.Vwap.Vwap; sg35 = s35.Vwap.Sigma; vw36 = s.Vwap.Vwap; sg36 = s.Vwap.Sigma;
		Vw03Sample late = s.AddSample(D0.AddHours(9).AddMinutes(35), Et(9, 35), 5034);   // detected on the 09:36 bar (Data2 bar 0 was still Inside at 09:35)
		Check(Near(late.Vwap, vw35) && Near(late.Sigma, sg35) && !Near(late.Vwap, vw36), "I3: a 09:35 sample detected on the 09:36 bar uses the 09:35 snapshot (" + late.Vwap + "), not the accumulator with the extra minute (" + vw36 + ")");
		Check(late.Close == 5034 && late.CloseEt == Et(9, 35) && late.Valid, "I3: the sample's close is the Data2 bar's own close; ET close time kept");
		var gap = new _Vw03Day(); gap.Roll(D0);
		Bar(gap, D0.AddHours(9).AddMinutes(33), 5001, 4999, 5000, 100);
		Bar(gap, D0.AddHours(9).AddMinutes(34), 5003, 5001, 5002, 100);
		double vw34 = gap.Vwap.Vwap;
		Bar(gap, D0.AddHours(9).AddMinutes(36), 5010, 5008, 5009, 100);   // no 09:35 Data1 bar
		Check(Near(gap.AddSample(D0.AddHours(9).AddMinutes(35), Et(9, 35), 5002).Vwap, vw34), "I3: with no Data1 bar at the Data2 close time, the latest snapshot before it (09:34)");
		var none = new _Vw03Day(); none.Roll(D0);
		Vw03Sample ns = none.AddSample(D0.AddHours(9).AddMinutes(35), Et(9, 35), 5000);
		Check(!ns.Valid && double.IsNaN(ns.Vwap), "I3: no snapshot yet -> an invalid sample (breaks the consecutive count)");
		var ring = new _Vw03Day(); ring.Roll(D0);
		for (int m = 0; m < 40; m++) ring.Snapshot(D0.AddHours(10).AddMinutes(m), 5000 + m, 1);
		double rv, rs;
		Check(ring.SnapCount == _Vw03Day.RingSize && !ring.SnapshotAt(D0.AddHours(10).AddMinutes(3), out rv, out rs) && ring.SnapshotAt(D0.AddHours(10).AddMinutes(39), out rv, out rs) && Near(rv, 5039),
			"I3: the snapshot ring keeps the last " + _Vw03Day.RingSize + " Data1 bars");

		// Section 4 step 3 (N2): with SlopeBars 6 the first evaluable sample is the 7th RTH sample, stamped 10:05 ET.
		var w = new _Vw03Day(); w.Roll(D0);
		double slope, ratio;
		string last = null; TimeSpan firstEval = TimeSpan.Zero;
		for (int i = 0; i < 9; i++)
		{
			int mins = 35 + 5 * i;
			DateTime t5 = D0.AddHours(9).AddMinutes(mins);
			w.Snapshot(t5, 5000 + 0.5 * i, 2 + 0.1 * i);
			w.AddSample(t5, t5.TimeOfDay, 5000 + 0.5 * i + 5 * (2 + 0.1 * i));
			last = _Vw03Rules.Filters(w.Samples, +1, 6, 3, 0.15, 0.15, 0.1, 0.1, out slope, out ratio);
			if (last != "warmup" && firstEval == TimeSpan.Zero) firstEval = t5.TimeOfDay;
		}
		Check(firstEval == Et(10, 5), "warm-up: the first evaluable sample is the 7th, stamped 10:05 ET (" + _Vw03Rules.Clock(firstEval) + ")");
		Check(_Vw03Rules.OpeningBlock(Et(9, 44)) && !_Vw03Rules.OpeningBlock(firstEval), "opening block: never binds after the 7-sample warm-up (kept for consistency, locked item 6)");

		// Full simulated days: the trigger on the 10:30 sample, the filters pass, stop and target frozen at the signal sample; the Trail check later uses the live band.
		foreach (int side in new[] { +1, -1 })
		{
			var day = new _Vw03Day(); day.Roll(D0);
			Vw03Sample sig = null; int signals = 0;
			double frozenStop = double.NaN, frozenTarget = double.NaN;
			for (int i = 0; i < 16; i++)
			{
				int mins = 35 + 5 * i;
				DateTime t5 = D0.AddHours(9 + mins / 60).AddMinutes(mins % 60);
				double vw = 5000 + side * 0.6 * i, sg = 2 + 0.15 * i;
				day.Snapshot(t5, vw, sg);
				double band = (i == 11 || i == 12) ? 2.4 : (i > 12 ? 0.5 : 1.0);
				Vw03Sample smp = day.AddSample(t5, t5.TimeOfDay, vw + side * band * sg);
				if (sig != null)
				{
					if (_Vw03Rules.TrailExit(side, smp, 1.0)) { Check(i == 13, S(side) + " day: the Trail exit fires on the first later close back inside the live 1-sigma band (sample " + i + ")"); break; }
					continue;
				}
				int trig = _Vw03Rules.Trigger(day.Samples, 2.0, 2.0);
				if (trig == 0) continue;
				Check(_Vw03Rules.Filters(day.Samples, trig, 6, 3, 0.15, 0.15, 0.1, 0.1, out slope, out ratio) == null, S(side) + " day: the filters pass at the signal");
				if (day.Used) continue;
				signals++; sig = smp; day.Spend();
				frozenStop = _Vw03Rules.BandLevel(trig, smp.Vwap, smp.Sigma, 1.0); frozenTarget = _Vw03Rules.BandLevel(trig, smp.Vwap, smp.Sigma, 3.0);
				Check(trig == side && smp.CloseEt == Et(10, 35), S(side) + " day: the second consecutive close beyond 2 sigma (10:30, 10:35) is the signal at 10:35 ET (" + _Vw03Rules.Clock(smp.CloseEt) + ")");
			}
			Check(signals == 1 && day.Used, S(side) + " day: one signal, the attempt used");
			Check(sig != null && Near(frozenStop, sig.Vwap + side * sig.Sigma) && Near(frozenTarget, sig.Vwap + side * 3 * sig.Sigma), S(side) + " day: stop VWAP +/- 1 sigma and target VWAP +/- 3 sigma of the signal sample, frozen (" + frozenStop + " / " + frozenTarget + ")");
			Check(!_Vw03Rules.StopBeyondEntry(side, sig.Close, frozenStop, Tick) && _Vw03Rules.TargetOk(side, frozenTarget, sig.Close, Tick), S(side) + " day: stop behind and target beyond the planned entry (the signal close)");
			Vw03Sample later = day.Samples[day.Samples.Count - 1];
			Check(!Near(later.Vwap, sig.Vwap), S(side) + " day: later samples carry the live VWAP / sigma while the stop and target stay frozen");
		}

		// One attempt per trading day, both sides together: a second signal the same day is attempt-used; the next day starts fresh.
		var one = new _Vw03Day(); one.Roll(D0); one.Spend();
		Check(one.Used, "attempts: the day's attempt is used by the first signal (or a size-0 / no-target / stop-beyond-entry / gate skip)");
		one.Roll(D0.AddDays(1));
		Check(!one.Used, "attempts: the next trading day has a fresh attempt");
	}
}
