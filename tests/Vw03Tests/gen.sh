#!/bin/bash
# Copies sandbox/_VW_03_BandExpansionContinuation.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# VW03_OFFMC hides the strategy class; the tests run the file's real _Vw03Rules, Vw03RthVwap, Vw03Sample and _Vw03Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_VW_03_BandExpansionContinuation.Strategy.CS" "$here/Generated/Vw03.cs"
