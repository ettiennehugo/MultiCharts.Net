#!/bin/bash
# Usage: tests/Vw03Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC VW-03 rules, the RTH accumulator and the day's samples, and the GX configuration VW-03 uses (spec 21 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
