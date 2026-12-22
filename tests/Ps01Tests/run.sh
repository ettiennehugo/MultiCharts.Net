#!/usr/bin/env bash
# Usage: tests/Ps01Tests/run.sh
set -euo pipefail
dir="$(cd "$(dirname "$0")" && pwd)"
cd "$dir"
dotnet run -c Release
