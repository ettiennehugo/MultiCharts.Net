#!/usr/bin/env bash
# Usage: tests/Av01Tests/run.sh
set -euo pipefail
dir="$(cd "$(dirname "$0")" && pwd)"
cd "$dir"
dotnet run -c Release
