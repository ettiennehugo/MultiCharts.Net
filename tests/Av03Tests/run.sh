#!/bin/bash
# Usage: tests/Av03Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC AV-03 rules, the 60-minute pinch / break setup, the RTH value-bar entry window and the GX configuration AV-03 uses (spec 46 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
