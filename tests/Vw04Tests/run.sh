#!/bin/bash
# Usage: tests/Vw04Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC VW-04 rules, the day state machine and the GX configuration VW-04 uses (spec 45 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
