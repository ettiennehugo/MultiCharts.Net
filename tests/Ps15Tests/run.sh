#!/bin/bash
# Usage: tests/Ps15Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-15 rules, the day's levels and per-LVN traverse state, and the GX configuration PS-15 uses (spec 26 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
