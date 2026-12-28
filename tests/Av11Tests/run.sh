#!/bin/bash
# Usage: tests/Av11Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC AV-11 rules, the AVWAP, the day's setup and the GX configuration AV-11 uses (spec 16 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
