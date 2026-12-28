#!/bin/bash
# Usage: tests/A214Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-14 rules, the daily setup state, the GX engine A2-14 configures and the source wiring (spec 41 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
