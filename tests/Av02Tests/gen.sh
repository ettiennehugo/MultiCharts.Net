#!/usr/bin/env bash
# Copies the real sandbox AV-02 file into Generated/ for Vw01Tests (RepoLint forbids a direct Compile Include into sandbox/).
set -euo pipefail
mkdir -p Generated
cp "../../sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS" "Generated/_AV_02_ImpulseOriginAVWAP.cs"
