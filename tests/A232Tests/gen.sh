#!/bin/bash
# Copies sandbox/_A2_32_SigmaMixture.Strategy.CS into Generated/ so no csproj Compile Include points at sandbox/ (RepoLint).
# A232_OFFMC hides the strategy class; the tests run the file's real _A232Rules, _A232Levels, _A232Day, _A232Atr and _A232RollLatch.
# Also extracts the MC-free <profile-math> region of _ProfileMath.Function.CS (needed by _ProfileStats).
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "$root/sandbox/_A2_32_SigmaMixture.Strategy.CS" "$here/Generated/A232.cs"
{ echo "using System; using System.Collections.Generic;"; echo "namespace PowerLanguage.Function {"
  awk '/\/\/ <profile-math>/ {on=1; next} /\/\/ <\/profile-math>/ {on=0} on' "$root/_ProfileMath.Function.CS"
  echo "}"; } > "$here/Generated/ProfileMath.cs"
