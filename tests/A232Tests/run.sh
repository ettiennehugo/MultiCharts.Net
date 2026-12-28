#!/bin/bash
# Usage: tests/A232Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-32 rules, levels, the day record, ATR(14, 30m), the roll latch with the real tracker, and the GX configuration A2-32 uses (spec 37 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
