#!/bin/bash
# Copies the old sandbox/_SandboxRules.Function.CS into Generated/ so no csproj Compile Include points at sandbox/
# (RepoLint). Until T-SR3 the parity test runs the old forwarders next to the new homes. RULES_SRC overrides the copy's
# source (used once to write golden/ from the pre-T-SR1 file, see Program.cs).
set -e
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../.."
mkdir -p "$here/Generated"
cp "${RULES_SRC:-$root/sandbox/_SandboxRules.Function.CS}" "$here/Generated/SandboxRules.cs"
