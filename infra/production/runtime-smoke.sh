#!/usr/bin/env bash
# Disposable CI environment only. No existing deployment, domain, credentials or volumes.
set -euo pipefail
umask 077
cd "$(dirname "$0")/../.."
root=$(mktemp -d)
project="alrabee-runtime-$$"
pg="$project-pg"
collector="$project-collector"
worker_prometheus="$project-worker-prometheus"
worker_alertmanager="$project-worker-alertmanager"
worker_receiver="$project-worker-receiver"
export ALRABEE_NETWORK="$project-net"
export ALRABEE_IMAGE="$project:synthetic"
export ALRABEE_ALLOWED_HOSTS=localhost
export ALRABEE_DB_HOST=postgres
export ALRABEE_DB_NAME=alrabee_test
export ALRABEE_DB_USER=alrabee_api
export ALRABEE_HTTPS_PORT=18443
export ALRABEE_SECRETS_PATH="$root/secrets" ALRABEE_TLS_PATH="$root/tls"
export ALRABEE_STORAGE_PATH="$root/storage" ALRABEE_KEYS_PATH="$root/keys"
compose=(docker compose --env-file /dev/null -p "$project" -f infra/production/compose.yaml)
cleanup() {
  local rc=$?
  if ((rc)); then "${compose[@]}" ps || true; "${compose[@]}" logs --tail 35 --no-color api || true; docker logs --tail 30 "$collector" 2>&1 || true; fi
  "${compose[@]}" down --remove-orphans >/dev/null 2>&1 || true
  if [[ "${QA06_WORKER_ALERTS:-0}" == 1 ]]; then
    if ((rc)); then
      for c in "$worker_prometheus" "$worker_alertmanager" "$worker_receiver"; do docker logs --tail 30 "$c" 2>&1 || true; done
    fi
    docker rm -f -v "$worker_prometheus" "$worker_alertmanager" "$worker_receiver" >/dev/null 2>&1 || true
  fi
  docker rm -f "$collector" >/dev/null 2>&1 || true
  docker rm -f "$pg" >/dev/null 2>&1 || true
  docker network rm "$ALRABEE_NETWORK" >/dev/null 2>&1 || true
  docker image rm "$ALRABEE_IMAGE" >/dev/null 2>&1 || true
  sudo rm -rf -- "$root"
}
trap cleanup EXIT
mkdir "$root"/{secrets,tls,storage,keys}
admin=$(openssl rand -hex 24)
runtime=$(openssl rand -hex 24)
certpw=$(openssl rand -hex 24)
printf '%s' "$runtime" > "$root/secrets/RuntimeDependencies__PostgresPassword"
printf '%s' "$certpw" > "$root/secrets/Kestrel__Certificates__Default__Password"
printf '%s' "$certpw" > "$root/secrets/WebSessions__KeyEncryptionCertificatePassword"
openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj '/CN=Synthetic QA CA' -addext 'basicConstraints=critical,CA:TRUE,pathlen:0' -addext 'keyUsage=critical,keyCertSign,cRLSign' -addext 'subjectKeyIdentifier=hash' -keyout "$root/ca.key" -out "$root/ca.pem" >/dev/null 2>&1
issue() {
  local name=$1 san=$2
  openssl req -new -newkey rsa:2048 -nodes -subj "/CN=$name" -keyout "$root/$name.key" -out "$root/$name.csr" >/dev/null 2>&1
  printf 'basicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectKeyIdentifier=hash\nauthorityKeyIdentifier=keyid,issuer\nsubjectAltName=%s\n' "$san" > "$root/$name.ext"
  openssl x509 -req -in "$root/$name.csr" -CA "$root/ca.pem" -CAkey "$root/ca.key" -CAcreateserial -days 1 -extfile "$root/$name.ext" -out "$root/$name.pem" >/dev/null 2>&1
}
issue localhost DNS:localhost
issue postgres DNS:postgres,DNS:localhost
# Strict X.509 validation is required by newer Python/OpenSSL clients.
openssl verify -x509_strict -purpose sslserver -verify_hostname localhost -CAfile "$root/ca.pem" "$root/localhost.pem"
openssl verify -x509_strict -purpose sslserver -verify_hostname postgres -CAfile "$root/ca.pem" "$root/postgres.pem"
if openssl verify -x509_strict -purpose sslserver -verify_hostname postgres-wrong -CAfile "$root/ca.pem" "$root/postgres.pem" >/dev/null 2>&1; then
  echo 'Unexpected certificate hostname acceptance' >&2; exit 1
