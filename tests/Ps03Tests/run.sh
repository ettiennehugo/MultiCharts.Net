#!/bin/bash
# Usage: tests/Ps03Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-03 rules, the episodes, the day's state and pending-stop lifecycle, and the GX configuration PS-03 uses (spec 29 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
