#!/bin/bash
# Usage: tests/Ps23Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-23 rules, the day state, the built RTH bars and the source wiring (spec 39 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
