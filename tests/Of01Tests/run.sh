#!/usr/bin/env bash
# Usage: tests/Of01Tests/run.sh
set -euo pipefail
dir="$(cd "$(dirname "$0")" && pwd)"
cd "$dir"
dotnet run -c Release
