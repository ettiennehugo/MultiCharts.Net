#!/bin/bash
# Usage: tests/Ps24Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-24 rules, the session attempt record and the GX configuration PS-24 uses (spec 09 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
