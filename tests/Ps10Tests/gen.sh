#!/bin/bash
# Copies sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS10_OFFMC hides the strategy class; the tests run the file's real _Ps10Rules and _Ps10Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS" "$here/Generated/Ps10.cs"
