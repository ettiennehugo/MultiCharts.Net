#!/bin/bash
# Usage: tests/Ps09Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-09 rules, the session state and pending-stop lifecycle, the M-MTF closed-bar rule on the 11:00 ET C bar, and the GX configuration PS-09 uses (spec 19 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
