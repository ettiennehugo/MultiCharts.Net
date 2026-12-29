#!/bin/bash
# Usage: tests/Dv07Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC DV-07 rules, the level / balance / first-send check / one-order-per-bar / pending-limit setup machine and the GX configuration DV-07 uses (spec 53 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
