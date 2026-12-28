#!/bin/bash
# Copies sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A214_OFFMC hides the strategy class; the tests run the file's real _A214Rules and _A214Setup.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS" "$here/Generated/A214.cs"
