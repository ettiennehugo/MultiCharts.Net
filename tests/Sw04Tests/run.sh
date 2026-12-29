#!/bin/bash
# Usage: tests/Sw04Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC SW-04 rules, the once-per-day decision book (first send, gates, unfilled / same-bar fill-and-exit, position open, roll reset), the RTH-close POC exit and the
# GX HoldOvernight configuration SW-04 uses (spec 52 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
