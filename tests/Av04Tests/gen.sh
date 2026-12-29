#!/bin/bash
# Copies sandbox/_AV_04_AVWAPHandoffContinuation.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# AV04_OFFMC hides the strategy class; the tests run the file's real _Av04Rules, _Av04Structure, _Av04Side, _Av04Five, _Av04Avwap and _Av04Atr.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_AV_04_AVWAPHandoffContinuation.Strategy.CS" "$here/Generated/Av04.cs"
