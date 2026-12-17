#!/bin/bash
# Extracts the MC-free <profile-math> (and, since PR-D8, <dvp-core>) regions of _ProfileMath.Function.CS (needed by _ProfileStats' KDE h_cv) into Generated/.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
{ echo "using System; using System.Collections.Generic;"; echo "namespace PowerLanguage.Function {"
  awk '/\/\/ <profile-math>/ {on=1; next} /\/\/ <\/profile-math>/ {on=0} on' "$root/_ProfileMath.Function.CS"
  echo "}"; } > "$here/Generated/ProfileMath.cs"
# M-DVP PR-D8: the KD-02 canary hosts a _DvpEngine, so the MC-free <dvp-core> region is extracted too (as tests/Dvp/gen.sh does).
{ echo "using System; using System.Collections.Generic; using System.Globalization; using System.Text;"; echo "namespace PowerLanguage.Function {"
  awk '/\/\/ <dvp-core>/ {on=1; next} /\/\/ <\/dvp-core>/ {on=0} on' "$root/_DvpEngine.Function.CS"
  echo "}"; } > "$here/Generated/DvpCore.cs"
# G0-F PR-F1: the MC-free <fib-core> region of _FibLevels.Function.CS (spec g0-fib-mtf §9.1); it hosts _PriceActionEngine (linked).
{ echo "using System; using System.Collections.Generic; using System.Globalization; using System.Text;"; echo "namespace PowerLanguage.Function {"
  awk '/\/\/ <fib-core>/ {on=1; next} /\/\/ <\/fib-core>/ {on=0} on' "$root/_FibLevels.Function.CS"
  echo "}"; } > "$here/Generated/FibCore.cs"
# G0-F PR-F2 T-F20: the pre-G0-F engine (main before PR-F2) as namespace G0Base, so FibGate0Tests compares Variants 0..13 and every
# canary with it in one process (byte-identity; _LevelStudy seeds controls with string hashes, so cross-process hashes would differ).
# Needs the git history; without it the file is not written and T-F20 fails with "baseline unavailable".
# Update G0BASE_SHA only when a later PR changes Variants 0..13 or the canaries on purpose.
G0BASE_SHA=831167d53f09d0f757008f3a7c35852f105c2956
rm -f "$here/Generated/Gate0Base.cs"
if git -C "$root" cat-file -e "$G0BASE_SHA:_Gate0.Function.CS" 2>/dev/null; then
  { echo "using PowerLanguage.Function;"
    git -C "$root" show "$G0BASE_SHA:_Gate0.Function.CS" | sed 's/^namespace PowerLanguage\.Function/namespace G0Base/'
    echo "namespace G0Base { static class Gate0BaseInfo { public const string Sha = \"$G0BASE_SHA\"; } }"; } > "$here/Generated/Gate0Base.cs.tmp"
  mv "$here/Generated/Gate0Base.cs.tmp" "$here/Generated/Gate0Base.cs"
fi
