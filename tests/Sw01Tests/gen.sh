#!/bin/bash
# Copies sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# SW01_OFFMC hides the strategy class; the tests run the file's real _Sw01Rules and _Sw01Break.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS" "$here/Generated/Sw01.cs"
