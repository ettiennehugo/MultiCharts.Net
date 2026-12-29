#!/bin/bash
# Usage: tests/Av04Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC AV-04 rules, the 60-minute structure (swings, AV1 / AV2 chain, filter), the 5-minute pullback and the GX configuration AV-04 uses (spec 47 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
