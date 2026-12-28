#!/bin/bash
# Copies sandbox/_AV_07_ClimaxVolumeBar.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# AV07_OFFMC hides the strategy class; the tests run the file's real _Av07Rules and _Av07Setup.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_AV_07_ClimaxVolumeBar.Strategy.CS" "$here/Generated/Av07.cs"
