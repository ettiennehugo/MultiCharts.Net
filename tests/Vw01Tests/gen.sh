#!/usr/bin/env bash
# Copies the real sandbox VW-01 file into Generated/ for Vw01Tests (RepoLint forbids a direct Compile Include into sandbox/).
set -euo pipefail
mkdir -p Generated
cp "../../sandbox/_VW_01_TrendDayFirst.Strategy.CS" "Generated/_VW_01_TrendDayFirst.cs"
