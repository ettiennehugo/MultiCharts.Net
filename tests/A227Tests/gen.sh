#!/bin/bash
# Copies sandbox/_A2_27_BimodalVoidTraverse.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A227_OFFMC hides the strategy class; the tests run the file's real _A227Rules, _A227Five, _A227Atr5, _A227Atr30 and _A227Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_27_BimodalVoidTraverse.Strategy.CS" "$here/Generated/A227.cs"
