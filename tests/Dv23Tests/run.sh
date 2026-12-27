#!/bin/bash
# Usage: tests/Dv23Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC DV-23 rules, the day record (IB, untouched test, one decision, touch-rate hits) and the GX configuration DV-23 uses (spec 14 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
