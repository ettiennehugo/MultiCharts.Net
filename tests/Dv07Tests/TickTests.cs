using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// GX spec rev 1.4 §4.14.4 (tick rounding Phase 1): the DV-07 host rounds every order price before it is checked or sized. These checks fail if the
// host rounding is removed (off-grid inputs below give off-grid prices without it).
static partial class Program
{
	static void Ticks()
	{
		var k = NewBook(); k.FloorTicks = 0;
		k.Begin(D0, false);
		Check(k.Form(Lo + 0.1, Up - 0.1, Wa + 0.1, 13.7, 5002, true), "off-grid levels still arm");
		Check(k.Lower == 4990.0 && k.Upper == 5010.0, "the levels are the limit prices rounded the harder way: buy 4990.1 -> 4990, sell 5009.9 -> 5010");
		Check(k.StructOf(+1) == 4987.75 && k.StructOf(-1) == 5012.25 && k.WideOf(+1) == 4987.75 && k.WideOf(-1) == 5012.25, "structural stops level -/+ 2.055 round away from the level (4987.75 / 5012.25)");
		Check(k.TargetOf(+1) == 5000.25 && k.TargetOf(-1) == 5000.0, "the waist 5000.1 as a target rounds away from each level: long 5000.25, short 5000");
		k = NewBook();
		k.Begin(D0, false);
		k.Form(Lo, Up, Wa, 13.7, 5002, true);
		Check(k.WideOf(+1) == 4986.5 && k.WideOf(-1) == 5013.5, "the 14-tick widened stop is on the grid");
		Check(_Dv07Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Dv07Rules.StopOk(+1, 5000, 4999.76, 0.25) && !_Dv07Rules.StopOk(+1, 0.00002137, 0.0000213605, 1e-8) && !_Dv07Rules.StopOk(-1, 0.00002137, 0.0000213795, 1e-8),
			"StopOk: tick-relative tolerance (exact at 1 tick; 0.95 of a 1e-8 tick fails)");
	}
}
