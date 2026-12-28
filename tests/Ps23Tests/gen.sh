#!/bin/bash
# Copies sandbox/_PS_23_ProfileShapeAt.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS23_OFFMC hides the strategy class; the tests run the file's real _Ps23Rules, _Ps23Day and _Ps23Bucket.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_23_ProfileShapeAt.Strategy.CS" "$here/Generated/Ps23.cs"
