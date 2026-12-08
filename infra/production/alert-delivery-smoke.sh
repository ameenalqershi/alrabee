#!/usr/bin/env bash
# Isolated test: no host ports, external webhook or real user data.
set -euo pipefail
cd "$(dirname "$0")"
prefix="alrabee-alerts-$$"
network="$prefix-net"
containers=()
cleanup() {
  local rc=$?
  if ((rc)); then
    for c in "${containers[@]}"; do docker logs --tail 20 "$c" 2>&1 || true; done
  fi
  for c in "${containers[@]}"; do docker rm -f -v "$c" >/dev/null 2>&1 || true; done
  docker network rm "$network" >/dev/null 2>&1 || true
}
trap cleanup EXIT
# Pull before attaching to the internal-only network.
for image in python:3.13-slim prom/prometheus:v3.5.0 prom/alertmanager:v0.28.1 prom/blackbox-exporter:v0.27.0; do
  docker pull "$image" >/dev/null
done
docker network create --internal "$network" >/dev/null
run() {
  local name=$1; shift
  containers+=("$prefix-$name")
  docker run -d --name "$prefix-$name" --network "$network" --network-alias "$name" "$@" >/dev/null
}
run receiver --read-only --tmpfs /tmp:rw,nosuid,nodev,size=16m --cap-drop ALL --security-opt no-new-privileges --user 65534:65534 -v "$PWD/alert-smoke/receiver.py:/receiver.py:ro" python:3.13-slim python -B /receiver.py
run blackbox -v "$PWD/alert-smoke/blackbox.yml:/config.yml:ro" prom/blackbox-exporter:v0.27.0 --config.file=/config.yml
run alertmanager -v "$PWD/alert-smoke/alertmanager.yml:/etc/alertmanager/alertmanager.yml:ro" prom/alertmanager:v0.28.1 --config.file=/etc/alertmanager/alertmanager.yml --storage.path=/alertmanager
run prometheus -v "$PWD/alert-smoke/prometheus.yml:/etc/prometheus/prometheus.yml:ro" -v "$PWD/alerts.yml:/etc/prometheus/alerts.yml:ro" prom/prometheus:v3.5.0 --config.file=/etc/prometheus/prometheus.yml --storage.tsdb.path=/prometheus
wait_receipt() {
  local status=$1
  local limit=$2
  for ((i=0;i<limit;i++)); do
    if docker exec "$prefix-receiver" python -c 'import json,sys,pathlib; p=pathlib.Path("/tmp/receipts.jsonl"); sys.exit(0 if p.exists() and any(json.loads(x)["status"] == sys.argv[1] for x in p.read_text().splitlines()) else 1)' "$status" 2>/dev/null; then return 0; fi
    sleep 5
  done
  echo "Expected receipt not delivered: $status" >&2
  return 1
}
# Existing rule's actual two-minute hold is unchanged.
wait_receipt firing 60
echo 'QA06_ALERT_FIRING verified: blackbox probe -> Prometheus rule -> Alertmanager -> webhook receipt'
docker exec "$prefix-receiver" python -c 'from pathlib import Path; Path("/tmp/healthy").touch()'
wait_receipt resolved 36
echo 'QA06_ALERT_RESOLVED verified: readiness recovered -> resolved webhook receipt'
