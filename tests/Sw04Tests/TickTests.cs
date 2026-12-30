using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// GX spec rev 1.4 §4.14.4 (tick rounding Phase 1): the SW-04 host rounds every order price before it is checked or sized. These checks fail if the
// host rounding is removed (off-grid inputs below give off-grid prices without it).
static partial class Program
{
	static void Ticks()
	{
		DateTime mon = new DateTime(2024, 6, 3);
		foreach (int side in new[] { +1, -1 })
		{
			string s = S(side);
			var bk = Bk(); s_sizeCalls = 0;
			var d = Dec(side, mon); d.Atr = 13.7; d.Close = side > 0 ? 5009.1 : 4980.9;
			Decide(bk, d, 2);
			Check(s_sizeCalls == 1 && bk.Entry == (side > 0 ? 5009.25 : 4980.75) && s_sizeArgs[1] == bk.Entry, s + ": an off-grid planned entry rounds as StopEntry (" + bk.Entry + ")");
			Check(bk.Structural == (side > 0 ? 5000.5 : 4989.5) && s_sizeArgs[2] == bk.Structural, s + ": structural POC -/+ 3.425 rounds away from the entry (" + bk.Structural + ")");
			Check(bk.Stop == bk.Structural && s_sizeArgs[3] == bk.Stop, s + ": proposeSize gets the rounded widened stop");
			bk = Bk(); s_sizeCalls = 0;
			d = Dec(side, mon); d.Atr = 1.37;
			Decide(bk, d, 2);
			Check(bk.Structural == (side > 0 ? 5003.5 : 4986.5) && bk.Stop == bk.Structural && s_sizeArgs[3] == bk.Stop, s + ": POC -/+ 0.3425 rounds away (" + bk.Stop + "), beyond the 14-tick floor so not widened");
		}
		Check(_Sw04Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Sw04Rules.StopOk(+1, 5000, 4999.76, 0.25) && !_Sw04Rules.StopOk(+1, 0.00002137, 0.0000213605, 1e-8) && !_Sw04Rules.StopOk(-1, 0.00002137, 0.0000213795, 1e-8),
			"StopOk: tick-relative tolerance (exact at 1 tick; 0.95 of a 1e-8 tick fails)");
	}
}
