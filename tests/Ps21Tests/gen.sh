#!/bin/bash
# Copies sandbox/_PS_21_NakedLevelReaction.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS21_OFFMC hides the strategy class; the tests run the file's real _Ps21Rules and _Ps21Tracker.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_21_NakedLevelReaction.Strategy.CS" "$here/Generated/Ps21.cs"
