#!/bin/bash
# Usage: tests/Av07Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC AV-07 rules, the day setup and the GX configuration AV-07 uses (spec 44 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
