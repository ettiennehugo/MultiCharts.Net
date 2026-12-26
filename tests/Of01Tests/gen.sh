#!/usr/bin/env bash
# Copies the real sandbox OF-01 file into Generated/ for Of01Tests (RepoLint forbids a direct Compile Include into sandbox/), and
# extracts the MC-free <order-flow> block of _OrderFlow.Function.CS (same awk as tests/OrderFlowTests/gen.sh) for the T6 stacked
# imbalance cross-check and the futures Build Volume On guard.
set -euo pipefail
mkdir -p Generated
cp "../../sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS" "Generated/_OF_01_StackedImbalanceRetest.cs"
{ echo "using System; using System.Collections.Generic;"; echo "namespace Extracted { public sealed class OrderFlow {"
  awk '/\/\/ <order-flow>/ {on=1; next} /\/\/ <\/order-flow>/ {on=0} on' "../../_OrderFlow.Function.CS"
  echo "} }"; } > "Generated/OrderFlow.cs"