fi

export QA_CERT_PASSWORD="$certpw"
openssl pkcs12 -export -inkey "$root/localhost.key" -in "$root/localhost.pem" -certfile "$root/ca.pem" -out "$root/tls/api.pfx" -passout env:QA_CERT_PASSWORD 2>/dev/null
openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj '/CN=Synthetic DP' -keyout "$root/dp.key" -out "$root/dp.pem" >/dev/null 2>&1
openssl pkcs12 -export -inkey "$root/dp.key" -in "$root/dp.pem" -out "$root/tls/data-protection.pfx" -passout env:QA_CERT_PASSWORD
unset QA_CERT_PASSWORD
cp "$root/ca.pem" "$root/tls/postgres-ca.pem"
# App's documented .NET Linux UID; all mounts are private and owned by the app.
sudo chown -R 1654:1654 "$root"/{secrets,tls,storage,keys}
sudo chmod 700 "$root"/{secrets,tls,storage,keys}
docker network create "$ALRABEE_NETWORK" >/dev/null
docker run -d --name "$pg" --network "$ALRABEE_NETWORK" --network-alias postgres --network-alias postgres-wrong   -e POSTGRES_PASSWORD="$admin" -e POSTGRES_DB="$ALRABEE_DB_NAME"   -e POSTGRES_INITDB_ARGS="--locale=C.UTF-8 --encoding=UTF8" -p 127.0.0.1::5432 postgres:17 >/dev/null
wait_postgres() {
  # The official image starts a temporary socket-only server during initdb.
  # Require the final TCP listener, not that temporary server, before proceeding.
  for ((i=0;i<60;i++)); do
    if docker exec "$pg" pg_isready -h 127.0.0.1 -p 5432 -U postgres -d "$ALRABEE_DB_NAME" >/dev/null 2>&1; then return 0; fi
    sleep 1
  done
  echo "PostgreSQL final TCP listener did not become ready" >&2
  return 1
}
wait_postgres
docker cp "$root/postgres.pem" "$pg:/tmp/server.pem"
docker cp "$root/postgres.key" "$pg:/tmp/server.key"
docker exec "$pg" sh -ec 'chown postgres:postgres /tmp/server.pem /tmp/server.key; chmod 600 /tmp/server.key; cp /tmp/server.pem /tmp/server.key "$PGDATA"/; chown postgres:postgres "$PGDATA"/server.pem "$PGDATA"/server.key'
docker exec "$pg" psql -U postgres -d "$ALRABEE_DB_NAME" -v ON_ERROR_STOP=1 -c "ALTER SYSTEM SET ssl_cert_file = 'server.pem'"
docker exec "$pg" psql -U postgres -d "$ALRABEE_DB_NAME" -v ON_ERROR_STOP=1 -c "ALTER SYSTEM SET ssl_key_file = 'server.key'"
docker exec "$pg" psql -U postgres -d "$ALRABEE_DB_NAME" -v ON_ERROR_STOP=1 -c "ALTER SYSTEM SET ssl = on"
docker restart "$pg" >/dev/null
wait_postgres
port=$(docker port "$pg" 5432/tcp | head -1 | cut -d: -f2)
# Migration identity is separate from runtime LOGIN. Superuser is synthetic CI only.
export ALRABEE_MIGRATION_CONNECTION="Host=localhost;Port=$port;Database=$ALRABEE_DB_NAME;Username=postgres;Password=$admin;SSL Mode=VerifyFull;Root Certificate=$root/ca.pem"
(cd backend; dotnet tool restore; dotnet restore src/AlRabee.Infrastructure/AlRabee.Infrastructure.csproj; dotnet ef database update --project src/AlRabee.Infrastructure --startup-project src/AlRabee.Infrastructure >/dev/null)
unset ALRABEE_MIGRATION_CONNECTION
docker exec -i "$pg" psql -U postgres -d "$ALRABEE_DB_NAME" -v ON_ERROR_STOP=1 >/dev/null <<SQL
CREATE ROLE alrabee_runtime NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
CREATE ROLE alrabee_api LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD '$runtime';
GRANT alrabee_runtime TO alrabee_api;
SQL
docker exec -i "$pg" psql -U postgres -d "$ALRABEE_DB_NAME" -1 -v ON_ERROR_STOP=1 < infra/production/runtime-grants.sql >/dev/null
docker build -f infra/api.Dockerfile -t "$ALRABEE_IMAGE" . >/dev/null
"${compose[@]}" config --quiet
# An absent secret mount path must stop the host, not silently fall back.
set +e
timeout 20 "${compose[@]}" run --rm --no-deps -e ALRABEE_SECRETS_DIRECTORY=/nonexistent api > "$root/missing-secret.log" 2>&1
missing_rc=$?
set -e
test "$missing_rc" -ne 0
test "$missing_rc" -ne 124
grep -q 'Configured secret directory is unavailable' "$root/missing-secret.log"

