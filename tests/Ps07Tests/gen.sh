#!/bin/bash
# Copies sandbox/_PS_07_OpenDrive.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS07_OFFMC hides the strategy class; the tests run the file's real _Ps07Rules, _Ps07RangeRing and _Ps07Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_07_OpenDrive.Strategy.CS" "$here/Generated/Ps07.cs"
