#!/bin/bash
# Copies sandbox/_SW_06_WeeklyIBMon.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# SW06_OFFMC hides the strategy class; the tests run the file's real _Sw06Rules, _Sw06HourBuilder, _Sw06Atr and _Sw06Week.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_SW_06_WeeklyIBMon.Strategy.CS" "$here/Generated/Sw06.cs"
