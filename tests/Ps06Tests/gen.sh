#!/bin/bash
# Copies sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS06_OFFMC hides the strategy class; the tests run the file's real _Ps06Rules and _Ps06Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS" "$here/Generated/Ps06.cs"
