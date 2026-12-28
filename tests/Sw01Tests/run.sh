#!/bin/bash
# Usage: tests/Sw01Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC SW-01 rules, the break state and pending-stop life, and the GX configuration SW-01 uses (spec 22 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
