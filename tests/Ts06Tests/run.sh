#!/bin/bash
# Usage: tests/Ts06Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC TS-06 rules, the ETH VWAP, the day's state and pending-stop lifecycle, and the GX configuration TS-06 uses (spec 17 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