"${compose[@]}" up -d
url="https://localhost:$ALRABEE_HTTPS_PORT"
request() { curl --cacert "$root/ca.pem" -sS --max-time 8 -o /dev/null -w '%{http_code}' "$url$1" 2>/dev/null; }
wait_status() {
  local path=$1 want=$2 actual
  for ((i=0;i<45;i++)); do
    actual=$(request "$path" || true)
    if [[ "$actual" == "$want" ]]; then return 0; fi
    sleep 2
  done
  echo "$path did not reach $want (last $actual)" >&2
  return 1
}
wait_status /health/ready 200
test "$(request /api/v1/service)" = 200
test "$(request /api/v1/jobs)" = 200
# Bounded real HTTPS public read workload, with synthetic ads in this disposable DB.
docker exec -i "$pg" psql -U postgres -d "$ALRABEE_DB_NAME" -v ON_ERROR_STOP=1 < infra/production/public-load-fixture.sql >/dev/null
python3 infra/production/public-https-load.py "$ALRABEE_HTTPS_PORT" "$root/ca.pem"
# Actual TLS boundary for every protected operation; disposable fixture, no credentials.
python3 infra/production/https-authorization-smoke.py "$ALRABEE_HTTPS_PORT" "$root/ca.pem"
# Actual TLS, no bypass flags, verify hostname and HSTS.
curl --cacert "$root/ca.pem" -fsS -D "$root/headers" -o /dev/null "$url/api/v1/service"
grep -iq '^strict-transport-security: max-age=31536000' "$root/headers"
if curl --noproxy '*' -fsS --max-time 5 "$url/api/v1/service" >/dev/null 2>&1; then echo 'Untrusted CA accepted' >&2; exit 1; fi
if curl -fsS --max-time 5 "http://localhost:$ALRABEE_HTTPS_PORT/api/v1/service" >/dev/null 2>&1; then echo 'Plaintext accepted' >&2; exit 1; fi
"${compose[@]}" exec -T api sh -ec 'test "$(id -u)" = 1654; test -w /var/lib/alrabee/storage; test -w /var/lib/alrabee/keys; test ! -w /app; test ! -w /run/alrabee/secrets; test -r /run/alrabee/secrets/RuntimeDependencies__PostgresPassword'
test "$(docker exec "$pg" psql -U postgres -d "$ALRABEE_DB_NAME" -Atc "SELECT EXISTS(SELECT 1 FROM pg_stat_activity a JOIN pg_stat_ssl s USING(pid) WHERE a.usename='alrabee_api' AND s.ssl)")" = t
# Verify effective LOGIN rights (not just SET ROLE as database owner).
docker exec -e PGPASSWORD="$runtime" "$pg" psql -h localhost -U alrabee_api -d "$ALRABEE_DB_NAME" -At -v ON_ERROR_STOP=1 -c 'SELECT count(*) FROM public."__EFMigrationsHistory"' | grep -qx 25
if docker exec -e PGPASSWORD="$runtime" "$pg" psql -h localhost -U alrabee_api -d "$ALRABEE_DB_NAME" -v ON_ERROR_STOP=1 -c 'TRUNCATE recruitment."AuditEvents"' >/dev/null 2>&1; then exit 1; fi
# Same server and CA, wrong DNS name: VerifyFull must fail, process still live.
ALRABEE_DB_HOST=postgres-wrong "${compose[@]}" up -d --force-recreate
wait_status /health/ready 503
test "$(request /health/live)" = 200
"${compose[@]}" up -d --force-recreate
wait_status /health/ready 200
# Qualify actual application OTLP signals through a real Collector.
# Only synthetic worker events, no external network receiver.
docker run -d --name "$collector" --network "$ALRABEE_NETWORK" --network-alias collector \
  -p 127.0.0.1::9464 -v "$PWD/infra/production/telemetry-smoke/collector.yml:/etc/otelcol-contrib/config.yaml:ro" \
  otel/opentelemetry-collector-contrib:0.128.0 >/dev/null
