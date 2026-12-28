#!/bin/bash
# Copies sandbox/_AV_11_BreakAvwapPullback.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# AV11_OFFMC hides the strategy class; the tests run the file's real _Av11Rules, _Av11Avwap and _Av11Setup.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_AV_11_BreakAvwapPullback.Strategy.CS" "$here/Generated/Av11.cs"
