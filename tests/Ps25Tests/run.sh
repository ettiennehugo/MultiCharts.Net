#!/bin/bash
# Usage: tests/Ps25Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-25 rules, the KD-09 gate, the M-DVP acceptance primitives and the GX configuration PS-25 uses (spec 07 / 08 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && dotnet run -c Release
