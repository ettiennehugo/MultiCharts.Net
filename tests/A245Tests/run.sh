#!/bin/bash
# Usage: tests/A245Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-45 rules, shelves, ATR15 / ATR30, sVWAP and the GX configuration A2-45 uses (spec 24 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
