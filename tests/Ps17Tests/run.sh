#!/bin/bash
# Usage: tests/Ps17Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-17 rules, the RTH 5-minute builder, the double-distribution setup / touch / HL state machine and the GX configuration PS-17 uses (spec 51 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
