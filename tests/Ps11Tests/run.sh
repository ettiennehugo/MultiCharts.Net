#!/bin/bash
# Usage: tests/Ps11Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-12 rules, the setup state machine and the GX configuration PS-12 uses (spec 38 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
