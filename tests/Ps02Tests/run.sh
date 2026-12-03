#!/bin/bash
# Usage: tests/Ps02Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC PS-02 rules and its GX configuration (batch-1 plan PS-02 check A), plus the D2 / journal-assertion tool self-test.
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
cd "$here" && dotnet run -c Release
if command -v python3 >/dev/null 2>&1; then python3 "$root/tools/ps02-d2/selftest.py"; else echo "Ps02Tests: python3 not found, D2 tool self-test skipped"; fi
