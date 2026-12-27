#!/bin/bash
# Copies sandbox/_PS_19_PoorHighRun.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS19_OFFMC hides the strategy class; the tests run the file's real _Ps19Rules and _Ps19Attempt.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_19_PoorHighRun.Strategy.CS" "$here/Generated/Ps19.cs"
