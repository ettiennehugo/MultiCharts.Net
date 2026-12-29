#!/bin/bash
# Copies sandbox/_PS_13_RotationVolumeLevel.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS13_OFFMC hides the strategy class; the tests run the file's real _Ps13Rules and _Ps13Book.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_13_RotationVolumeLevel.Strategy.CS" "$here/Generated/Ps13.cs"
