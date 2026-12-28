#!/bin/bash
# Usage: tests/A246Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-46 rules, the day / runner state, the ATR buffers and the GX configuration A2-46 uses (spec 25 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
