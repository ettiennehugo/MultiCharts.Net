#!/bin/bash
# Copies sandbox/_VW_04_FailedVWAPDefence.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# VW04_OFFMC hides the strategy class; the tests run the file's real rules.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_VW_04_FailedVWAPDefence.Strategy.CS" "$here/Generated/Vw04.cs"
