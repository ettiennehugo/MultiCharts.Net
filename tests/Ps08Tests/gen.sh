#!/bin/bash
# Copies sandbox/_PS_08_NarrowIbBreak.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS08_OFFMC hides the strategy class; the tests run the file's real _Ps08Rules, _Ps08IbHistory and _Ps08Attempt.
# The MT-03 file is copied as text only (Generated/Mt03.txt, not compiled) for the source checks.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_08_NarrowIbBreak.Strategy.CS" "$here/Generated/Ps08.cs"
cp "$root/sandbox/_MT_03_CompositeValueGate.Strategy.CS" "$here/Generated/Mt03.txt"
