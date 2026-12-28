#!/bin/bash
# Copies sandbox/_VW_06_POCVWAPSkew.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# VW06_OFFMC hides the strategy class; the tests run the file's real _Vw06Rules, _Vw06RthVwap and _Vw06Day.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_VW_06_POCVWAPSkew.Strategy.CS" "$here/Generated/Vw06.cs"
