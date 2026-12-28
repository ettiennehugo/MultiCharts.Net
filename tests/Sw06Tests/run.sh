#!/bin/bash
# Usage: tests/Sw06Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC SW-06 rules, the 60-minute builder, ATR14(60m), the week's state and pending-stop lifecycle, and the GX configuration SW-06 uses (spec 33 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
