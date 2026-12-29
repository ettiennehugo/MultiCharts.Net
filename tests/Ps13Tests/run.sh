#!/bin/bash
# Usage: tests/Ps13Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-13 rules, the level / first-send check / pending-limit / Hl setup machine and the GX configuration PS-13 uses (spec 49 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
