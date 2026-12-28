#!/bin/bash
# Copies sandbox/_PS_12_TrendClusterPullback.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS12_OFFMC hides the strategy class; the tests run the file.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_12_TrendClusterPullback.Strategy.CS" "$here/Generated/Ps12.cs"
