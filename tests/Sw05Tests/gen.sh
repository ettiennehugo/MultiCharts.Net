#!/bin/bash
# Copies sandbox/_SW_05_CompositeGapAnd.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# SW05_OFFMC hides the strategy class; the tests run the file's real _Sw05Rules, _Sw05Avwap and _Sw05Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_SW_05_CompositeGapAnd.Strategy.CS" "$here/Generated/Sw05.cs"