collector_port=$(docker port "$collector" 9464/tcp | head -1 | cut -d: -f2)
telemetry_compose=("${compose[@]}" -f infra/production/telemetry-smoke/compose.override.yml)
"${telemetry_compose[@]}" up -d --force-recreate
wait_status /health/ready 200
metric() {
  curl -fsS --max-time 5 "http://127.0.0.1:$collector_port/metrics" 2>/dev/null |
    awk -v result="$1" '/^alrabee_worker_runs_total[{]/ && /worker="job-expiration"/ && index($0,"result=\"" result "\"") {sum+=$2} END {printf "%.0f",sum}'
}
wait_metric() {
  local result=$1 minimum=$2 actual
  for ((i=0;i<60;i++)); do
    actual=$(metric "$result" || true)
    if [[ "$actual" =~ ^[0-9]+$ ]] && ((actual>=minimum)); then return 0; fi
    sleep 2
  done
  echo "Expected worker counter missing: $result >= $minimum (last $actual)" >&2
  return 1
}
wait_metric success 1
echo 'QA06_OTLP_SUCCESS actual expiration worker counter exported via Collector'
# Long qualification is opt-in via the dedicated workflow. Keep the real rule's
# five-minute range and two-minute hold unchanged. No external notification.
wait_worker_receipt() {
  local status=$1 limit=$2
  for ((i=0;i<limit;i++)); do
    if docker exec "$worker_receiver" python -c 'import json,sys,pathlib; p=pathlib.Path("/tmp/worker-receipts.jsonl"); rows=[json.loads(x) for x in p.read_text().splitlines()] if p.exists() else []; fires=[x for x in rows if x["status"]=="firing"]; sys.exit(0 if (fires if sys.argv[1]=="firing" else any(x["status"]=="resolved" and any(f["startsAt"]==x["startsAt"] and f["time"]<x["time"] for f in fires) for x in rows)) else 1)' "$status" 2>/dev/null; then return 0; fi
    sleep 5
  done
  echo "Expected worker alert receipt not delivered: $status" >&2
  return 1
}
if [[ "${QA06_WORKER_ALERTS:-0}" == 1 ]]; then
  for image in python:3.13-slim prom/prometheus:v3.5.0 prom/alertmanager:v0.28.1; do docker pull "$image" >/dev/null; done
  docker run -d --name "$worker_receiver" --network "$ALRABEE_NETWORK" --network-alias worker-receiver --read-only --tmpfs /tmp:rw,nosuid,nodev,size=16m --cap-drop ALL --security-opt no-new-privileges --user 65534:65534 -v "$PWD/infra/production/worker-alert-smoke/receiver.py:/receiver.py:ro" python:3.13-slim python -B /receiver.py >/dev/null
  docker run -d --name "$worker_alertmanager" --network "$ALRABEE_NETWORK" --network-alias worker-alertmanager -v "$PWD/infra/production/worker-alert-smoke/alertmanager.yml:/etc/alertmanager/alertmanager.yml:ro" prom/alertmanager:v0.28.1 --config.file=/etc/alertmanager/alertmanager.yml >/dev/null
  docker run -d --name "$worker_prometheus" --network "$ALRABEE_NETWORK" --network-alias worker-prometheus -v "$PWD/infra/production/worker-alert-smoke/prometheus.yml:/etc/prometheus/prometheus.yml:ro" -v "$PWD/infra/production/alerts.yml:/etc/prometheus/alerts.yml:ro" prom/prometheus:v3.5.0 --config.file=/etc/prometheus/prometheus.yml >/dev/null
  # Verify real baseline sample scraped by Prometheus before inducing an outage.
  baseline=false
  for ((i=0;i<30;i++)); do
    if docker exec "$worker_receiver" python -c 'import json,urllib.parse,urllib.request; q=urllib.parse.urlencode({"query":"alrabee_worker_runs_total{worker=\"job-expiration\",result=\"success\"}"}); r=json.load(urllib.request.urlopen("http://worker-prometheus:9090/api/v1/query?"+q,timeout=3)); assert any(float(x["value"][1])>=1 for x in r["data"]["result"])' 2>/dev/null; then baseline=true; break; fi
    sleep 2
  done
  test "$baseline" = true
  docker exec "$worker_receiver" python -c 'from pathlib import Path; assert not Path("/tmp/worker-receipts.jsonl").exists()'
