using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// GX spec rev 1.4 §4.14.4 (tick rounding Phase 1): the DV-06 host rounds every order price before it is checked or sized. These checks fail if the
// host rounding is removed (off-grid inputs below give off-grid prices without it).
static partial class Program
{
	static void Ticks()
	{
		foreach (int side in new[] { +1, -1 })
		{
			string s = S(side);
			var bk = Book(0);
			var w = W(side, 13.7);
			if (side > 0) w.HvnHigh = new[] { 5012.0, 5032.1 }; else w.HvnLow = new[] { 5007.9, 5028.0 };
			Step(bk, w);
			Check(bk.Edge == (side > 0 ? 5032.0 : 5008.0), s + ": an off-grid HVN edge is the limit price rounded the harder way (" + bk.Edge + ")");
			Check(bk.Structural == (side > 0 ? 5029.75 : 5010.25) && bk.Stop == bk.Structural, s + ": structural edge -/+ 2.055 rounds away from the edge (" + bk.Structural + "), floor 0 keeps it");
			Check(bk.Target == (side > 0 ? 5034.25 : 5005.75), s + ": target edge +/- 2.055 rounds away from the edge (" + bk.Target + ")");
			Check(bk.State == _Dv06Book.Pending && s_sizeCalls >= 1, s + ": armed with the rounded prices");
			bk = Book(14);
			Step(bk, W(side, 13.7));
			Check(bk.Structural == (side > 0 ? 5029.75 : 5010.25) && bk.Stop == (side > 0 ? 5028.5 : 5011.5), s + ": the widened stop (14 ticks) is on the grid and beyond the rounded structural stop");
		}
		// StopOk: tick-relative tolerance (1e-6 x tick) in place of the absolute 1e-9
		Check(_Dv06Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Dv06Rules.StopOk(+1, 5000, 4999.76, 0.25) && _Dv06Rules.StopOk(-1, 5000, 5000.25, 0.25) && !_Dv06Rules.StopOk(-1, 5000, 5000.24, 0.25), "StopOk passes and fails exactly at 1 tick");
		Check(_Dv06Rules.StopOk(+1, 0.00002137, 0.00002136, 1e-8) && !_Dv06Rules.StopOk(+1, 0.00002137, 0.0000213605, 1e-8) && !_Dv06Rules.StopOk(-1, 0.00002137, 0.0000213795, 1e-8),
			"StopOk on a 1e-8 tick: 1 tick passes, 0.95 tick fails (the absolute 1e-9 accepted it)");
	}
}
