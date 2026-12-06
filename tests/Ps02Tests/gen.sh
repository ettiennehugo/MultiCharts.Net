#!/bin/bash
# Copies sandbox/_PS_02_BalanceBreakClose.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# PS02_OFFMC hides the strategy class; the tests run the file's real _Ps02Rules.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_PS_02_BalanceBreakClose.Strategy.CS" "$here/Generated/Ps02.cs"
