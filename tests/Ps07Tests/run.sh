#!/bin/bash
# Usage: tests/Ps07Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-07 rules, the 20-session ring, the trading-day record and the GX configuration PS-07 uses (spec 10 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
