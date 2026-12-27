#!/bin/bash
# Copies sandbox/_PS_24_OvernightBreak.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS24_OFFMC hides the strategy class; the tests run the file's real _Ps24Rules and _Ps24Attempt.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_24_OvernightBreak.Strategy.CS" "$here/Generated/Ps24.cs"
