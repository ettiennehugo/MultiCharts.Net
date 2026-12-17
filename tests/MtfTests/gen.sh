#!/bin/bash
# G0-F PR-F1 (spec g0-fib-mtf §9.1): extracts the <fib-feed> region of _FibLevels.Function.CS (FibHtfFeed; needs only _MtfMath, linked).
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
{ echo "using System;"; echo "namespace PowerLanguage.Function {"
  awk '/\/\/ <fib-feed>/ {on=1; next} /\/\/ <\/fib-feed>/ {on=0} on' "$root/_FibLevels.Function.CS"
  echo "}"; } > "$here/Generated/FibFeed.cs"
