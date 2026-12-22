#!/usr/bin/env bash
# Copies the real sandbox PS-01 file into Generated/ for Ps01Tests (RepoLint forbids a direct Compile Include into sandbox/).
set -euo pipefail
mkdir -p Generated
cp "../../sandbox/_PS_01_BalanceBreakPullback.Strategy.CS" "Generated/_PS_01_BalanceBreakPullback.cs"
