#!/bin/bash
# Usage: tests/Ps08Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-08 rules, the IB width history, the session attempt record and the GX configuration PS-08 uses (spec 11 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
