#!/bin/bash
# Usage: tests/Dv06Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC DV-06 rules, the once-per-day window-start setup, the resting-limit lifecycle, the RTH value-bar resend gate and the GX configuration DV-06 uses (spec 48 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
