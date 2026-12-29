#!/bin/bash
# Copies sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS17_OFFMC hides the strategy class; the tests run the file's real _Ps17Rules, _Ps17Five and _Ps17Book.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS" "$here/Generated/Ps17.cs"