fi
docker stop "$pg" >/dev/null
wait_status /health/ready 503
test "$(request /health/live)" = 200
wait_metric failure 1
echo 'QA06_OTLP_FAILURE actual expiration worker failure counter exported via Collector'
if [[ "${QA06_WORKER_ALERTS:-0}" == 1 ]]; then
  wait_metric failure 2
  wait_worker_receipt firing 60
  test "$(request /health/ready)" = 503
  echo 'QA06_WORKER_ALERT_FIRING verified: actual worker -> OTLP -> Collector -> Prometheus -> Alertmanager -> synthetic receipt'
fi
before=$(metric success)
docker start "$pg" >/dev/null
wait_status /health/ready 200
wait_metric success "$((before+1))"
for ((i=0;i<30;i++)); do
  if docker logs "$collector" 2>&1 | grep -F 'worker.job-expiration' >/dev/null; then break; fi
  sleep 2
done
docker logs "$collector" 2>&1 | grep -F 'worker.job-expiration' >/dev/null
echo 'QA06_OTLP_RECOVERY verified new successful worker cycle after recovery and presence of exported worker trace'
if [[ "${QA06_WORKER_ALERTS:-0}" == 1 ]]; then
  wait_worker_receipt resolved 90
  test "$(request /health/ready)" = 200
  echo 'QA06_WORKER_ALERT_RESOLVED verified: actual worker recovery and matching resolved receipt'
fi
echo 'QA06_RUNTIME passed: production container, mounted secrets, non-root, HTTPS trust, PostgreSQL VerifyFull/non-owner LOGIN, hostname mismatch denial, DB outage recovery.'
