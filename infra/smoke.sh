#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export POSTGRES_PASSWORD="$(openssl rand -hex 24)"
export API_PORT="${API_PORT:-18080}"
project="alrabee-smoke-$$"
compose=(docker compose --env-file /dev/null -p "$project" -f infra/compose.yaml)
url="http://127.0.0.1:$API_PORT"
cleanup() {
  local result=$?
  if (( result != 0 )); then "${compose[@]}" logs --no-color || true; fi
  "${compose[@]}" down -v --remove-orphans || true
}
trap cleanup EXIT
wait_ready() {
  for ((i=0; i<60; i++)); do
    if curl -fsS --max-time 6 "$url/health/ready" >/dev/null 2>&1; then return 0; fi
    sleep 2
  done
  echo "Readiness timed out" >&2
  return 1
}
expect_status() {
  local expected="$1" route="$2" actual
  actual="$(curl -sS --max-time 10 -o /dev/null -w '%{http_code}' "$url$route")"
  test "$actual" = "$expected" || { echo "$route expected $expected got $actual" >&2; return 1; }
}
# Require explicit credentials and avoid accidentally using a developer env file.
if env -u POSTGRES_PASSWORD "${compose[@]}" config --quiet >/dev/null 2>&1; then
  echo "Compose accepted missing credentials" >&2; exit 1
fi
"${compose[@]}" config --quiet
"${compose[@]}" up -d --build
wait_ready
expect_status 200 /health/live
expect_status 200 /api/v1/service
expect_status 200 /openapi/v1.json
"${compose[@]}" exec -T api sh -ec 'test "$(id -u)" -ne 0; test -w /var/lib/alrabee/storage; printf synthetic > /var/lib/alrabee/storage/.smoke-marker'
"${compose[@]}" exec -T postgres sh -ec 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -c "CREATE TABLE smoke_marker (id integer PRIMARY KEY); INSERT INTO smoke_marker VALUES (1);"'
# PostgreSQL outage: readiness must fail, process liveness must remain healthy.
"${compose[@]}" stop postgres
expect_status 503 /health/ready
expect_status 200 /health/live
"${compose[@]}" start postgres
wait_ready
# Recreate both containers, preserving both named volumes.
"${compose[@]}" up -d --force-recreate
wait_ready
"${compose[@]}" exec -T api sh -ec 'test "$(cat /var/lib/alrabee/storage/.smoke-marker)" = synthetic; rm /var/lib/alrabee/storage/.smoke-marker'
"${compose[@]}" exec -T postgres sh -ec 'test "$(psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -At -c "SELECT id FROM smoke_marker;")" = 1'
echo "Compose smoke passed: required secret, health, non-root, outage recovery, durable volumes."

