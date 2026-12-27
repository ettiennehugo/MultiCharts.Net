using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 08 Rev 1.2 section 10 (host-integrated KD-09 gate). The event rail is P; the lattice levels are DvpFib LevelRefs with ranges parsed from
// their tags. Family counts come from dvpFamiliesAt(ds, P, 0.3) on MC; here famEngine / nRanges are the inputs the host passes.
static partial class Program
{
	static List<double> L(params double[] v) { return new List<double>(v); }
	static List<int> R(params int[] v) { return new List<int>(v); }

	static void Kd09()
	{
		Check(Near(_Kd09Gate.Kd09TolAtr, 0.3) && _Kd09Gate.Kd09MinRanges == 2 && Near(_Kd09Gate.Kd09DisagreeMaxAtr, 1.0), "KD-09 constants: tol 0.3 ATR, min ranges 2, disagreement outer edge 1.0 ATR");

		// Tag suffix parity with the engine's DvpLattice.Tag, including two-digit and three-digit j and negative ratios.
		var t = new DateTime(2024, 3, 4, 10, 15, 0);
		foreach (int r in new[] { 0, 1, 2, 8, 9, 10, 11, 23, 98, 99 })
			foreach (double f in new[] { -0.618, 0.0, 0.5, 1.618, 2.0 })
			{
				string tag = DvpLattice.Tag(1, t, 2, f, r);
				if (_Kd09Gate.RangeFromTag(tag) != r) Check(false, "RangeFromTag(" + tag + ") = " + _Kd09Gate.RangeFromTag(tag) + ", expected " + r);
			}
		Check(_Kd09Gate.RangeFromTag(DvpLattice.Tag(2, t, 3, 1.0, 9)) == 9 && _Kd09Gate.RangeFromTag(DvpLattice.Tag(1, t, 1, -1.0, 10)) == 10, "RangeFromTag: parity with DvpLattice.Tag (R10 -> 9, R11 -> 10)");
		Check(_Kd09Gate.RangeFromTag(DvpConfluence.Tag(1, t, 2, 1.25)) == -1 && _Kd09Gate.RangeFromTag(DvpRails.Tag(1, t, 2, ELevelKind.DvpPoc, 0)) == -1, "RangeFromTag: DvpConf / rail tags have no range (-1)");
		Check(_Kd09Gate.RangeFromTag(null) == -1 && _Kd09Gate.RangeFromTag("") == -1 && _Kd09Gate.RangeFromTag("DvpFib+1.000R") == -1 && _Kd09Gate.RangeFromTag("DvpFib+1.000R0") == -1 && _Kd09Gate.RangeFromTag("12") == -1, "RangeFromTag: malformed tags -> -1");

		const double atr = 10, P = 5000;
		// Rule 1: not evaluable.
		var noFam = _Kd09Gate.Evaluate(true, atr, P, 0, 0, L(), R());
		Check(!noFam.Evaluable, "rule 1: famEngine == 0 is not evaluable");
		Check(!_Kd09Gate.Evaluate(false, atr, P, 2, 0, L(), R()).Evaluable, "rule 1: no fit is not evaluable");
		Check(!_Kd09Gate.Evaluate(true, 0, P, 2, 0, L(), R()).Evaluable && !_Kd09Gate.Evaluate(true, -1, P, 2, 0, L(), R()).Evaluable && !_Kd09Gate.Evaluate(true, double.NaN, P, 2, 0, L(), R()).Evaluable, "rule 1: ATR <= 0 or NaN is not evaluable");
		Check(!_Kd09Gate.Evaluate(true, atr, double.NaN, 2, 0, L(), R()).Evaluable, "rule 1: a NaN event rail is not evaluable");
		foreach (EKd09GateArm arm in new[] { EKd09GateArm.FamGe3, EKd09GateArm.FamLe1, EKd09GateArm.VetoOnly })
			Check(!_Kd09Gate.Passes(arm, noFam), "rule 6: arm " + arm + " blocks a not-evaluable gate (kd09-not-evaluable)");
		Check(_Kd09Gate.Passes(EKd09GateArm.Off, noFam), "rule 6: Off never blocks (not evaluable)");

		// Rule 2: lattice with one range is dropped; two ranges count.
		var one = _Kd09Gate.Evaluate(true, atr, P, 3, 1, L(), R());
		Check(one.Evaluable && one.Fam == 2 && !_Kd09Gate.Passes(EKd09GateArm.FamGe3, one), "rule 2: famEngine 3 with nRanges 1 -> fam 2 (FamGe3 blocks)");
		var two = _Kd09Gate.Evaluate(true, atr, P, 3, 2, L(), R());
		Check(two.Fam == 3 && _Kd09Gate.Passes(EKd09GateArm.FamGe3, two) && !_Kd09Gate.Passes(EKd09GateArm.FamLe1, two), "rule 2: famEngine 3 with nRanges 2 -> fam 3 (FamGe3 passes, FamLe1 blocks)");
		var noLat = _Kd09Gate.Evaluate(true, atr, P, 3, 0, L(), R());
		Check(noLat.Fam == 3, "rule 2: nRanges 0 (no lattice in tolerance) leaves famEngine unchanged");
		var lone = _Kd09Gate.Evaluate(true, atr, P, 1, 0, L(), R());
		Check(lone.Fam == 1 && _Kd09Gate.Passes(EKd09GateArm.FamLe1, lone) && !_Kd09Gate.Passes(EKd09GateArm.FamGe3, lone), "rule 3: fam 1 (the rail alone) passes FamLe1 and blocks FamGe3");
		var two1 = _Kd09Gate.Evaluate(true, atr, P, 2, 1, L(), R());
		Check(two1.Fam == 1 && _Kd09Gate.Passes(EKd09GateArm.FamLe1, two1), "rule 2/3: famEngine 2 with a one-range lattice -> fam 1 (FamLe1 passes)");

		// Rule 4: disagreement band 0.3 x ATR < d <= 1.0 x ATR, inner exclusive, outer inclusive, >= 2 distinct ranges.
		double inner = P + _Kd09Gate.Kd09TolAtr * atr, outer = P + _Kd09Gate.Kd09DisagreeMaxAtr * atr;
		Check(_Kd09Gate.VetoRanges(atr, P, L(inner, P - 3), R(0, 1)) == 0, "veto band: d = 0.3 ATR exactly (both sides) is not in the band (inner edge exclusive)");
		Check(_Kd09Gate.VetoRanges(atr, P, L(outer, P - 10), R(0, 1)) == 2, "veto band: d = 1.0 ATR exactly (both sides) is in the band (outer edge inclusive)");
		Check(_Kd09Gate.VetoRanges(atr, P, L(outer + 0.01, P - 10.01), R(0, 1)) == 0, "veto band: d > 1.0 ATR is outside");
		Check(_Kd09Gate.VetoRanges(atr, P, L(P + 5, P - 6), R(4, 4)) == 1, "veto: two levels of the same range count once");
		var veto = _Kd09Gate.Evaluate(true, atr, P, 3, 2, L(P + 1, P - 2, P + 5, P - 6), R(0, 1, 2, 3));
		Check(veto.Veto && veto.VetoRanges == 2 && !_Kd09Gate.Passes(EKd09GateArm.FamGe3, veto) && !_Kd09Gate.Passes(EKd09GateArm.VetoOnly, veto), "rule 4: 2 ranges in the band veto (FamGe3 and VetoOnly block) even with fam 3 inside tolerance");
		Check(_Kd09Gate.Passes(EKd09GateArm.FamLe1, _Kd09Gate.Evaluate(true, atr, P, 1, 0, L(P + 5, P - 6), R(2, 3))), "rule 4: FamLe1 ignores the veto");
		Check(_Kd09Gate.Passes(EKd09GateArm.Off, veto), "Off never blocks (even a veto)");
		var oneVeto = _Kd09Gate.Evaluate(true, atr, P, 3, 2, L(P + 5), R(2));
		Check(!oneVeto.Veto && _Kd09Gate.Passes(EKd09GateArm.VetoOnly, oneVeto), "rule 4: one range in the band is no veto");
		// Only the event rail is tested: lattice levels near ANOTHER rail (e.g. P + 20, next to a rail at P + 20.5) do not veto.
		var other = _Kd09Gate.Evaluate(true, atr, P, 2, 0, L(P + 20, P + 20.5, P - 25), R(0, 1, 2));
		Check(!other.Veto && other.VetoRanges == 0, "rule 4: lattice disagreement around another rail is no veto (event rail only)");
		Check(_Kd09Gate.VetoRanges(atr, P, L(P + 5, double.NaN, P - 6), R(-1, 1, 2)) == 1, "veto: NaN levels and unparsed ranges (-1) are skipped");
		string txt = _Kd09Gate.Text(EKd09GateArm.FamGe3, veto, atr);
		Check(txt.Contains("famEngine(3)") && txt.Contains("nRanges(2)") && txt.Contains("fam(3)") && txt.Contains("veto(1)") && txt.Contains("pass(0)") && txt.Contains("tolAtr(0.3)"), "KD-09 journal fields: " + txt);
	}
}
