#!/usr/bin/env bash
# Copies the real sandbox AV-01 file into Generated/ for Av01Tests (RepoLint forbids a direct Compile Include into sandbox/).
set -euo pipefail
mkdir -p Generated
cp "../../sandbox/_AV_01_SwingHighAVWAP.Strategy.CS" "Generated/_AV_01_SwingHighAVWAP.cs"
