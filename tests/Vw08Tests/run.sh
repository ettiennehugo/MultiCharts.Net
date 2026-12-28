#!/bin/bash
# Usage: tests/Vw08Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC VW-08 rules, the RTH VWAP, the day state, a bar-by-bar fill simulation and the source wiring (spec 34 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
