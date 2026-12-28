#!/bin/bash
# Copies sandbox/_A2_13_GapAvwapOpen.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A213_OFFMC hides the strategy class; the tests run the file's real _A213Rules and _A213Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_13_GapAvwapOpen.Strategy.CS" "$here/Generated/A213.cs"
