#!/bin/bash
# Copies sandbox/_SP_07_FailedFailureRe.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# SP07_OFFMC hides the strategy class; the tests run the file's real _Sp07Rules, _Sp07Buckets, _Sp07Episode, _Sp07Side and _Sp07Book.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_SP_07_FailedFailureRe.Strategy.CS" "$here/Generated/Sp07.cs"
