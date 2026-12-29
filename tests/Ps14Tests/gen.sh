#!/bin/bash
# Copies sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS14_OFFMC hides the strategy class; the tests run the file's real _Ps14Rules and _Ps14Setup.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS" "$here/Generated/Ps14.cs"
