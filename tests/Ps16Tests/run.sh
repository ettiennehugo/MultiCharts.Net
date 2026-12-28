#!/bin/bash
# Usage: tests/Ps16Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-16 rules, the volume-z ring, the day record and the GX configuration PS-16 uses (spec 28 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
