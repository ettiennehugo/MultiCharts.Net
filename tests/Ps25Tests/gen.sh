#!/bin/bash
# Copies sandbox/_PS_25_AcceptBeyondRail.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS25_OFFMC hides the strategy class; the tests run the file's real _Ps25Rules, _Ps25Attempts and _Kd09Gate. The MC-free M-DVP regions
# (DvpAccept, DvpLattice.Tag) are extracted as tests/Dvp/gen.sh does, so the acceptance and tag-parity tests run the engine's own code.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_25_AcceptBeyondRail.Strategy.CS" "$here/Generated/Ps25.cs"
ext() { # $1 region, $2 source file, $3 output
  { echo "using System; using System.Collections.Generic; using System.Globalization; using System.Text;"; echo "namespace PowerLanguage.Function {"
    awk -v r="$1" '$0 ~ "// <" r ">" {on=1; next} $0 ~ "// </" r ">" {on=0} on' "$root/$2"
    echo "}"; } > "$here/Generated/$3"
}
ext dvp-core _DvpEngine.Function.CS DvpCore.cs
ext dvp-pa _DvpEngine.Function.CS DvpPa.cs
ext profile-math _ProfileMath.Function.CS ProfileMath.cs
ext fib-core _FibLevels.Function.CS FibCore.cs
