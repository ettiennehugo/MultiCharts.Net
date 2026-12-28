#!/bin/bash
# Copies sandbox/_PS_16_LVNSlowApproach.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS16_OFFMC hides the strategy class; the tests run the file's real _Ps16Rules, _Ps16ZRing and _Ps16Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_16_LVNSlowApproach.Strategy.CS" "$here/Generated/Ps16.cs"
