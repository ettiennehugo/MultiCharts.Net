#!/bin/bash
# Usage: tests/A212Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-12 rules, the RTH sVWAP / sTWAP accumulators, the RTH-only ATR30 buckets and the GX configuration A2-12 uses (spec 12 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
