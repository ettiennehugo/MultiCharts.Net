#!/bin/bash
# Usage: tests/RootStrategyTests/gen.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Root strategy bug-fix spec (specs/root-strategy-bugfix-spec.md) batches 1 to 3: extracts the MC-free "// <rb-pure>" regions of the
# strategy files into Generated/, one static class per file. The regions hold public static helpers only (no MC types).
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
region() { awk '/\/\/ <rb-pure>/ {on=1; next} /\/\/ <\/rb-pure>/ {on=0} on' "$root/$1"; }
emit() {   # emit <class> <file> [extra line inside the class]
  { echo "using System; using System.Globalization;"; echo "namespace Extracted { public static class $1 {"
    [ -n "$3" ] && echo "$3"
    region "$2"
    echo "} }"; } > "$here/Generated/$1.cs"
}
emit EpBase _EpisodicPivotBase.Strategy.CS
emit EpLX _EpisodicPivotLX.Strategy.CS "$(grep -m1 'public const string DEFAULT_ENTRY_ORDER_NAMES' "$root/_EpisodicPivotLX.Strategy.CS")"
emit BreakoutSESX _BreakoutSESX.Strategy.CS
emit DdrLELX2 _DeltaDivRevFuturesLELX2.Strategy.CS
emit TimeRange _TimeRangeSignal.Strategy.CS
emit CustomSignal _CustomSignal.Strategy.CS
emit AssCross _AdaptiveSuperSmootherCross.Strategy.CS
emit AssLE _AdaptiveSuperSmootherLE.Strategy.CS
emit AssSE _AdaptiveSuperSmootherSE.Strategy.CS
emit SsCross _SuperSmootherCross.Strategy.CS
emit AdaptiveSS _AdaptiveSuperSmoother.Function.CS "$(grep -m1 'public const double SQRT_2' "$root/_AdaptiveSuperSmoother.Function.CS")"
emit EffRatio _EfficiencyRatio.Function.CS
emit SuperSmoother _SuperSmoother.Strategy.CS
emit BreakoutBase _BreakoutBase.Strategy.CS
emit BreakoutAutoBase _BreakoutAutoBase.Strategy.CS
emit AutoLELX _BreakoutAutoLELX.Strategy.CS
emit LelxSession _DeltaDivRevFuturesLELX.Strategy.CS
emit SineWave _SineWave.Strategy.CS
emit ExitStatic _ExitStatic.Strategy.CS
emit KamaWin _KAMA.Strategy.CS
emit EhlersWin _EhlersFilter.Strategy.CS
emit PapbWin _PriceActionPullback.Strategy.CS
emit TrendLineBe _TrendLine.Strategy.CS
# D-10 spec §7.1 item 2: the <rb-pure> rules of the D-10 pairs (an empty class until that pair's PR adds its region)
emit AbsRules _AbsorptionRevFuturesLELX.Strategy.CS
emit SicRules _StackedImblContLELX.Strategy.CS
emit PpbRules _POCPullbackLELX.Strategy.CS
emit DdrSeRules _DeltaDivRevFuturesSESX.Strategy.CS
# D-10 §7.1: the RestingEntry sequencing cases run on the real RestingEntryState (_EntryGates is MC-free; copied unchanged)
cp "$root/_EntryGates.Function.CS" "$here/Generated/EntryGates.cs"
