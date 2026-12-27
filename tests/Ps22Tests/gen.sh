#!/bin/bash
# Copies sandbox/_PS_22_LvnEdgeRejection.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS22_OFFMC hides the strategy class; the tests run the file's real _Ps22Rules and _Ps22Attempt.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_22_LvnEdgeRejection.Strategy.CS" "$here/Generated/Ps22.cs"
