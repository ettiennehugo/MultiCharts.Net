#!/bin/bash
# Copies sandbox/_A2_30_RisingEntropy.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A230_OFFMC hides the strategy class; the tests run the file's real _A230Rules, _A230Entropy, _A230Atr30 and _A230Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_30_RisingEntropy.Strategy.CS" "$here/Generated/A230.cs"
