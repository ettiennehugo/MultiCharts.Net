#!/bin/bash
# Usage: tests/A230Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-30 rules, entropy samples, ATR(14, 30m), the day record, the GX configuration A2-30 uses and source wiring (spec 36 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
