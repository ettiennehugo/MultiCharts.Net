#!/bin/bash
# Usage: tests/Ps19Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-19 rules, the day record and the GX configuration PS-19 uses (spec 13 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
