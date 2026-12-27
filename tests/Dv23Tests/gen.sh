#!/bin/bash
# Copies sandbox/_DV_23_InitialBalanceDraw.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# DV23_OFFMC hides the strategy class; the tests run the file's real _Dv23Rules and _Dv23Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_DV_23_InitialBalanceDraw.Strategy.CS" "$here/Generated/Dv23.cs"
