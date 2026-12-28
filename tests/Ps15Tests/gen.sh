#!/bin/bash
# Copies sandbox/_PS_15_LVNTraverseAfter.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS15_OFFMC hides the strategy class; the tests run the file's real _Ps15Rules, _Ps15Lvn and _Ps15Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_15_LVNTraverseAfter.Strategy.CS" "$here/Generated/Ps15.cs"
