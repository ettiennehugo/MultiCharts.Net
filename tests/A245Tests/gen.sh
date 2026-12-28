#!/bin/bash
# Copies sandbox/_A2_45_SinglePrintShelf.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A245_OFFMC hides the strategy class; the tests run the file's real _A245Rules and A245* helpers.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_45_SinglePrintShelf.Strategy.CS" "$here/Generated/A245.cs"
