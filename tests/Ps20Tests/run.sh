#!/bin/bash
# Usage: tests/Ps20Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-20 rules, the day's state and pending-stop lifecycle, and the GX configuration PS-20 uses (spec 20 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
