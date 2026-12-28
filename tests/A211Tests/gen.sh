#!/bin/bash
# Copies sandbox/_A2_11_PriorDayVwap.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A211_OFFMC hides the strategy class; the tests run the file's real _A211Rules, _A211Level and _A211Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_11_PriorDayVwap.Strategy.CS" "$here/Generated/A211.cs"
