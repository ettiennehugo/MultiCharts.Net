#!/bin/bash
# Usage: tests/A211Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-11 rules, the pdVWAP level, the day record and the GX configuration A2-11 uses (spec 35 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
