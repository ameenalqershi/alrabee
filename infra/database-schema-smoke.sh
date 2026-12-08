#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
container="alrabee-schema-$$"
password="$(openssl rand -hex 24)"
docker run -d --name "$container" -e POSTGRES_PASSWORD="$password" -e POSTGRES_DB=alrabee_test -e POSTGRES_INITDB_ARGS="--locale=C.UTF-8 --encoding=UTF8" -p 127.0.0.1::5432 postgres:17 >/dev/null
trap 'docker rm -f "$container" >/dev/null 2>&1 || true' EXIT
for ((i=0; i<60; i++)); do
  if docker exec "$container" pg_isready -U postgres -d alrabee_test >/dev/null 2>&1; then break; fi
  sleep 1
done
port="$(docker port "$container" 5432/tcp | head -n1 | cut -d: -f2)"
export ALRABEE_SCHEMA_TEST_CONNECTION="Host=127.0.0.1;Port=$port;Database=alrabee_test;Username=postgres;Password=$password"
cd backend
dotnet test ../tests/backend/AlRabee.PersistenceTests/AlRabee.PersistenceTests.csproj -c Release --logger 'trx;LogFileName=persistence.trx' --results-directory ../test-results/schema --collect "XPlat Code Coverage"
