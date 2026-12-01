#!/bin/bash
# Usage: tests/SandboxRulesParityTests/run.sh   (needs the .NET 8 SDK; the build runs gen.sh itself)
# T-SR1 parity (specs/toolkit-orderflow-sandboxrules-spec.md §B.5.1): the new homes vs the golden outputs of the
# pre-T-SR1 _SandboxRules, and the forwarders vs the new homes.
set -e
cd "$(cd "$(dirname "$0")" && pwd)" && dotnet run -c Release -- "$@"
