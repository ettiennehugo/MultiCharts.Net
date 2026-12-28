#!/bin/bash
# Usage: tests/A227Tests/run.sh   (needs the .NET 8 SDK; on Windows run the same steps in Git Bash or WSL)
# Off-MC A2-27 rules, the day state machine (origin, exact-count acceptance, window, opened-in-void), the built 5-minute / 30-minute bars and
# ATR5 / ATR(14, 30m), the sent-entry check (unfilled vs same-bar fill and stop-out), the GX configuration A2-27 uses and source wiring (spec 42 section 10).
set -e
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here" && bash gen.sh && dotnet run -c Release
