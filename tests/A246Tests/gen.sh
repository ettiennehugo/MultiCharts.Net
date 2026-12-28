#!/bin/bash
# Copies sandbox/_A2_46_VolumeGapCommitment.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A246_OFFMC hides the strategy class; the tests run the file's real _A246Rules, _A246Day, _A246Runner and _A246Bars5.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_46_VolumeGapCommitment.Strategy.CS" "$here/Generated/A246.cs"
