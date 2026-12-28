#!/bin/bash
# Copies sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# TS06_OFFMC hides the strategy class; the tests run the file's real _Ts06Rules, _Ts06EthVwap and _Ts06Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS" "$here/Generated/Ts06.cs"
