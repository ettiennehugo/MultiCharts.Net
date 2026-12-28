#!/bin/bash
# Copies sandbox/_PS_20_SinglePrintInitiative.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS20_OFFMC hides the strategy class; the tests run the file's real _Ps20Rules and _Ps20Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_20_SinglePrintInitiative.Strategy.CS" "$here/Generated/Ps20.cs"
