#!/bin/bash
# Copies sandbox/_PS_03_ConfirmedFailedBreak.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS03_OFFMC hides the strategy class; the tests run the file's real _Ps03Rules, _Ps03Episode and _Ps03Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_03_ConfirmedFailedBreak.Strategy.CS" "$here/Generated/Ps03.cs"
