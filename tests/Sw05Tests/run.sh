#!/bin/bash
# Usage: tests/Sw05Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC SW-05 rules, the AVWAP accumulators, the day state and the GX configuration SW-05 uses (spec 30 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
