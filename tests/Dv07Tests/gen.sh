#!/bin/bash
# Copies sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# DV07_OFFMC hides the strategy class; the tests run the file's real _Dv07Rules and _Dv07Book.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS" "$here/Generated/Dv07.cs"
