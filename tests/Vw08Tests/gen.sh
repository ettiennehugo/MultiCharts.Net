#!/bin/bash
# Copies sandbox/_VW_08_VwapCrossCanary.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# VW08_OFFMC hides the strategy class; the tests run the file's real _Vw08Rules, _Vw08Vwap and _Vw08Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_VW_08_VwapCrossCanary.Strategy.CS" "$here/Generated/Vw08.cs"
