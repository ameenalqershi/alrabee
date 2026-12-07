#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
out="${1:-$root/generated}"
mkdir -p "$out"
out="$(cd "$out" && pwd)"
image=openapitools/openapi-generator-cli:v7.15.0
run=(docker run --rm --user "$(id -u):$(id -g)" -v "$root/openapi:/spec:ro" -v "$out:/out" "$image")
"${run[@]}" validate -i /spec/v1.json
"${run[@]}" generate -i /spec/v1.json -g typescript-fetch -o /out/typescript --additional-properties=npmName=@alrabee/api-client,npmVersion=1.0.0
"${run[@]}" generate -i /spec/v1.json -g dart -o /out/dart --additional-properties=pubName=alrabee_api_client,pubVersion=1.0.0
test -n "$(find "$out/typescript" -name '*.ts' -print -quit)"
test -n "$(find "$out/dart" -name '*.dart' -print -quit)"

