#!/usr/bin/env bash
# Regenerates src/SocialAPI.Sdk/Generated from openapi.json. Everything else is hand-written.
# Needs the .NET SDK and jq; ubuntu-latest has both.
set -euo pipefail
cd "$(dirname "$0")/.."
export KIOTA_CLI_TELEMETRY_OPTOUT=true DOTNET_CLI_TELEMETRY_OPTOUT=true

# Prints how to call a tool. WSL's bash reaches the Windows tools only by their .exe name.
tool() {
  command -v "$1" || command -v "$1.exe" || { echo "generate.sh: $1 is not installed" >&2; return 1; }
}
jq=$(tool jq)
dotnet=$(tool dotnet)

# Kiota writes this path into its lock file, so it must be the same on every machine.
spec=obj/openapi.kiota.json
out=src/SocialAPI.Sdk/Generated
mkdir -p obj
"$jq" -f scripts/kiota-spec.jq openapi.json | tr -d '\r' >"$spec"

"$dotnet" tool restore # the pinned Kiota of .config/dotnet-tools.json, never a global install
"$dotnet" kiota generate --language CSharp --openapi "$spec" \
  --class-name SocialApiClient --namespace-name SocialApi --output "$out" \
  --exclude-backward-compatible --clean-output

# On Windows Kiota writes CRLF, and it always leaves a log.
rm -f "$out/.kiota.log"
find "$out" -type f -exec sed -i 's/\r$//' {} +
