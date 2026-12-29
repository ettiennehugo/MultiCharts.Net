#!/bin/bash
# Usage: tests/Ps14Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-14 rules, the RTH 5-minute ledge / departure / revisit / speed / rejection setup and the GX configuration PS-14 uses (spec 50 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
