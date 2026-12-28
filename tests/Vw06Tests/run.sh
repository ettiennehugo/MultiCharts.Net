#!/bin/bash
# Usage: tests/Vw06Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC VW-06 rules, the RTH VWAP accumulator, the day's state and pending-stop lifecycle, and the GX configuration VW-06 uses (spec 31 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
