#!/usr/bin/env bash
# Runs the API over HTTPS on https://127.0.0.1:8443 with the environment written by setup.sh.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT/backend"
dotnet build src/AlRabee.Api -c Debug -v quiet
set -a; . "$ROOT/.dev/api.env"; set +a
exec dotnet src/AlRabee.Api/bin/Debug/net10.0/AlRabee.Api.dll
