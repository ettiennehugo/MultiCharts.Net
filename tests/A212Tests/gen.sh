#!/bin/bash
# Copies sandbox/_A2_12_VwapTwapDivergence.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A212_OFFMC hides the strategy class; the tests run the file's real _A212Rules, A212RthVwapAccumulator, A212Atr30 and _A212Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_12_VwapTwapDivergence.Strategy.CS" "$here/Generated/A212.cs"
